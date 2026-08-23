using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Sab39.Core.Analyzers;

/// <summary>
/// House style is that an embedded statement may go without braces only when the entire construct
/// fits on one line. <c>if (c) Do();</c> is fine; the same statement wrapped onto the next line is
/// not.
/// </summary>
/// <remarks>
/// Not expressible in <c>.editorconfig</c>. IDE0011's <c>when_multiline</c> asks whether the
/// embedded statement itself spans lines and never consults whether it shares a line with the
/// header, so it fires on neither form; <c>= true</c> fires on both. IDE0011 is therefore set to
/// <c>none</c> and this rule owns the question outright.
/// <para>
/// An <c>if</c>/<c>else</c> chain is judged as a single unit: braces are all-or-nothing across it,
/// and "one line" means the whole chain, not one arm of it. There are no idiomatic exemptions -
/// stacked <c>using</c>/<c>lock</c>/<c>fixed</c> statements are embedded statements like any other,
/// so <c>using (a)</c> on one line and <c>using (b)</c> on the next requires the outer one to be
/// braced. (<c>using var a = ...;</c> declarations sidestep that entirely and are preferred anyway.)
/// </para>
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class RequireBracesUnlessSingleLineAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "SAB0002";

    private static readonly DiagnosticDescriptor rule = new(
        DiagnosticId,
        title: "Braces are required unless the whole statement is on one line",
        messageFormat: "Add braces to this '{0}' statement, or put the whole thing on one line",
        category: "Style",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "An embedded statement may go without braces only when the entire construct - "
            + "the whole if/else chain, where there is one - fits on a single line. A body that has "
            + "been wrapped onto its own line reads like a block and should be one.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [rule];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(
            Analyze,
            SyntaxKind.IfStatement,
            SyntaxKind.ForStatement,
            SyntaxKind.ForEachStatement,
            SyntaxKind.ForEachVariableStatement,
            SyntaxKind.WhileStatement,
            SyntaxKind.DoStatement,
            SyntaxKind.UsingStatement,
            SyntaxKind.LockStatement,
            SyntaxKind.FixedStatement);
    }

    private static void Analyze(SyntaxNodeAnalysisContext context)
    {
        // An 'else if' is analysed as part of its chain, from the outermost 'if' only.
        if (context.Node is IfStatementSyntax { Parent: ElseClauseSyntax })
        {
            return;
        }

        var offenders = GetArmsNeedingBraces(context.Node);

        if (offenders.Count == 0)
        {
            return;
        }

        // One diagnostic per construct, not per arm: the fix rewrites the whole chain, so a second
        // diagnostic on the same chain would only produce an overlapping duplicate under fix-all.
        // The squiggle goes on the first arm that's actually wrong, which is where the eye needs it.
        context.ReportDiagnostic(Diagnostic.Create(
            rule,
            offenders[0].GetLocation(),
            GetKeyword(context.Node)));
    }

    /// <summary>
    /// Returns the embedded statements of <paramref name="construct"/> that need braces adding, or
    /// an empty list when it already complies. Both conditions are properties of the construct as a
    /// whole, so this returns either nothing or every unbraced arm in it.
    /// </summary>
    internal static IReadOnlyList<StatementSyntax> GetArmsNeedingBraces(SyntaxNode construct)
    {
        var arms = GetArms(construct);

        if (arms.Count == 0 || arms.Any(arm => arm.IsMissing))
        {
            return [];
        }

        var unbraced = arms.Where(arm => arm is not BlockSyntax).ToArray();

        if (unbraced.Length == 0)
        {
            return [];
        }

        // Two ways to fail: the construct doesn't fit on one line, or it does but some other arm of
        // the chain already has braces - in which case the corollary applies and they all get them.
        return !IsSingleLine(construct) || unbraced.Length != arms.Count ? unbraced : [];
    }

    /// <summary>
    /// Returns the embedded statements of <paramref name="construct"/>: one for every construct
    /// except an <c>if</c>, where it's every arm of the chain. The <c>if</c> of an <c>else if</c> is
    /// the link between two arms rather than an arm itself, so it isn't returned.
    /// </summary>
    internal static IReadOnlyList<StatementSyntax> GetArms(SyntaxNode construct)
    {
        if (construct is not IfStatementSyntax ifStatement)
        {
            return GetEmbeddedStatement(construct) is { } statement ? [statement] : [];
        }

        var arms = new List<StatementSyntax>();

        while (true)
        {
            arms.Add(ifStatement.Statement);

            if (ifStatement.Else is not { } elseClause)
            {
                return arms;
            }

            if (elseClause.Statement is IfStatementSyntax nested)
            {
                ifStatement = nested;
                continue;
            }

            arms.Add(elseClause.Statement);
            return arms;
        }
    }

    private static StatementSyntax? GetEmbeddedStatement(SyntaxNode construct) => construct switch
    {
        CommonForEachStatementSyntax node => node.Statement,
        ForStatementSyntax node => node.Statement,
        WhileStatementSyntax node => node.Statement,
        DoStatementSyntax node => node.Statement,
        UsingStatementSyntax node => node.Statement,
        LockStatementSyntax node => node.Statement,
        FixedStatementSyntax node => node.Statement,
        _ => null,
    };

    /// <summary>
    /// Whether <paramref name="node"/> occupies a single line. Measured over <see cref="SyntaxNode.Span"/>,
    /// so the construct's own indentation and any trailing comment sit outside the measurement, and
    /// a wrapped condition counts against it just as a wrapped body does.
    /// </summary>
    internal static bool IsSingleLine(SyntaxNode node)
    {
        var span = node.GetLocation().GetLineSpan();

        return span.StartLinePosition.Line == span.EndLinePosition.Line;
    }

    /// <summary>
    /// Returns the construct that <paramref name="arm"/> is an embedded statement of - the outermost
    /// <c>if</c> when that's a chain - or <see langword="null"/> if it isn't one. Deliberately starts
    /// at the parent: an arm can itself be an <c>if</c>, and that inner one isn't what needs fixing.
    /// </summary>
    internal static SyntaxNode? GetConstructForArm(StatementSyntax arm)
    {
        var owner = arm.Parent is ElseClauseSyntax elseClause ? elseClause.Parent : arm.Parent;

        if (owner is not IfStatementSyntax ifStatement)
        {
            return owner is CommonForEachStatementSyntax or ForStatementSyntax or WhileStatementSyntax
                or DoStatementSyntax or UsingStatementSyntax or LockStatementSyntax or FixedStatementSyntax
                ? owner
                : null;
        }

        while (ifStatement.Parent is ElseClauseSyntax { Parent: IfStatementSyntax outer })
        {
            ifStatement = outer;
        }

        return ifStatement;
    }

    private static string GetKeyword(SyntaxNode construct) => construct switch
    {
        IfStatementSyntax => "if",
        CommonForEachStatementSyntax => "foreach",
        ForStatementSyntax => "for",
        WhileStatementSyntax => "while",
        DoStatementSyntax => "do",
        UsingStatementSyntax => "using",
        LockStatementSyntax => "lock",
        FixedStatementSyntax => "fixed",
        _ => "statement",
    };
}
