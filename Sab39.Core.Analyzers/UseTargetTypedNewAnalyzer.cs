using System.Collections.Immutable;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Sab39.Core.Analyzers;

/// <summary>
/// House style is 'var' everywhere, except that an object creation names its type on the left and
/// uses a target-typed 'new' on the right: <c>Foo x = new(...)</c>.
/// </summary>
/// <remarks>
/// This covers local declarations in both the forms that need fixing - <c>var x = new Foo(...)</c>
/// and <c>Foo x = new Foo(...)</c> - because the built-in IDE0090 stands down on any declaration
/// where the 'var' preference applies, rather than offer a fix that competes with it. IDE0090 is
/// still left on for the contexts 'var' was never legal in (fields, returns, arguments).
/// <see cref="ExplicitTypeForObjectCreationSuppressor"/> is what stops IDE0007 arguing back.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UseTargetTypedNewAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "SAB0001";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        title: "Use an explicit type and a target-typed 'new'",
        messageFormat: "Declare '{1}' as '{0} {1} = new(...)'",
        category: "Style",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "'var' is preferred everywhere the type isn't already spelled out on the right. "
            + "When the initializer is an object creation the type is better placed on the left, "
            + "leaving a target-typed 'new' on the right.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(Analyze, SyntaxKind.VariableDeclaration);
    }

    private static void Analyze(SyntaxNodeAnalysisContext context)
    {
        var declaration = (VariableDeclarationSyntax)context.Node;
        var objectCreation = GetRewritableObjectCreation(declaration, context.SemanticModel, context.CancellationToken);

        if (objectCreation is null)
        {
            return;
        }

        // Point at whichever end of the declaration actually changes: the 'var' that gains a type,
        // or the 'new Foo' that loses one.
        var location = declaration.Type.IsVar ? declaration.Type : objectCreation.Type;
        var type = context.SemanticModel.GetTypeInfo(objectCreation, context.CancellationToken).Type!;

        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            location.GetLocation(),
            type.ToMinimalDisplayString(context.SemanticModel, declaration.Type.SpanStart),
            declaration.Variables[0].Identifier.ValueText));
    }

    /// <summary>
    /// Returns the initializer of a single-variable local declaration when it's an explicit
    /// <c>new Foo(...)</c> that should become a target-typed <c>new(...)</c>, or
    /// <see langword="null"/> when the declaration isn't one we rewrite. Anonymous types, array
    /// creations and collection expressions are all distinct syntax nodes, so they're excluded by
    /// the pattern alone.
    /// </summary>
    internal static ObjectCreationExpressionSyntax? GetRewritableObjectCreation(
        VariableDeclarationSyntax declaration,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        // Fields share VariableDeclarationSyntax with locals, so match the three parents that make
        // this a local - the ones where 'var' was an option. IDE0090 already owns everywhere else.
        if (declaration.Parent is not (LocalDeclarationStatementSyntax or ForStatementSyntax or UsingStatementSyntax))
        {
            return null;
        }

        if (declaration.Variables.Count != 1
            || declaration.Variables[0].Initializer?.Value is not ObjectCreationExpressionSyntax objectCreation)
        {
            return null;
        }

        var createdType = semanticModel.GetTypeInfo(objectCreation, cancellationToken).Type;

        if (createdType is null || createdType.TypeKind == TypeKind.Error)
        {
            return null;
        }

        if (declaration.Type.IsVar)
        {
            return objectCreation;
        }

        // An explicit type only collapses to 'new()' when it's exactly the type being created.
        // 'IFoo x = new Foo()' and 'Foo x = new DerivedFoo()' both have to stay as they are, and so
        // does 'int? x = new int()' - 'int? x = new()' would be null rather than zero.
        var declaredType = semanticModel.GetTypeInfo(declaration.Type, cancellationToken).Type;

        return SymbolEqualityComparer.Default.Equals(declaredType, createdType) ? objectCreation : null;
    }
}
