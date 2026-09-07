using System;

namespace Sab39.Core.TypedDispatch;

/// <summary>
/// Marks a partial method to be implemented with a registration call for every subject/handler
/// pairing the compilation can see.
/// </summary>
/// <remarks>
/// Nothing is generated for a compilation that marks no method, which is what makes the whole
/// mechanism opt-in and is why the host names the method rather than the generator inventing one.
/// It also gives the diagnostics somewhere to point: subjects and handlers arrive as metadata
/// symbols with no source location, and this attribute is in the host's own source.
///
/// The partial method cannot live in an <c>extension</c> block - a partial member must be declared
/// within a partial type, and an extension declaration is itself the containing type and cannot be
/// partial (CS0751). It goes in a <c>partial static class</c> with classic <c>this</c>-parameter
/// syntax.
/// </remarks>
/// <param name="handlerType">
/// The unbound generic handler type, which selects which <see cref="DispatchRegistrationAttribute"/>
/// method to call - the one whose handler constraint has this as its original definition. Named as a
/// type rather than by name because <c>nameof</c> cannot name an extension method as one (CS8093),
/// and this is compiler-checked besides.
/// </param>
[AttributeUsage(AttributeTargets.Method)]
public sealed class RegisterDispatchAttribute(Type handlerType) : Attribute
{
    public Type HandlerType { get; } = handlerType;
}
