using System.Collections.Generic;
using System.Linq;
using System.Threading;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Sab39.Core.CodeGen.Analysis;

/// <summary>
/// The symbol-walking this generator does more than once.
/// </summary>
internal static class Symbols
{
    public static string Name(ISymbol symbol) => symbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

    /// <summary>
    /// This compilation plus every referenced assembly that could carry something declared against
    /// one of <paramref name="anchorAssemblies"/> - which means the ones referencing an anchor, and
    /// the anchors themselves.
    /// </summary>
    /// <remarks>
    /// More than one anchor because a sweep pairing two things has to see both: a subject lives in a
    /// layer that knows the dispatch root and nothing about handlers, and neither layer's set alone
    /// reaches the other.
    /// </remarks>
    public static IEnumerable<IAssemblySymbol> Assemblies(Compilation compilation, params string[] anchorAssemblies)
        => compilation.SourceModule.ReferencedAssemblySymbols
            .Where(assembly => anchorAssemblies.Any(anchor => assembly.Name == anchor || References(assembly, anchor)))
            .Prepend(compilation.Assembly);

    private static bool References(IAssemblySymbol assembly, string anchorAssembly)
        => assembly.Modules.Any(module
            => module.ReferencedAssemblies.Any(identity => identity.Name == anchorAssembly));

    public static IEnumerable<INamedTypeSymbol> Types(INamespaceOrTypeSymbol container, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        foreach (var member in container.GetMembers().OfType<INamespaceOrTypeSymbol>())
        {
            if (member is INamedTypeSymbol type) yield return type;

            foreach (var nested in Types(member, cancellationToken)) yield return nested;
        }
    }

    /// <summary>
    /// How <paramref name="source"/> reaches <paramref name="destination"/>, if it does.
    /// </summary>
    /// <remarks>
    /// The C#-specific classification rather than <c>ClassifyCommonConversion</c>, which cannot tell
    /// boxing from the rest - and boxing is exactly what decides whether a value type satisfies an
    /// interface constraint. The cast is safe: these generators are registered for C# only.
    /// </remarks>
    public static Conversion Convert(Compilation compilation, ITypeSymbol source, ITypeSymbol destination)
        => ((CSharpCompilation)compilation).ClassifyConversion(source, destination);

    public static bool HasAttribute(ISymbol symbol, INamedTypeSymbol attribute)
        => AttributesOn(symbol, attribute).Any();

    public static IEnumerable<AttributeData> AttributesOn(ISymbol symbol, INamedTypeSymbol attribute)
        => symbol.GetAttributes()
            .Where(data => SymbolEqualityComparer.Default.Equals(data.AttributeClass, attribute));

    /// <summary>
    /// The first member of <paramref name="type"/> or its bases with this name.
    /// </summary>
    public static ISymbol? Lookup(INamedTypeSymbol type, string name)
        => Hierarchy(type).SelectMany(current => current.GetMembers(name)).FirstOrDefault();

    public static IEnumerable<INamedTypeSymbol> Hierarchy(INamedTypeSymbol type)
        => type.BaseType is null ? [type] : Hierarchy(type.BaseType).Prepend(type);

    /// <summary>
    /// Whether <paramref name="parameter"/> appears anywhere inside <paramref name="type"/>.
    /// </summary>
    public static bool Mentions(ITypeSymbol type, ITypeParameterSymbol parameter)
        => type switch
        {
            ITypeParameterSymbol candidate => SymbolEqualityComparer.Default.Equals(candidate, parameter),
            IArrayTypeSymbol array => Mentions(array.ElementType, parameter),
            IPointerTypeSymbol pointer => Mentions(pointer.PointedAtType, parameter),
            INamedTypeSymbol named => named.TypeArguments.Any(argument => Mentions(argument, parameter))
                || (named.ContainingType is { } container && Mentions(container, parameter)),
            _ => false,
        };

    public static ITypeSymbol? TypeOf(ISymbol member)
        => member switch
        {
            IPropertySymbol property => property.Type,
            IFieldSymbol field => field.Type,
            _ => null,
        };

    public static bool IsPartialThroughout(INamedTypeSymbol type)
        => IsPartial(type) && (type.ContainingType is null || IsPartialThroughout(type.ContainingType));

    public static bool IsPartial(ISymbol symbol)
        => symbol.DeclaringSyntaxReferences
            .Select(reference => reference.GetSyntax())
            .OfType<MemberDeclarationSyntax>()
            .Any(syntax => syntax.Modifiers.Any(SyntaxKind.PartialKeyword));

    /// <summary>
    /// The containing types of <paramref name="type"/>, outermost first, so a nested type can be
    /// reopened through its enclosing declarations.
    /// </summary>
    public static IEnumerable<INamedTypeSymbol> Containers(INamedTypeSymbol type)
        => type.ContainingType is null
            ? []
            : Containers(type.ContainingType).Append(type.ContainingType);

    public static string Keyword(INamedTypeSymbol type)
        => type.TypeKind switch
        {
            TypeKind.Interface => "interface",
            TypeKind.Struct => type.IsRecord ? "record struct" : "struct",
            _ => type.IsRecord ? "record" : "class",
        };

    /// <summary>
    /// Constraints are deliberately left off: a partial declaration may omit them entirely, and
    /// repeating them would only create a second place for them to disagree.
    /// </summary>
    public static string NameWithTypeParameters(INamedTypeSymbol type)
        => type.TypeParameters.IsEmpty
            ? type.Name
            : $"{type.Name}<{string.Join(", ", type.TypeParameters.Select(parameter => parameter.Name))}>";

    public static string Accessibility(ISymbol symbol)
        => symbol.DeclaredAccessibility switch
        {
            Microsoft.CodeAnalysis.Accessibility.Public => "public",
            Microsoft.CodeAnalysis.Accessibility.Internal => "internal",
            Microsoft.CodeAnalysis.Accessibility.Protected => "protected",
            Microsoft.CodeAnalysis.Accessibility.ProtectedOrInternal => "protected internal",
            Microsoft.CodeAnalysis.Accessibility.ProtectedAndInternal => "private protected",
            _ => "private",
        };

    public static string HintNameFor(INamedTypeSymbol type, string suffix)
    {
        var name = Name(type).Replace("global::", string.Empty);
        string sanitized = new(name.Select(character => char.IsLetterOrDigit(character) ? character : '_').ToArray());

        return $"{sanitized}.{suffix}.g.cs";
    }

    public static string Indent(int depth) => new(' ', depth * 4);
}
