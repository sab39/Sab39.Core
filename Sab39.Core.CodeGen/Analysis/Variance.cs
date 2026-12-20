using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

using Microsoft.CodeAnalysis;

namespace Sab39.Core.CodeGen.Analysis;

/// <summary>
/// Whether a handler interface's type parameter could carry <c>in</c> but doesn't.
/// </summary>
/// <remarks>
/// This matters because contravariance is the only thing that lets a handler declared at a base type
/// serve subjects derived from it: the generator emits a closed registration and the compiler has to
/// find a conversion from the handler to <c>IHandler&lt;TSubject&gt;</c>. Without <c>in</c> a handler
/// admits exactly the type it names, which is a quiet halving of what the ranking can do.
///
/// **Deliberately incomplete, and only ever answers "yes" when it is certain.** Real variance safety
/// is a spec rule about positions that flip as they nest, and a false positive here would advise a
/// change that does not compile - a worse outcome than the cases this stays silent on. So it accepts
/// only the obvious shapes: a member whose signature either never mentions the parameter or uses it
/// as a by-value parameter type, a set-only property of exactly that type, and a base interface
/// reached as <c>IFoo&lt;T&gt; : IBar&lt;T&gt;</c>. Anything that wraps the parameter, returns it, or
/// constrains a method's own type parameter to it ends the analysis.
/// </remarks>
internal static class Variance
{
    /// <summary>
    /// The interfaces that would all have to gain <c>in</c> for <paramref name="handler"/>'s type
    /// parameter to become contravariant, or empty when it already is one, cannot be one, or is
    /// past what this analysis will vouch for.
    /// </summary>
    /// <remarks>
    /// A whole chain rather than one interface because forgetting <c>in</c> on a layered interface
    /// set tends to mean forgetting it at every level, and naming only the outermost would send the
    /// reader to a change that does not compile on its own.
    /// </remarks>
    public static ImmutableArray<INamedTypeSymbol> MissingContravariance(INamedTypeSymbol handler)
    {
        if (handler is not { TypeKind: TypeKind.Interface, TypeParameters.Length: 1 }) return [];

        var found = ImmutableArray.CreateBuilder<INamedTypeSymbol>();
        HashSet<INamedTypeSymbol> visited = [with(SymbolEqualityComparer.Default)];

        return Walk(handler.OriginalDefinition, 0, found, visited) ? found.ToImmutable() : [];
    }

    private static bool Walk(
        INamedTypeSymbol declaration,
        int index,
        ImmutableArray<INamedTypeSymbol>.Builder found,
        HashSet<INamedTypeSymbol> visited)
    {
        var parameter = declaration.TypeParameters[index];

        // Already contravariant, so it is input-safe by the compiler's own reckoning and nothing
        // below it needs looking at.
        if (parameter.Variance == VarianceKind.In) return true;
        if (parameter.Variance == VarianceKind.Out) return false;
        if (!visited.Add(declaration)) return true;

        if (!declaration.GetMembers().All(member => IsInputSafe(member, parameter))) return false;

        foreach (var baseInterface in declaration.Interfaces)
        {
            if (!WalkBase(baseInterface, parameter, found, visited)) return false;
        }

        found.Add(declaration);
        return true;
    }

    /// <summary>
    /// A base interface matters only where it carries the parameter through, and is only analyzed
    /// where it carries it through unchanged.
    /// </summary>
    private static bool WalkBase(
        INamedTypeSymbol baseInterface,
        ITypeParameterSymbol parameter,
        ImmutableArray<INamedTypeSymbol>.Builder found,
        HashSet<INamedTypeSymbol> visited)
    {
        var arguments = baseInterface.TypeArguments;

        for (var index = 0; index < arguments.Length; index++)
        {
            if (!Mentions(arguments[index], parameter)) continue;
            if (!SymbolEqualityComparer.Default.Equals(arguments[index], parameter)) return false;
            if (!Walk(baseInterface.OriginalDefinition, index, found, visited)) return false;
        }

        return true;
    }

    private static bool IsInputSafe(ISymbol member, ITypeParameterSymbol parameter)
        => member switch
        {
            // Accessors are reached through the property or event that owns them.
            IMethodSymbol
            {
                MethodKind: MethodKind.PropertyGet or MethodKind.PropertySet
                    or MethodKind.EventAdd or MethodKind.EventRemove or MethodKind.EventRaise,
            } => true,
            IMethodSymbol method => IsInputSafe(method, parameter),
            IPropertySymbol property => IsInputSafe(property, parameter),
            IEventSymbol @event => !Mentions(@event.Type, parameter),
            IFieldSymbol field => !Mentions(field.Type, parameter),
            _ => true,
        };

    private static bool IsInputSafe(IMethodSymbol method, ITypeParameterSymbol parameter)
    {
        // A static member is exempt from nothing here: variance and static abstract members do not
        // mix, so any mention at all ends it.
        if (method.IsStatic)
        {
            return !Mentions(method.ReturnType, parameter)
                && method.Parameters.All(argument => !Mentions(argument.Type, parameter));
        }

        if (Mentions(method.ReturnType, parameter)) return false;

        if (method.TypeParameters.Any(own => own.ConstraintTypes.Any(constraint => Mentions(constraint, parameter))))
        {
            return false;
        }

        return method.Parameters.All(argument => IsInputSafe(argument, parameter));
    }

    private static bool IsInputSafe(IPropertySymbol property, ITypeParameterSymbol parameter)
    {
        if (property.IsStatic) return !Mentions(property.Type, parameter);
        if (!property.Parameters.All(argument => IsInputSafe(argument, parameter))) return false;
        if (!Mentions(property.Type, parameter)) return true;

        // Set-only is what allows the parameter to be the property's own type - a getter would put
        // it in output position and settle the question the other way.
        return property.GetMethod is null
            && SymbolEqualityComparer.Default.Equals(property.Type, parameter);
    }

    private static bool IsInputSafe(IParameterSymbol argument, ITypeParameterSymbol parameter)
        => !Mentions(argument.Type, parameter)
            || (argument.RefKind == RefKind.None
                && SymbolEqualityComparer.Default.Equals(argument.Type, parameter));

    private static bool Mentions(ITypeSymbol type, ITypeParameterSymbol parameter)
        => Symbols.Mentions(type, parameter);
}
