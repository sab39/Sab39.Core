namespace Sab39.Core.Components;

/// <summary>
/// Announces that something about this object has changed, without saying what.
/// </summary>
/// <remarks>
/// Coarse deliberately. A consumer's answer to any change is normally the same one - re-read it,
/// re-render it - so arguments describing which change it was would be built and immediately
/// discarded. <see cref="IPropertyChange"/> is the finer-grained neighbour for a type that has
/// something worth saying; a type can raise this off the back of that one.
/// </remarks>
public interface IChangeNotifier
{
    event EventHandler? Changed;
}
