using System.Collections.Immutable;

using Microsoft.CodeAnalysis;

namespace Sab39.Core.CodeGen.Sync;

/// <summary>
/// Everything one sweep of a compilation produced.
/// </summary>
/// <remarks>
/// The arrays compare by reference rather than by content, so this is a poor cache key. That costs
/// nothing because the sweep hangs off the compilation itself, which changes on every keystroke
/// regardless - conversions can be declared in any referenced assembly, so there is no narrower
/// input to hang it off.
/// </remarks>
internal sealed record SyncOutput(ImmutableArray<GeneratedFile> Files, ImmutableArray<Diagnostic> Diagnostics);
