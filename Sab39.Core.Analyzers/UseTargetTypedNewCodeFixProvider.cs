using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Sab39.Core.Analyzers;

/// <summary>
/// Rewrites <c>var x = new Foo(...)</c> to <c>Foo x = new(...)</c>.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(UseTargetTypedNewCodeFixProvider)), Shared]
public sealed class UseTargetTypedNewCodeFixProvider : CodeFixProvider
{
    private const string Title = "Use an explicit type and a target-typed 'new'";

    public override ImmutableArray<string> FixableDiagnosticIds => [UseTargetTypedNewAnalyzer.DiagnosticId];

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
            var declaration = root.FindNode(diagnostic.Location.SourceSpan)
                .FirstAncestorOrSelf<VariableDeclarationSyntax>();

            if (declaration is null)
            {
                continue;
            }

            context.RegisterCodeFix(
                CodeAction.Create(Title, ct => FixAsync(context.Document, declaration, ct), equivalenceKey: Title),
                diagnostic);
        }
    }

    private static async Task<Document> FixAsync(
        Document document,
        VariableDeclarationSyntax declaration,
        CancellationToken cancellationToken)
    {
        var semanticModel = await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);

        if (semanticModel is null || root is null)
        {
            return document;
        }

        var objectCreation = UseTargetTypedNewAnalyzer.GetRewritableObjectCreation(declaration, semanticModel, cancellationToken);

        if (objectCreation is null)
        {
            return document;
        }

        // An object creation with only an initializer has no argument list, but dropping the parens
        // as well would turn 'new { A = 1 }' into an anonymous object, so supply an empty one.
        var targetTypedNew = SyntaxFactory
            .ImplicitObjectCreationExpression(
                objectCreation.ArgumentList ?? SyntaxFactory.ArgumentList(),
                objectCreation.Initializer)
            .WithTriviaFrom(objectCreation);

        var rewritten = declaration.ReplaceNode(objectCreation, targetTypedNew);

        // Only 'var' needs a type putting in; an explicit one is already exactly right, and
        // rewriting it would silently re-qualify however the author chose to spell it.
        if (declaration.Type.IsVar)
        {
            var type = semanticModel.GetTypeInfo(objectCreation, cancellationToken).Type!;

            rewritten = rewritten.WithType(SyntaxFactory
                .ParseTypeName(type.ToMinimalDisplayString(semanticModel, declaration.Type.SpanStart))
                .WithTriviaFrom(declaration.Type));
        }

        return document.WithSyntaxRoot(root.ReplaceNode(declaration, rewritten));
    }
}
