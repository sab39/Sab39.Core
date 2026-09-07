using System.Collections.Immutable;

namespace Sab39.Core.CodeGen.Sync;

/// <summary>
/// Everything one type mirrors against one receiver: the pair of sync methods to write, and the
/// entries they carry.
/// </summary>
/// <param name="Overrides">
/// Whether a base type already declares this receiver's sync methods, which decides between
/// <c>virtual</c> and <c>override</c> and whether the generated bodies chain to <c>base</c>.
/// </param>
internal sealed record SyncTarget(
    string Receiver,
    bool Overrides,
    ImmutableArray<SyncEntry> Entries);
