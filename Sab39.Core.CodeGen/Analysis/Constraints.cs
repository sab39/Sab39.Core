using System.Linq;

using Microsoft.CodeAnalysis;

namespace Sab39.Core.CodeGen.Analysis;

/// <summary>
/// Whether one type could be written as the argument for a given type parameter.
/// </summary>
/// <remarks>
/// Roslyn exposes every piece of a constraint - <c>ConstraintTypes</c>,
/// <c>HasReferenceTypeConstraint</c>, <c>HasConstructorConstraint</c> and the rest - and nothing
/// that answers the question, so this is hand-rolled.
///
/// Being wrong in the two directions costs differently, which is why the uncertain cases say no. A
/// false yes closes a generic over something that does not satisfy it and the failure lands as a
/// constraint error inside generated code, where nobody wrote anything; a false no leaves a pairing
/// unregistered, which shows up as the ordinary "no handler for this subject" that the design
/// already allows for and a hand-written registration already fixes.
/// </remarks>
internal static class Constraints
{
    public static bool SatisfiedBy(ITypeParameterSymbol parameter, ITypeSymbol argument, Compilation compilation)
    {
        if (parameter.HasReferenceTypeConstraint && !argument.IsReferenceType) return false;
        if (parameter.HasValueTypeConstraint && !argument.IsValueType) return false;
        if (parameter.HasUnmanagedTypeConstraint && !argument.IsUnmanagedType) return false;
        if (parameter.HasConstructorConstraint && !HasParameterlessConstructor(argument)) return false;

        return parameter.ConstraintTypes.All(constraint => Satisfies(argument, constraint, parameter, compilation));
    }

    /// <summary>
    /// A constraint may name the parameter it constrains - <c>where T : IComparable&lt;T&gt;</c> -
    /// so the argument goes in before the question is asked.
    /// </summary>
    private static bool Satisfies(
        ITypeSymbol argument,
        ITypeSymbol constraint,
        ITypeParameterSymbol parameter,
        Compilation compilation)
        => Substitute(constraint, parameter, argument, compilation) is { } substituted
            && Symbols.Convert(compilation, argument, substituted)
                is { IsIdentity: true } or { IsReference: true } or { IsBoxing: true };

    private static bool HasParameterlessConstructor(ITypeSymbol argument)
        => argument.IsValueType
            || (argument is INamedTypeSymbol named
                && named.InstanceConstructors.Any(constructor
                    => constructor.Parameters.IsEmpty
                        && constructor.DeclaredAccessibility == Accessibility.Public));

    /// <summary>
    /// <paramref name="type"/> with every occurrence of <paramref name="parameter"/> replaced, or
    /// null where that cannot be written down.
    /// </summary>
    private static ITypeSymbol? Substitute(
        ITypeSymbol type,
        ITypeParameterSymbol parameter,
        ITypeSymbol replacement,
        Compilation compilation)
    {
        if (SymbolEqualityComparer.Default.Equals(type, parameter)) return replacement;
        if (!Symbols.Mentions(type, parameter)) return type;

        switch (type)
        {
            case IArrayTypeSymbol array:
            {
                var element = Substitute(array.ElementType, parameter, replacement, compilation);

                return element is null ? null : compilation.CreateArrayTypeSymbol(element, array.Rank);
            }

            case INamedTypeSymbol named when named.ContainingType is null || !Symbols.Mentions(named.ContainingType, parameter):
            {
                var arguments = named.TypeArguments
                    .Select(argument => Substitute(argument, parameter, replacement, compilation))
                    .ToArray();

                return arguments.Any(argument => argument is null)
                    ? null
                    : named.OriginalDefinition.Construct([.. arguments!]);
            }

            // A parameter carried by an enclosing type, a pointer, a function pointer: expressible
            // in principle, and not worth guessing at.
            default: return null;
        }
    }
}
