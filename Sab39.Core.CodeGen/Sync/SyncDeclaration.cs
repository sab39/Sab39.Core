using Microsoft.CodeAnalysis;

namespace Sab39.Core.CodeGen.Sync;

/// <summary>
/// One attribute, read into the three names it comes down to, whichever of the two forms wrote it.
/// </summary>
internal sealed record SyncDeclaration(string PropertyName, string Receiver, string TargetMember, Location? Location);
