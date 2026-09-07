namespace Sab39.Core.TypedDispatch;

/// <summary>
/// A subject that can hand its own concrete type to a dispatcher.
/// </summary>
/// <remarks>
/// <typeparamref name="TRoot"/> is not a self type. Every subject under a hierarchy names the same
/// root, and the self-referential constraint is only what ties <c>Accept</c> to the dispatcher for
/// that root. A type may name more than one root, and gets one <c>Accept</c> overload per root.
///
/// The root may be a class or an interface. Nothing requires it to declare <c>Accept</c> abstract:
/// the generated implementations form a <c>virtual</c>/<c>override</c> chain, so a derived type's
/// override wins over an inherited one whether or not anything forced it to be written.
/// </remarks>
public interface IDispatchable<TRoot>
    where TRoot : class, IDispatchable<TRoot>
{
    TResult Accept<TResult>(IDispatcher<TRoot, TResult> dispatcher);
}
