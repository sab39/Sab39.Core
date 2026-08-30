namespace Sab39.Core.Components;

/// <summary>
/// A read-only list that says when its contents have changed.
/// </summary>
/// <remarks>
/// Covariant, which costs nothing because <see cref="IChangeNotifier"/> says nothing about
/// <typeparamref name="T"/> - so a list of a derived type is usable wherever a list of the base is
/// wanted, which is what lets a caller hand a game's own object list to something typed on the
/// base.
/// </remarks>
public interface IReadOnlyNotifyingList<out T> : IReadOnlyList<T>, IChangeNotifier;
