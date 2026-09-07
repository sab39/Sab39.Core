namespace Sab39.Core.TypedDispatch;

/// <summary>
/// Receives a subject under its own concrete type, having been handed it by
/// <see cref="IDispatchable{TRoot}.Accept"/>.
/// </summary>
/// <remarks>
/// <c>where T : TRoot</c> is a naked type-parameter constraint, and it is the whole mechanism: it is
/// what lands <c>Dispatch</c> on the concrete type rather than on the root, so an implementation can
/// name a handler closed over that type without any of it being known at the call site.
///
/// What an implementation then does with <typeparamref name="T"/> is where the abstraction stops.
/// Naming <c>IHandler&lt;T&gt;</c> applies a type constructor to a type parameter, which C# has no
/// way to abstract over, so the few lines that do it are written per handler interface rather than
/// generated. See <c>Docs/architecture.md</c>.
/// </remarks>
public interface IDispatcher<TRoot, out TResult>
    where TRoot : class, IDispatchable<TRoot>
{
    TResult Dispatch<T>(T subject) where T : TRoot;
}
