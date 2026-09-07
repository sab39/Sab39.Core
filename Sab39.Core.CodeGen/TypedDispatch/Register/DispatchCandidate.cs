using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

using Microsoft.CodeAnalysis;

namespace Sab39.Core.CodeGen.TypedDispatch.Register;

/// <summary>
/// One handler that admits one subject, closed over it and ready to be written down.
/// </summary>
/// <param name="Closed">
/// The handler as the registration site names it - the type itself where it is not generic, and
/// closed over the subject where it is.
/// </param>
/// <param name="IsDirect">
/// Whether the handler names its subject outright rather than through a constraint, which is the
/// second ranking key: <c>&lt;Target&gt;</c> beats <c>&lt;T&gt; where T : Target</c>.
/// </param>
internal sealed record DispatchCandidate(INamedTypeSymbol Closed, DescribedType Described, bool IsDirect)
{
    /// <summary>
    /// The candidates nothing else beats. One is the winner; more than one is the ambiguity error.
    /// </summary>
    /// <remarks>
    /// A maximal set rather than a sort, because specificity is a partial order and there may be no
    /// single best even when some candidate beats everything it can be compared with.
    /// </remarks>
    public static ImmutableArray<DispatchCandidate> Maximal(IReadOnlyList<DispatchCandidate> candidates)
        => [.. candidates.Where(candidate
            => !candidates.Any(other => !ReferenceEquals(other, candidate) && Beats(other, candidate)))];

    private static bool Beats(DispatchCandidate left, DispatchCandidate right)
    {
        var leftAtLeast = left.Described.AtLeastAsSpecificAs(right.Described);
        var rightAtLeast = right.Described.AtLeastAsSpecificAs(left.Described);

        if (leftAtLeast && !rightAtLeast) return true;
        if (!leftAtLeast) return false;

        // The same described type on both sides, so the second key decides. It is the first key
        // applied one rung further down: '<T> where T : Target, IFoo' is the constraint form of a
        // '<Target, IFoo>' that C# cannot express, so it beats the next expressible thing below it
        // while '<Target>' still beats its own constraint form.
        return left.IsDirect && !right.IsDirect;
    }
}
