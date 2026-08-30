using System.Collections;

namespace Sab39.Core.Components;

/// <summary>
/// A list that raises <see cref="Changed"/> whenever its contents change.
/// </summary>
/// <remarks>
/// Named so that nobody reads it as <c>ObservableCollection</c>. The notification here is coarse
/// where that one describes every change in detail, and the two would be far too easy to confuse
/// if this were called <c>ObservableList</c>.
///
/// Bulk operations raise once rather than once per element, and an operation that changed nothing
/// raises not at all - a consumer that responds by rebuilding itself does so exactly as often as
/// there was something to rebuild for.
/// </remarks>
public sealed class NotifyingList<T> : IList<T>, IReadOnlyNotifyingList<T>
{
    private readonly List<T> items = [];

    public event EventHandler? Changed;

    private void OnChanged() => Changed?.Invoke(this, EventArgs.Empty);

    public int Count => this.items.Count;
    public bool IsReadOnly => false;

    public T this[int index]
    {
        get => this.items[index];
        set
        {
            if (EqualityComparer<T>.Default.Equals(this.items[index], value)) return;

            this.items[index] = value;
            OnChanged();
        }
    }

    public void Add(T item)
    {
        this.items.Add(item);
        OnChanged();
    }

    public void AddRange(IEnumerable<T> items)
    {
        var before = this.items.Count;
        this.items.AddRange(items);

        if (this.items.Count != before) OnChanged();
    }

    public void Insert(int index, T item)
    {
        this.items.Insert(index, item);
        OnChanged();
    }

    public bool Remove(T item)
    {
        if (!this.items.Remove(item)) return false;

        OnChanged();
        return true;
    }

    public void RemoveAt(int index)
    {
        this.items.RemoveAt(index);
        OnChanged();
    }

    public void Clear()
    {
        if (this.items.Count == 0) return;

        this.items.Clear();
        OnChanged();
    }

    public int IndexOf(T item) => this.items.IndexOf(item);
    public bool Contains(T item) => this.items.Contains(item);
    public void CopyTo(T[] array, int arrayIndex) => this.items.CopyTo(array, arrayIndex);

    // The struct enumerator, so the common foreach allocates nothing; the interface forms are
    // there for anything holding this by one of its interfaces.
    public List<T>.Enumerator GetEnumerator() => this.items.GetEnumerator();
    IEnumerator<T> IEnumerable<T>.GetEnumerator() => this.items.GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => this.items.GetEnumerator();
}
