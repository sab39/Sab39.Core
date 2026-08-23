using System.Collections.Immutable;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Sab39.Core.Analyzers;

/// <summary>
/// The editorconfig asks for 'var' in every circumstance, which is right everywhere except object
/// creations - and there's no editorconfig knob that carves out only those (the closest,
/// csharp_style_var_when_type_is_apparent, also covers casts and factory methods, where 'var' is
/// still wanted). So IDE0007 is left on and silenced here for exactly the declarations
/// <see cref="UseTargetTypedNewAnalyzer"/> takes over.
/// </summary>
/// <remarks>
/// Deliberately retained despite currently being inert. As of Roslyn 5.9 the built-in use-var
/// analyzer already declines to offer 'var' for any object creation - both 'Foo x = new Foo()' and
/// 'Foo x = new()' - so at build time this suppresses nothing, and toggling it off produces
/// identical diagnostics. It's kept as insurance: it costs one pass over IDE0007 diagnostics per
/// compilation, and if a future Roslyn starts offering 'var' on either form the rule would
/// otherwise be permanently at war with itself. Delete it only after re-checking those two forms.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ExplicitTypeForObjectCreationSuppressor : DiagnosticSuppressor
{
    private static readonly SuppressionDescriptor rule = new(
        id: "SABS0001",
        suppressedDiagnosticId: "IDE0007",
        justification: "An object creation names its type on the left and uses a target-typed 'new' (SAB0001).");

    public override ImmutableArray<SuppressionDescriptor> SupportedSuppressions => [rule];

    public override void ReportSuppressions(SuppressionAnalysisContext context)
    {
        foreach (var diagnostic in context.ReportedDiagnostics)
        {
            if (ShouldSuppress(diagnostic, context.CancellationToken))
            {
                context.ReportSuppression(Suppression.Create(rule, diagnostic));
            }
        }
    }

    /// <summary>
    /// Matches implicit object creations as well as explicit ones: <c>Foo x = new();</c> is the form
    /// this whole rule is steering towards, so it must not be left squiggled even if a future Roslyn
    /// starts offering 'var' for it.
    /// </summary>
    private static bool ShouldSuppress(Diagnostic diagnostic, CancellationToken cancellationToken)
    {
        var tree = diagnostic.Location.SourceTree;

        if (tree is null)
        {
            return false;
        }

        var node = tree.GetRoot(cancellationToken).FindNode(diagnostic.Location.SourceSpan);
        var declaration = node.FirstAncestorOrSelf<VariableDeclarationSyntax>();

        if (declaration is null || declaration.Variables.Count != 1)
        {
            return false;
        }

        return declaration.Variables[0].Initializer?.Value
            is ObjectCreationExpressionSyntax or ImplicitObjectCreationExpressionSyntax;
    }
}
