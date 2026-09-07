namespace Sab39.Core.CodeGen.Sync;

/// <summary>
/// One property mirrored against one member of a receiver, with the conversions each direction
/// needs - null where the two types already agree.
/// </summary>
/// <param name="ImplementProperty">
/// Whether the property was declared partial, and so is this generator's to write. A property that
/// implements itself still takes part in the sync; only the accessors are left alone.
/// </param>
internal sealed record SyncEntry(
    string PropertyName,
    string PropertyType,
    string PropertyAccessibility,
    string TargetMember,
    string TargetType,
    ConversionCall? ToTarget,
    ConversionCall? FromTarget,
    bool ImplementProperty);
