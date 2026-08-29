using System;

namespace Sab39.Core.Components;

/// <summary>
/// Marks a method as a conversion <see cref="SyncWithAttribute"/> may use to bridge two types that
/// mirror each other but aren't related, and marks the type holding such methods so they can be
/// found without walking everything.
/// </summary>
/// <remarks>
/// Both are needed: the type-level mark says where to look, the method-level mark says which
/// members are conversions rather than ordinary helpers that happen to live alongside them.
///
/// A conversion takes one value and returns the converted one. Its source is the extension receiver
/// where it's an extension member, and its only parameter otherwise.
/// </remarks>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class SyncConversionAttribute : Attribute;
