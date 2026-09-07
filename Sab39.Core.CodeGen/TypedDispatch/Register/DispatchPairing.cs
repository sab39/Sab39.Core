namespace Sab39.Core.CodeGen.TypedDispatch.Register;

/// <summary>
/// One subject and the handler that won it, both already closed and spelled as the registration
/// site will name them.
/// </summary>
internal sealed record DispatchPairing(string Subject, string Handler);
