using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using System.Threading;

using Sab39.Core.CodeGen.Analysis;
using Sab39.Core.CodeGen.TypedDispatch;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Sab39.Core.CodeGen.TypedDispatch.Accept;

/// <summary>
/// Writes the <c>Accept</c> member into every type implementing <c>IDispatchable&lt;TRoot&gt;</c>.
/// </summary>
/// <remarks>
/// The body is always <c>dispatcher.Dispatch(this)</c> - inside a type body <c>this</c> is
/// statically the concrete type - so the member carries no information beyond the type it sits in,
/// which is exactly what makes it worth generating. No annotation is involved: implementing the
/// interface is the whole trigger, read off <c>AllInterfaces</c> rather than off a named base type,
/// so a root may be a class or an interface and a type may name more than one.
/// </remarks>
[Generator(LanguageNames.CSharp)]
public sealed class AcceptGenerator : IIncrementalGenerator
{
    private static readonly DiagnosticDescriptor mustBePartial = new(
        id: "SAB0201",
        title: "Dispatch subject must be partial",
        messageFormat: "'{0}' must be declared partial so that its Accept member can be generated",
        category: "Sab39.Core.CodeGen",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor acceptIsGenerated = new(
        id: "SAB0202",
        title: "Accept member is generated",
        messageFormat: "'{0}' declares its own Accept for root '{1}', so none is generated for it",
        category: "Sab39.Core.CodeGen",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "The member is written for every type implementing IDispatchable. Writing one by "
            + "hand is usually a leftover rather than a decision; suppress this where it genuinely is one.");

    private static readonly DiagnosticDescriptor notConvertibleToRoot = new(
        id: "SAB0203",
        title: "Dispatch subject is not convertible to its root",
        messageFormat: "'{0}' implements IDispatchable<{1}> but is not convertible to '{1}'",
        category: "Sab39.Core.CodeGen",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Implementing IDispatchable for an unrelated root is legal C# but cannot dispatch. "
            + "Reporting it here keeps it from surfacing as a constraint failure inside generated code.");

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var targets = context.SyntaxProvider
            .CreateSyntaxProvider(
                static (node, _) => node is ClassDeclarationSyntax or RecordDeclarationSyntax or StructDeclarationSyntax,
                static (syntaxContext, cancellationToken) => Describe(syntaxContext, cancellationToken))
            .Where(target => target is not null)
            .Select((target, _) => target!);

        context.RegisterSourceOutput(targets, Emit);
    }

    private static void Emit(SourceProductionContext context, AcceptTarget target)
    {
        foreach (var diagnostic in target.Diagnostics) context.ReportDiagnostic(diagnostic);

        if (target.Source is { } source) context.AddSource(target.HintName, SourceText.From(source, Encoding.UTF8));
    }

    private static AcceptTarget? Describe(GeneratorSyntaxContext context, CancellationToken cancellationToken)
    {
        var declaration = (TypeDeclarationSyntax)context.Node;

        if (context.SemanticModel.GetDeclaredSymbol(declaration, cancellationToken) is not INamedTypeSymbol type) return null;
        if (type.IsStatic) return null;
        if (context.SemanticModel.Compilation.GetTypeByMetadataName(DispatchNames.Dispatchable) is not { } dispatchable) return null;
        if (context.SemanticModel.Compilation.GetTypeByMetadataName(DispatchNames.Dispatcher) is not { } dispatcher) return null;

        var roots = Roots(type, dispatchable);
        if (roots.IsEmpty) return null;

        // A partial type arrives here once per part. Only the first one answers for it, so a type
        // split across files neither generates twice nor reports the same diagnostic twice.
        if (type.DeclaringSyntaxReferences.Length > 1
            && type.DeclaringSyntaxReferences[0].GetSyntax(cancellationToken) != declaration)
        {
            return null;
        }

        var diagnostics = ImmutableArray.CreateBuilder<Diagnostic>();
        var members = ImmutableArray.CreateBuilder<string>();

        foreach (var root in roots)
        {
            if (!IsConvertibleTo(type, root))
            {
                diagnostics.Add(Diagnostic.Create(
                    notConvertibleToRoot,
                    declaration.Identifier.GetLocation(),
                    type.Name,
                    Symbols.Name(root)));

                continue;
            }

            if (DeclaredAccept(type, root, dispatcher) is { } existing)
            {
                diagnostics.Add(Diagnostic.Create(
                    acceptIsGenerated,
                    existing.Locations.FirstOrDefault(),
                    type.Name,
                    Symbols.Name(root)));

                continue;
            }

            if (Member(type, root, dispatchable) is { } member) members.Add(member);
        }

        if (members.Count > 0 && !Symbols.IsPartialThroughout(type))
        {
            return new(
                Symbols.HintNameFor(type, "Accept"),
                null,
                [.. diagnostics, Diagnostic.Create(mustBePartial, declaration.Identifier.GetLocation(), type.Name)]);
        }

        return new(
            Symbols.HintNameFor(type, "Accept"),
            members.Count > 0 ? Render(type, members) : null,
            diagnostics.ToImmutable());
    }

