using System.Linq;

using Microsoft.CodeAnalysis;

namespace Sab39.Core.CodeGen.TypedDispatch.Register;

/// <summary>
/// A <c>[DispatchRegistration]</c> method, read for the two things its signature already says.
/// </summary>
/// <remarks>
/// The attribute takes no arguments because there is nothing left to tell it: the subject parameter
/// names the dispatch root through its constraint, and the handler parameter names the generic type
/// a handler closes over its subject.
/// </remarks>
internal sealed record RegistrationMethod(IMethodSymbol Method, INamedTypeSymbol Root, INamedTypeSymbol Handler)
{
    public static RegistrationMethod? Describe(IMethodSymbol method)
    {
        if (method.TypeParameters.Length != 2) return null;
        if (RootOf(method.TypeParameters[0]) is not { } root) return null;
        if (HandlerOf(method.TypeParameters[1]) is not { } handler) return null;

        return new(method, root, handler);
    }

    private static INamedTypeSymbol? RootOf(ITypeParameterSymbol subject)
        => subject.ConstraintTypes
            .OfType<INamedTypeSymbol>()
            .FirstOrDefault(constraint => constraint.TypeKind is TypeKind.Class or TypeKind.Interface);

    /// <summary>
    /// The unbound handler type, which is what a <c>[RegisterDispatch]</c> site names to select this
    /// method.
    /// </summary>
    private static INamedTypeSymbol? HandlerOf(ITypeParameterSymbol handler)
        => handler.ConstraintTypes
            .OfType<INamedTypeSymbol>()
            .Select(constraint => constraint.OriginalDefinition)
            .FirstOrDefault(constraint => constraint.TypeParameters.Length == 1);
}
