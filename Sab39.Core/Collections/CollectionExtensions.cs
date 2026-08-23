using System.Collections.Concurrent;

namespace Sab39.Core.Collections;

/// <summary>
/// LINQ-spelled methods that bind directly to <c>Count</c>/indexing instead of falling through to
/// <see cref="Enumerable"/>. Not a performance project - the point is being able to write
/// <c>list.Any()</c>, <c>list.First()</c> etc. regardless of what collection type is actually behind
/// an interface, without either paying LINQ's enumeration cost or tripping CA1826/CA1829/CA1860 if
/// that analyzer tier is turned on to <c>warning</c>.
/// </summary>
/// <remarks>
/// <para>
/// Receivers are <see cref="IReadOnlyCollection{T}"/>/<see cref="IReadOnlyList{T}"/> only.
/// <see cref="ICollection{T}"/>/<see cref="IList{T}"/> are deliberately not covered - they're
/// unrelated to their read-only counterparts by conversion, so overloads on both would be ambiguous
/// for any type implementing both (verified: CS0121). Prefer the read-only interfaces in signatures.
/// </para>
/// <para>
/// Not added: predicate-taking overloads (<c>Any(predicate)</c> etc.) - no indexing trick avoids
/// evaluating the predicate per element, so there's nothing to win. Also not added: <c>Contains</c>
/// (LINQ already dispatches to <see cref="ICollection{T}.Contains"/> at runtime),
/// <c>Skip</c>/<c>Take</c>/<c>SkipWhile</c>/<c>TakeWhile</c> (not flagged by anything, and LINQ
/// already fast-paths list-shaped sources for these).
/// </para>
/// </remarks>
public static class CollectionExtensions
{
    /// <summary>Matches <see cref="Enumerable.First{T}(IEnumerable{T})"/>'s message, verified at runtime.</summary>
    private const string NoElements = "Sequence contains no elements";

    /// <summary>Matches <see cref="Enumerable.Single{T}(IEnumerable{T})"/>'s message, verified at runtime.</summary>
    private const string MoreThanOneElement = "Sequence contains more than one element";

    extension<T>(IReadOnlyCollection<T> source)
    {
        public bool Any() => source.Count > 0;

        public int Count() => source.Count;

        public long LongCount() => source.Count;
    }

    extension<T>(IReadOnlyList<T> source)
    {
        public T First() => source.Count > 0
            ? source[0]
            : throw new InvalidOperationException(NoElements);

        public T? FirstOrDefault() => source.Count > 0 ? source[0] : default;

        public T Last() => source.Count > 0
            ? source[source.Count - 1]
            : throw new InvalidOperationException(NoElements);

        public T? LastOrDefault() => source.Count > 0 ? source[source.Count - 1] : default;

        public T ElementAt(int index) => (uint)index < (uint)source.Count
            ? source[index]
            : throw new ArgumentOutOfRangeException(
                nameof(index),
                "Index was out of range. Must be non-negative and less than the size of the collection.");

        public T? ElementAtOrDefault(int index) => (uint)index < (uint)source.Count ? source[index] : default;

        public T Single() => source.Count switch
        {
            0 => throw new InvalidOperationException(NoElements),
            1 => source[0],
            _ => throw new InvalidOperationException(MoreThanOneElement),
        };

        public T? SingleOrDefault() => source.Count switch
        {
            0 => default,
            1 => source[0],
            _ => throw new InvalidOperationException(MoreThanOneElement),
        };
    }

    // Concurrent collections reach IReadOnlyCollection<T> too, but Count locks/snapshots - IsEmpty
    // is the cheap check, and a more specific receiver wins overload resolution.
    extension<T>(ConcurrentBag<T> source)
    {
        public bool Any() => !source.IsEmpty;
    }

    extension<T>(ConcurrentQueue<T> source)
    {
        public bool Any() => !source.IsEmpty;
    }

    extension<T>(ConcurrentStack<T> source)
    {
        public bool Any() => !source.IsEmpty;
    }

    extension<TKey, TValue>(ConcurrentDictionary<TKey, TValue> source)
        where TKey : notnull
    {
        public bool Any() => !source.IsEmpty;
    }
}
