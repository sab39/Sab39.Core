using System;

namespace Sab39.Core.TypedDispatch;

/// <summary>
/// Marks the method that registers one subject/handler pairing, which the generator calls once per
/// pairing it finds.
/// </summary>
/// <remarks>
/// It takes no arguments because everything the generator needs is already in the signature, which
/// must have two type parameters, <c>&lt;TSubject, THandler&gt;</c> in that order, each carrying a
/// constraint: the subject's names the dispatch root, and the handler's names the generic type a
/// handler closes over its subject.
///
/// This is the library's half of the pairing knowledge. The partial method that drives the sweep is
/// the host's - see <see cref="RegisterDispatchAttribute"/> - because the two are necessarily in
/// different assemblies.
/// </remarks>
[AttributeUsage(AttributeTargets.Method)]
public sealed class DispatchRegistrationAttribute : Attribute;
