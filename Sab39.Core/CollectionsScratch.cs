// TEMPORARY - probe surface for finding out exactly which LINQ calls on which static types get
// flagged by the CAxxxx performance analyzers. Gated behind TESTING_COLLECTIONS so it can't
// perturb the TESTING_ANALYZER / TESTING_FORMATTING diagnostic counts.
#pragma warning disable CA1822, IDE0059, CS0219

using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Collections.ObjectModel;

using Sab39.Core.Collections;

namespace Sab39.Core;

#if TESTING_COLLECTIONS
public sealed class CollectionsScratch
{
    // Control: the doc says List<T>.Any() and List<T>.FirstOrDefault() definitely fire. If nothing
    // shows up for these two, the whole CA tier is off and every other result here is meaningless.
    public void ListOfT(List<int> c)
    {
        _ = c.Any();
        _ = c.Any(static x => x > 0);
        _ = c.Count();
        _ = c.Count(static x => x > 0);
        _ = c.LongCount();
        _ = c.First();
        _ = c.FirstOrDefault();
        _ = c.First(static x => x > 0);
        _ = c.FirstOrDefault(static x => x > 0);
        _ = c.Last();
        _ = c.LastOrDefault();
        _ = c.Single();
        _ = c.SingleOrDefault();
        _ = c.ElementAt(0);
        _ = c.ElementAtOrDefault(0);
        _ = c.Count() > 0;
        _ = c.Count() == 0;
        _ = c.Where(static x => x > 0).Any();
        _ = c.Where(static x => x > 0).Count();
        _ = c.Where(static x => x > 0).FirstOrDefault();
    }

    public void ArrayOfT(int[] c)
    {
        _ = c.Any();
        _ = c.Count();
        _ = c.First();
        _ = c.FirstOrDefault();
        _ = c.Last();
        _ = c.LastOrDefault();
        _ = c.ElementAt(0);
        _ = c.ElementAtOrDefault(0);
    }

    public void IListOfT(IList<int> c)
    {
        _ = c.Any();
        _ = c.Count();
        _ = c.First();
        _ = c.FirstOrDefault();
        _ = c.Last();
        _ = c.LastOrDefault();
        _ = c.ElementAt(0);
        _ = c.ElementAtOrDefault(0);
    }

    public void IReadOnlyListOfT(IReadOnlyList<int> c)
    {
        _ = c.Any();
        _ = c.Count();
        _ = c.First();
        _ = c.FirstOrDefault();
        _ = c.Last();
        _ = c.LastOrDefault();
        _ = c.ElementAt(0);
        _ = c.ElementAtOrDefault(0);
    }

    public void ICollectionOfT(ICollection<int> c)
    {
        _ = c.Any();
        _ = c.Count();
        _ = c.First();
        _ = c.FirstOrDefault();
        _ = c.Last();
        _ = c.LastOrDefault();
        _ = c.ElementAt(0);
    }

    public void IReadOnlyCollectionOfT(IReadOnlyCollection<int> c)
    {
        _ = c.Any();
        _ = c.Count();
        _ = c.First();
        _ = c.FirstOrDefault();
        _ = c.Last();
        _ = c.LastOrDefault();
        _ = c.ElementAt(0);
    }

    public void IEnumerableOfT(IEnumerable<int> c)
    {
        _ = c.Any();
        _ = c.Count();
        _ = c.First();
        _ = c.FirstOrDefault();
        _ = c.Last();
        _ = c.LastOrDefault();
        _ = c.ElementAt(0);
    }

    public void HashSetOfT(HashSet<int> c)
    {
        _ = c.Any();
        _ = c.Count();
        _ = c.First();
        _ = c.FirstOrDefault();
        _ = c.Contains(1);
        _ = c.Any(static x => x > 0);
    }

    public void DictionaryOfT(Dictionary<int, int> c)
    {
        _ = c.Any();
        _ = c.Count();
        _ = c.First();
        _ = c.FirstOrDefault();
        _ = c.Keys.Any();
        _ = c.Keys.Count();
        _ = c.Values.Any();
    }

    public void ImmutableArrayOfT(ImmutableArray<int> c)
    {
        _ = c.Any();
        _ = c.Count();
        _ = c.First();
        _ = c.FirstOrDefault();
        _ = c.Last();
        _ = c.ElementAt(0);
    }

    public void ReadOnlyCollectionOfT(ReadOnlyCollection<int> c)
    {
        _ = c.Any();
        _ = c.Count();
        _ = c.First();
        _ = c.FirstOrDefault();
        _ = c.Last();
        _ = c.ElementAt(0);
    }

    public void StringAndChars(string c)
    {
        _ = c.Any();
        _ = c.Count();
        _ = c.First();
        _ = c.FirstOrDefault();
        _ = c.Last();
        _ = c.ElementAt(0);
    }

    public void ConcurrentAndSpecial(System.Collections.Concurrent.ConcurrentBag<int> c)
    {
        _ = c.Any();
        _ = c.Count();
        _ = c.IsEmpty;
    }

    // ---- index searches and the Skip/Take family ----

    public void ListSearchAndSlicing(List<int> c)
    {
        _ = c.IndexOf(1);
        _ = c.LastIndexOf(1);
        _ = c.Skip(1);
        _ = c.SkipWhile(static x => x > 0);
        _ = c.Take(1);
        _ = c.Take(1..2);
        _ = c.TakeWhile(static x => x > 0);
        _ = c.Skip(1).First();
        _ = c.Skip(1).Any();
        _ = c.Skip(1).FirstOrDefault();
        _ = c.Take(1).Last();
        _ = c.Skip(1).Take(2).ToList();
    }

