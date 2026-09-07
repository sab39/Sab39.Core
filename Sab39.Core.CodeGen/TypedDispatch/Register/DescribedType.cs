using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

using Sab39.Core.CodeGen.Analysis;

using Microsoft.CodeAnalysis;

namespace Sab39.Core.CodeGen.TypedDispatch.Register;

/// <summary>
/// What a handler says it handles: a class, plus a set of interfaces, each closed over inheritance.
/// </summary>
/// <remarks>
/// <c>&lt;Target&gt;</c> describes <c>Target</c> and every interface <c>Target</c> implements;
/// <c>&lt;T&gt; where T : Target, IFoo</c> describes <c>Target</c> plus <c>IFoo</c> and everything
/// each of those implies.
///
/// **This is not the set of subjects a handler admits, and the two come apart on the first example
/// that matters.** <c>&lt;Target&gt;</c> admits exactly <c>Target</c>, while
/// <c>&lt;T&gt; where T : Target, IFoo</c> admits every <c>IFoo</c> under <c>Target</c> - a strictly
/// larger set, and the one that wins. Reaching for "smallest admitted set" gets the interface half
/// backwards.
///
/// Interfaces are held by name because the only question asked of them is superset, and a name is
/// both a stable key and a deterministic one.
/// </remarks>
internal sealed class DescribedType(INamedTypeSymbol? classPart, ImmutableHashSet<string> interfaces)
{
    public INamedTypeSymbol? Class { get; } = classPart;

    public ImmutableHashSet<string> Interfaces { get; } = interfaces;

    public static DescribedType Of(IEnumerable<INamedTypeSymbol> described)
    {
        INamedTypeSymbol? classPart = null;
        var interfaces = ImmutableHashSet.CreateBuilder<string>();

        foreach (var type in described)
        {
            if (type.TypeKind == TypeKind.Interface)
            {
                interfaces.Add(Symbols.Name(type));
            }
            else
            {
                classPart = MoreDerived(classPart, type);
            }

            foreach (var implemented in type.AllInterfaces) interfaces.Add(Symbols.Name(implemented));
        }

        return new(classPart, interfaces.ToImmutable());
    }

    /// <summary>
    /// Half of the specificity ranking: nearer class, and no interface given up to get there.
    /// </summary>
    /// <remarks>
    /// A partial order on purpose. Where neither side dominates - a nearer class on one against a
    /// strictly larger interface set on the other - the two are equally specific, and that is the
    /// ambiguity the generator refuses rather than breaks.
    /// </remarks>
    public bool AtLeastAsSpecificAs(DescribedType other)
        => ClassAtLeastAsSpecific(this.Class, other.Class) && this.Interfaces.IsSupersetOf(other.Interfaces);

    /// <summary>
    /// No class at all is the least specific thing there is, so anything beats it and it beats only
    /// itself.
    /// </summary>
    private static bool ClassAtLeastAsSpecific(INamedTypeSymbol? left, INamedTypeSymbol? right)
        => right is null || (left is not null && DerivesFrom(left, right));

    private static INamedTypeSymbol MoreDerived(INamedTypeSymbol? left, INamedTypeSymbol right)
    {
        if (left is null) return right;
        if (DerivesFrom(right, left)) return right;
        if (DerivesFrom(left, right)) return left;

        // Unrelated classes, which only happens where a handler names more than one. Ordered so the
        // answer is a property of the code rather than of the walk, and left for the ranking to
        // call a tie.
        return System.StringComparer.Ordinal.Compare(Symbols.Name(left), Symbols.Name(right)) <= 0 ? left : right;
    }

    private static bool DerivesFrom(INamedTypeSymbol type, INamedTypeSymbol candidate)
        => Symbols.Hierarchy(type).Any(current => SymbolEqualityComparer.Default.Equals(current, candidate));
}
