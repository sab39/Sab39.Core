using System.Collections.Immutable;

using Microsoft.CodeAnalysis;

namespace Sab39.Core.CodeGen.TypedDispatch.Accept;

/// <summary>
/// What one subject declaration produced: source where there was something to write, and whatever
/// it had to report either way.
/// </summary>
/// <remarks>
/// Both at once, rather than one or the other, because a type naming several roots can perfectly
/// well have one root to report on and another to generate for.
/// </remarks>
internal sealed record AcceptTarget(string HintName, string? Source, ImmutableArray<Diagnostic> Diagnostics);
