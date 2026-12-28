using System.Reflection;

namespace Sab39.Core.Entities;

/// <summary>
/// The type of entity that <typeparamref name="TEntity"/> is, which goes by its static members.
/// </summary>
/// <remarks>
/// Each family derives its own from this, which has to implement <typeparamref name="TTypeInterface"/>. A type of entity can
/// derive its own from that in turn and override whatever it needs to.
/// </remarks>
public abstract class EntityTypeBase<TEntity, TEntityInterface, TTypeInterface> : IEntityType<TEntityInterface, TTypeInterface>
    where TEntity : class, IEntity<TEntity, TEntityInterface, TTypeInterface>, TEntityInterface
    where TEntityInterface : IEntity<TEntityInterface, TTypeInterface>
    where TTypeInterface : IEntityType<TEntityInterface, TTypeInterface>
{
    /// <summary>
    /// The only one there is, which is of whichever class the attribute on <typeparamref name="TEntity"/> asks for, or the
    /// family's usual one if it doesn't ask.
    /// </summary>
    public static TTypeInterface Instance => instance.Value;

    // Lazy so that there's only ever one, whichever threads ask, and so that failing to make it doesn't break the whole class.
    private static readonly Lazy<TTypeInterface> instance = new(() =>
    {
        var attribute = typeof(TEntity).GetCustomAttribute<EntityAttribute<TEntityInterface, TTypeInterface>>(inherit: false)
            ?? throw new InvalidOperationException($"{typeof(TEntity)} has no attribute marking it as an {typeof(TEntityInterface)}.");

        return attribute.CreateCustomType() ?? TEntity.CreateDefaultType();
    });

    public virtual string Identifier => typeof(TEntity).FullName!;

    public virtual string Name => TEntity.Name;

    public override string ToString() => Name;
}
