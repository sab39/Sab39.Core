using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Formatting;

namespace Sab39.Core.Analyzers;

/// <summary>
/// Offers both ways out of a SAB0002: add the braces, or close the gap the braces would have been
/// needed for. The second is the nicer answer for a one-word body like <c>return;</c> or
/// <c>continue;</c>, so it's offered wherever it can be applied without losing anything.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(RequireBracesUnlessSingleLineCodeFixProvider)), Shared]
public sealed class RequireBracesUnlessSingleLineCodeFixProvider : CodeFixProvider
{
    private const string AddBracesTitle = "Add braces";
    private const string JoinTitle = "Put the whole statement on one line";

    public override ImmutableArray<string> FixableDiagnosticIds => [RequireBracesUnlessSingleLineAnalyzer.DiagnosticId];

    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);

        if (root is null)
        {
            return;
        }

        foreach (var diagnostic in context.Diagnostics)
        {
            var arm = root.FindNode(diagnostic.Location.SourceSpan).FirstAncestorOrSelf<StatementSyntax>();
            var construct = arm is null ? null : RequireBracesUnlessSingleLineAnalyzer.GetConstructForArm(arm);

            if (construct is null)
            {
                continue;
            }

            context.RegisterCodeFix(
                CodeAction.Create(
                    AddBracesTitle,
                    ct => AddBracesAsync(context.Document, construct, ct),
                    equivalenceKey: AddBracesTitle),
                diagnostic);

            if (CanJoinOntoOneLine(construct))
            {
                context.RegisterCodeFix(
                    CodeAction.Create(
                        JoinTitle,
                        ct => JoinOntoOneLineAsync(context.Document, construct, ct),
                        equivalenceKey: JoinTitle),
                    diagnostic);
            }
        }
    }

    private static async Task<Document> AddBracesAsync(
        Document document,
        SyntaxNode construct,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        var offenders = RequireBracesUnlessSingleLineAnalyzer.GetArmsNeedingBraces(construct);

        if (root is null || offenders.Count == 0)
        {
            return document;
        }

        // Every unbraced arm at once - bracing only the one that was squiggled would leave the chain
        // half-braced, which is a violation in its own right.
        var braced = construct.ReplaceNodes(offenders, (_, rewritten) => Brace(rewritten));

        return document.WithSyntaxRoot(root.ReplaceNode(construct, braced));
    }

    /// <summary>
    /// Wraps an arm in a block, leaving the brace placement and the body's indentation to the
    /// formatter so they follow whatever <c>.editorconfig</c> says rather than being baked in here.
    /// </summary>
    private static BlockSyntax Brace(StatementSyntax arm)
        => SyntaxFactory
            .Block(arm.WithLeadingTrivia(SyntaxFactory.ElasticMarker))
            .WithLeadingTrivia(arm.GetLeadingTrivia())
            .WithAdditionalAnnotations(Formatter.Annotation);

    private static async Task<Document> JoinOntoOneLineAsync(
        Document document,
        SyntaxNode construct,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);

        return root is null
            ? document
            : document.WithSyntaxRoot(root.ReplaceNode(construct, JoinOntoOneLine(construct)));
    }

    /// <summary>
    /// Whether collapsing <paramref name="construct"/> onto one line would be a pure whitespace
    /// change that still reads as one statement. Comments and directives inside it, arms that are
    /// already blocks or already span lines, and nested control flow all rule it out - in every one
    /// of those cases braces are the answer.
    /// </summary>
    private static bool CanJoinOntoOneLine(SyntaxNode construct)
    {
        var arms = RequireBracesUnlessSingleLineAnalyzer.GetArms(construct);

        if (arms.Any(arm => arm is BlockSyntax
            || arm is IfStatementSyntax or CommonForEachStatementSyntax or ForStatementSyntax
                or WhileStatementSyntax or DoStatementSyntax or UsingStatementSyntax
                or LockStatementSyntax or FixedStatementSyntax
            || !RequireBracesUnlessSingleLineAnalyzer.IsSingleLine(arm)))
        {
            return false;
        }

        return construct
            .DescendantTrivia()
            .All(trivia => trivia.IsKind(SyntaxKind.WhitespaceTrivia) || trivia.IsKind(SyntaxKind.EndOfLineTrivia));
    }

    /// <summary>
    /// Collapses every line break inside <paramref name="construct"/> to a single space. Only safe
    /// because <see cref="CanJoinOntoOneLine"/> has established that the trivia is all whitespace.
    /// </summary>
    private static SyntaxNode JoinOntoOneLine(SyntaxNode construct)
    {
        var tokens = construct.DescendantTokens().ToArray();
        var clearTrailing = new HashSet<int>();
        var collapseLeading = new HashSet<int>();

        // Stops one short: the final token's trailing trivia is the line break that separates this
        // construct from whatever follows it, and that one has to stay.
        for (var i = 0; i < tokens.Length - 1; i++)
        {
            if (!tokens[i].TrailingTrivia.Any(trivia => trivia.IsKind(SyntaxKind.EndOfLineTrivia)))
            {
                continue;
            }

            clearTrailing.Add(tokens[i].SpanStart);
            collapseLeading.Add(tokens[i + 1].SpanStart);
        }

        return construct.ReplaceTokens(tokens, (original, rewritten) =>
        {
            var result = rewritten;

            if (clearTrailing.Contains(original.SpanStart))
            {
                result = result.WithTrailingTrivia();
            }

            // The indentation of the line that's being pulled up becomes the single separating space.
            if (collapseLeading.Contains(original.SpanStart))
            {
                result = result.WithLeadingTrivia(SyntaxFactory.Space);
            }

            return result;
        });
    }
}
