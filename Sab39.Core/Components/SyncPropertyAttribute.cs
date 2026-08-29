using System;

namespace Sab39.Core.Components;

/// <summary>
/// The same declaration as <see cref="SyncWithAttribute"/>, made from the type rather than from the
/// property - which is what a property declared by a base class that has no business knowing the
/// receiver exists requires.
/// </summary>
/// <param name="targetMember">Defaults to <paramref name="propertyName"/>.</param>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
public sealed class SyncPropertyAttribute(string propertyName, string receiver, string? targetMember = null) : Attribute
{
    public string PropertyName { get; } = propertyName;

    public string Receiver { get; } = receiver;

    public string? TargetMember { get; } = targetMember;
}