    public void ArraySearchAndSlicing(int[] c)
    {
        _ = Array.IndexOf(c, 1);
        _ = Array.LastIndexOf(c, 1);
        _ = c.Skip(1);
        _ = c.SkipWhile(static x => x > 0);
        _ = c.Take(1);
        _ = c.TakeWhile(static x => x > 0);
        _ = c.Skip(1).First();
        _ = c[1..];
        _ = c.AsSpan().IndexOf(1);
        _ = c.AsSpan().IndexOfAny(1, 2);
        _ = c.AsSpan().LastIndexOf(1);
        _ = c.AsSpan().LastIndexOfAny(1, 2);
    }

    public void IListSearchAndSlicing(IList<int> c)
    {
        _ = c.IndexOf(1);
        _ = c.Skip(1);
        _ = c.SkipWhile(static x => x > 0);
        _ = c.Take(1);
        _ = c.TakeWhile(static x => x > 0);
        _ = c.Skip(1).First();
    }

    public void IReadOnlyListSearchAndSlicing(IReadOnlyList<int> c)
    {
        _ = c.Skip(1);
        _ = c.SkipWhile(static x => x > 0);
        _ = c.Take(1);
        _ = c.TakeWhile(static x => x > 0);
        _ = c.Skip(1).First();
        _ = c.Skip(1).Any();
        _ = c.Take(1).Last();
    }

    public void ICollectionSearchAndSlicing(ICollection<int> c)
    {
        _ = c.Contains(1);
        _ = c.Skip(1);
        _ = c.Take(1);
        _ = c.Skip(1).First();
    }

    public void IReadOnlyCollectionSearchAndSlicing(IReadOnlyCollection<int> c)
    {
        _ = c.Contains(1);
        _ = c.Skip(1);
        _ = c.Take(1);
        _ = c.Skip(1).First();
    }

    public void IEnumerableSearchAndSlicing(IEnumerable<int> c)
    {
        _ = c.Contains(1);
        _ = c.Skip(1);
        _ = c.SkipWhile(static x => x > 0);
        _ = c.Take(1);
        _ = c.TakeWhile(static x => x > 0);
        _ = c.Skip(1).First();
    }

    public void ImmutableArraySearchAndSlicing(ImmutableArray<int> c)
    {
        _ = c.IndexOf(1);
        _ = c.LastIndexOf(1);
        _ = c.Skip(1);
        _ = c.Take(1);
        _ = c.Skip(1).First();
    }

    public void StringSearchAndSlicing(string c)
    {
        _ = c.IndexOf('a');
        _ = c.IndexOf("a");
        _ = c.IndexOf("a", StringComparison.Ordinal);
        _ = c.IndexOfAny(['a', 'b']);
        _ = c.LastIndexOf('a');
        _ = c.LastIndexOf("a");
        _ = c.LastIndexOfAny(['a', 'b']);
        _ = c.Contains('a');
        _ = c.Contains("a");
        _ = c.StartsWith("a");
        _ = c.Skip(1);
        _ = c.Take(1);
        _ = c.Substring(1);
        _ = c[1..];
    }
}

/// <summary>
/// The other half of the probe: every receiver above, called through CollectionExtensions instead.
/// A clean line here means the call bound to the extension rather than to Enumerable - if it had
/// fallen through, CA1860/CA1826 would say so, since this builds with the whole CA tier raised.
/// Compiling at all is the other half of the point: no CS0121 means no ambiguous receiver.
/// </summary>
public sealed class CollectionExtensionsUsage
{
    public void Shadowed(
        List<int> list,
        int[] array,
        IList<int> ilist,
        IReadOnlyList<int> readOnlyList,
        ICollection<int> collection,
        IReadOnlyCollection<int> readOnlyCollection,
        HashSet<int> set,
        Dictionary<int, int> dictionary,
        ReadOnlyCollection<int> readOnlyCollectionClass,
        ImmutableArray<int> immutableArray,
        ConcurrentBag<int> bag,
        ConcurrentDictionary<int, int> concurrentDictionary,
        IEnumerable<int> enumerable)
    {
        _ = list.Any();
        _ = list.First();
        _ = list.FirstOrDefault();
        _ = list.Last();
        _ = list.LastOrDefault();
        _ = array.Any();
        _ = array.First();
        _ = array.LastOrDefault();
        _ = readOnlyList.Any();
        _ = readOnlyList.First();
        _ = readOnlyList.FirstOrDefault();
        _ = readOnlyList.Last();
        _ = readOnlyList.LastOrDefault();
        _ = readOnlyCollection.Any();
        _ = set.Any();
        _ = dictionary.Any();
        _ = dictionary.Keys.Any();
        _ = dictionary.Values.Any();
        _ = readOnlyCollectionClass.Any();
        _ = readOnlyCollectionClass.First();
        _ = immutableArray.Any();
        _ = immutableArray.First();
        _ = bag.Any();
        _ = concurrentDictionary.Any();

        // Still LINQ, still flagged (or not) exactly as before - the extensions don't reach these.
        _ = ilist.Any();
        _ = collection.Any();
        _ = enumerable.Any();

        // Predicate overloads are untouched and still resolve to Enumerable.
        _ = list.Any(static x => x > 0);
        _ = readOnlyList.First(static x => x > 0);

        _ = list.Count();
        _ = list.LongCount();
        _ = list.ElementAt(0);
        _ = list.ElementAtOrDefault(0);
        _ = list.Single();
        _ = list.SingleOrDefault();
        _ = readOnlyList.Count();
        _ = readOnlyList.ElementAt(0);
    }
}
#endif