    /// <summary>
    /// Every root this type is dispatchable for, ordered so that what gets written is a property of
    /// the code rather than of the order the interfaces happened to come back in.
    /// </summary>
    private static ImmutableArray<INamedTypeSymbol> Roots(INamedTypeSymbol type, INamedTypeSymbol dispatchable)
        => [.. type.AllInterfaces
            .Where(candidate => SymbolEqualityComparer.Default.Equals(candidate.OriginalDefinition, dispatchable))
            .Select(candidate => candidate.TypeArguments[0])
            .OfType<INamedTypeSymbol>()
            .OrderBy(Symbols.Name, System.StringComparer.Ordinal)];

    /// <summary>
    /// The one line that decides <c>abstract</c> / <c>virtual</c> / <c>override</c>, or that there
    /// is nothing to write at all.
    /// </summary>
    /// <remarks>
    /// Whether anything above already answers for this root is asked structurally - does a base type
    /// implement <c>IDispatchable&lt;TRoot&gt;</c> - rather than by looking for an inherited
    /// <c>Accept</c>. It has to be: a base class in this same compilation gets its member from this
    /// same generator, and one generator cannot see another's output, so a symbol search would find
    /// nothing and write <c>virtual</c> where <c>override</c> was needed.
    ///
    /// The chain this produces is what makes an interface root safe. An interface cannot require
    /// each concrete implementor to re-declare a member, but an unreached derived type inherits an
    /// override that is still virtual, so any generated override below it wins anyway.
    /// </remarks>
    private static string? Member(INamedTypeSymbol type, INamedTypeSymbol root, INamedTypeSymbol dispatchable)
    {
        var signature = $"TResult Accept<TResult>({DispatchNames.QualifiedDispatcher}<{Symbols.Name(root)}, TResult> dispatcher)";
        var inherited = type.BaseType is { } baseType && IsDispatchableFor(baseType, root, dispatchable);

        if (type.IsAbstract) return inherited ? null : $"public abstract {signature};";
        if (inherited) return $"public override {signature} => dispatcher.Dispatch(this);";

        // A sealed type has nothing below it to override, so the modifier would be noise.
        return type.IsSealed
            ? $"public {signature} => dispatcher.Dispatch(this);"
            : $"public virtual {signature} => dispatcher.Dispatch(this);";
    }

    private static bool IsDispatchableFor(INamedTypeSymbol type, INamedTypeSymbol root, INamedTypeSymbol dispatchable)
        => type.AllInterfaces.Any(candidate
            => SymbolEqualityComparer.Default.Equals(candidate.OriginalDefinition, dispatchable)
                && SymbolEqualityComparer.Default.Equals(candidate.TypeArguments[0], root));

    /// <summary>
    /// The type's own <c>Accept</c> for this root, if it has one. An inherited one doesn't count -
    /// overriding it is the entire job.
    /// </summary>
    private static IMethodSymbol? DeclaredAccept(INamedTypeSymbol type, INamedTypeSymbol root, INamedTypeSymbol dispatcher)
        => type.GetMembers("Accept")
            .OfType<IMethodSymbol>()
            .FirstOrDefault(method => method is { Arity: 1, Parameters.Length: 1 }
                && method.Parameters[0].Type is INamedTypeSymbol parameter
                && SymbolEqualityComparer.Default.Equals(parameter.OriginalDefinition, dispatcher)
                && SymbolEqualityComparer.Default.Equals(parameter.TypeArguments[0], root));

    private static bool IsConvertibleTo(INamedTypeSymbol type, INamedTypeSymbol root)
        => Symbols.Hierarchy(type).Any(current => SymbolEqualityComparer.Default.Equals(current, root))
            || type.AllInterfaces.Any(current => SymbolEqualityComparer.Default.Equals(current, root));

    private static string Render(INamedTypeSymbol type, IEnumerable<string> members)
    {
        StringBuilder builder = new();
        builder.AppendLine("// <auto-generated/>");
        builder.AppendLine("#nullable enable");
        builder.AppendLine();

        var depth = 0;

        if (!type.ContainingNamespace.IsGlobalNamespace)
        {
            builder.AppendLine($"namespace {type.ContainingNamespace.ToDisplayString()}");
            builder.AppendLine("{");
            depth++;
        }

        foreach (var container in Symbols.Containers(type))
        {
            builder.AppendLine($"{Symbols.Indent(depth)}partial {Symbols.Keyword(container)} {Symbols.NameWithTypeParameters(container)}");
            builder.AppendLine($"{Symbols.Indent(depth)}{{");
            depth++;
        }

        builder.AppendLine($"{Symbols.Indent(depth)}partial {Symbols.Keyword(type)} {Symbols.NameWithTypeParameters(type)}");
        builder.AppendLine($"{Symbols.Indent(depth)}{{");

        var first = true;

        foreach (var member in members)
        {
            if (!first) builder.AppendLine();

            first = false;
            builder.AppendLine($"{Symbols.Indent(depth + 1)}/// <inheritdoc />");
            builder.AppendLine($"{Symbols.Indent(depth + 1)}{member}");
        }

        builder.AppendLine($"{Symbols.Indent(depth)}}}");

        while (depth > 0)
        {
            depth--;
            builder.AppendLine($"{Symbols.Indent(depth)}}}");
        }

        return builder.ToString();
    }
}
