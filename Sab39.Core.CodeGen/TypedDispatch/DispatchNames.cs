namespace Sab39.Core.CodeGen.TypedDispatch;

/// <summary>
/// The metadata names of the abstractions both halves are written against.
/// </summary>
/// <remarks>
/// Shared because the two generators are independent of each other but not of these: the accepting
/// half writes the member that hands a subject over, and the registering half checks that a root is
/// dispatchable at all, so both have to name the same interfaces.
/// </remarks>
internal static class DispatchNames
{
    public const string Dispatchable = "Sab39.Core.TypedDispatch.IDispatchable`1";
    public const string Dispatcher = "Sab39.Core.TypedDispatch.IDispatcher`2";
    public const string DispatchRegistration = "Sab39.Core.TypedDispatch.DispatchRegistrationAttribute";
    public const string RegisterDispatch = "Sab39.Core.TypedDispatch.RegisterDispatchAttribute";

    /// <summary>
    /// How the dispatcher is spelled in generated source, where nothing can be assumed to be in
    /// scope.
    /// </summary>
    public const string QualifiedDispatcher = "global::Sab39.Core.TypedDispatch.IDispatcher";
}
