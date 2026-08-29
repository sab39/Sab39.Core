using System;

namespace Sab39.Core.Components;

/// <summary>
/// Declares that the property this sits on mirrors a member of another object, and is to be pushed
/// to it and pulled back from it around whatever barrier sits between them.
/// </summary>
/// <remarks>
/// The generator writes a <c>SyncTo{Receiver}</c> / <c>SyncFrom{Receiver}</c> pair carrying every
/// property declared against that receiver, so the two directions cannot disagree about the list.
/// The push side is guarded by an equality check, because writing back into the mirrored object is
/// usually the expensive direction and pushing a value it already holds is pure cost.
///
/// Use <see cref="SyncPropertyAttribute"/> instead for a property declared by a base class that has
/// no business knowing the receiver exists.
///
/// Types the two sides don't share are bridged by conversions marked with
/// <see cref="SyncConversionAttribute"/>.
/// </remarks>
/// <param name="targetMember">
/// Defaults to the name of the property this sits on, which is the common case.
/// </param>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = true)]
public sealed class SyncWithAttribute(string receiver, string? targetMember = null) : Attribute
{
    public string Receiver { get; } = receiver;

    public string? TargetMember { get; } = targetMember;
}
