namespace Sab39.Core.Entities;

/// <summary>
/// Opts a class in to being one of its family's types of entity. Each family derives its own two from this.
/// </summary>
/// <remarks>
/// A class without one isn't registered by <see cref="ServiceCollectionExtensions.AddEntityTypes"/>, and unless it has some
/// way of its own to say what its type is, asking for that is an error.
///
/// A family's plain attribute derives from this and needs nothing in it. Its generic one derives from the plain one, so that
/// looking for that finds both, and overrides <see cref="CreateCustomType"/>.
/// </remarks>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public abstract class EntityAttribute<TEntityInterface, TTypeInterface> : Attribute
    where TEntityInterface : IEntity<TEntityInterface, TTypeInterface>
    where TTypeInterface : IEntityType<TEntityInterface, TTypeInterface>
{
    /// <summary>
    /// Makes the type that this asks for, or null if it doesn't ask for one, to use the family's usual one.
    /// </summary>
    protected internal virtual TTypeInterface? CreateCustomType() => default;
}
