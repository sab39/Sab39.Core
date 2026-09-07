using System.Collections.Immutable;

using Microsoft.CodeAnalysis;

namespace Sab39.Core.CodeGen.TypedDispatch.Register;

/// <summary>
/// What one <c>[RegisterDispatch]</c> partial method produced.
/// </summary>
internal sealed record DispatchSite(string HintName, string? Source, ImmutableArray<Diagnostic> Diagnostics);

/// <summary>
/// The marked partial method and the attribute that marked it, carried together because the handler
/// type is only in the attribute and everything else is only in the method.
/// </summary>
internal sealed record DispatchSiteInput(IMethodSymbol Method, AttributeData Attribute);
