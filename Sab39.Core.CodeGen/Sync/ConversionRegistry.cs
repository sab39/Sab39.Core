using System.Collections.Generic;
using System.Linq;
using System.Threading;

using Sab39.Core.CodeGen.Analysis;

using Microsoft.CodeAnalysis;

namespace Sab39.Core.CodeGen.Sync;

/// <summary>
/// The conversions available in a compilation, keyed by the pair of types they bridge.
/// </summary>
internal sealed class ConversionRegistry(IReadOnlyDictionary<string, ConversionCall> conversions)
{
    private readonly IReadOnlyDictionary<string, ConversionCall> conversions = conversions;

    /// <summary>
    /// The conversion from <paramref name="from"/> to <paramref name="to"/>, or null when the two
    /// types already agree and none is needed.
    /// </summary>
    public ConversionCall? Find(ITypeSymbol from, ITypeSymbol to)
    {
        if (SymbolEqualityComparer.Default.Equals(from, to)) return null;

        return this.conversions.TryGetValue(KeyFor(from, to), out var conversion) ? conversion : null;
    }

    public bool Bridges(ITypeSymbol from, ITypeSymbol to)
        => SymbolEqualityComparer.Default.Equals(from, to) || this.conversions.ContainsKey(KeyFor(from, to));

    public static ConversionRegistry Build(Compilation compilation, INamedTypeSymbol marker, CancellationToken cancellationToken)
    {
        Dictionary<string, ConversionCall> found = [];

        var candidates = Symbols.Assemblies(compilation, marker.ContainingAssembly.Name)
            .SelectMany(assembly => Symbols.Types(assembly.GlobalNamespace, cancellationToken))
            .Where(type => Symbols.HasAttribute(type, marker));

        foreach (var method in candidates.SelectMany(Methods).Where(method => Symbols.HasAttribute(method, marker)))
        {
            if (SourceOf(method) is not { } source) continue;

            // First registration wins, so a later assembly can't quietly displace a conversion that
            // callers are already compiled against.
            var key = KeyFor(source, method.ReturnType);
            if (found.ContainsKey(key)) continue;

            found[key] = new(
                method.Name,
                Symbols.Name(method.ContainingType),
                method.ContainingType.ContainingNamespace.ToDisplayString(),
                IsExtension(method));
        }

        return new(found);
    }

    private static IEnumerable<IMethodSymbol> Methods(INamedTypeSymbol type)
        => type.GetMembers()
            .OfType<IMethodSymbol>()
            .Concat(type.GetTypeMembers().SelectMany(Methods));

    /// <summary>
    /// The type a conversion converts from: its extension receiver where it is an extension member -
    /// in either the classic or the extension-block form - and its only parameter otherwise.
    /// </summary>
    private static ITypeSymbol? SourceOf(IMethodSymbol method)
    {
        if (method.ContainingType.ExtensionParameter is { } receiver) return receiver.Type;
        if (method.IsExtensionMethod) return method.Parameters.FirstOrDefault()?.Type;
        if (method.Parameters.Length == 1) return method.Parameters[0].Type;

        return null;
    }

    private static bool IsExtension(IMethodSymbol method)
        => method.ContainingType.ExtensionParameter is not null || method.IsExtensionMethod;

    private static string KeyFor(ITypeSymbol from, ITypeSymbol to) => $"{Symbols.Name(from)}=>{Symbols.Name(to)}";
}
