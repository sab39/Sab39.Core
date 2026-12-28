namespace Sab39.Core.Entities;

/// <summary>
/// One particular entity, of any type in its family.
/// </summary>
/// <remarks>
/// An entity is anything whose type is worth having as an object. Entities come in families that each derive from
/// everything here: an <c>IFoo</c>, <c>IFoo&lt;TSelf&gt;</c>, <c>IFooType</c>, <c>FooType&lt;TFoo&gt;</c>,
/// <c>[Foo]</c> and <c>[Foo&lt;TFooType&gt;]</c>. An entity implements its family's <c>IFoo&lt;TSelf&gt;</c>, and gets the rest from that.
/// </remarks>
/// <typeparam name="TEntityInterface">The family's <c>IFoo</c>.</typeparam>
/// <typeparam name="TTypeInterface">The family's <c>IFooType</c>.</typeparam>
public interface IEntity<TEntityInterface, TTypeInterface>
    where TEntityInterface : IEntity<TEntityInterface, TTypeInterface>
    where TTypeInterface : IEntityType<TEntityInterface, TTypeInterface>
{
    /// <summary>
    /// What's true of every entity of the same type as this one.
    /// </summary>
    TTypeInterface Type { get; }
}

/// <summary>
/// One particular entity, and in its static members, what's true of every entity of its type.
/// </summary>
/// <remarks>
/// The static members are how an entity describes its type, and <typeparamref name="TTypeInterface"/> is how everything
/// else reads that.
/// </remarks>
public interface IEntity<TSelf, TEntityInterface, TTypeInterface> : IEntity<TEntityInterface, TTypeInterface>
    where TSelf : class, IEntity<TSelf, TEntityInterface, TTypeInterface>, TEntityInterface
    where TEntityInterface : IEntity<TEntityInterface, TTypeInterface>
    where TTypeInterface : IEntityType<TEntityInterface, TTypeInterface>
{
    /// <inheritdoc cref="IEntityType{TEntityInterface, TTypeInterface}.Name"/>
    static abstract string Name { get; }

    /// <summary>
    /// Makes the type for an entity whose attribute doesn't ask for one of its own.
    /// </summary>
    /// <remarks>
    /// For a family to implement, rather than each entity, since only the family knows which class it should be.
    /// </remarks>
    static abstract TTypeInterface CreateDefaultType();

    TTypeInterface IEntity<TEntityInterface, TTypeInterface>.Type => EntityTypeBase<TSelf, TEntityInterface, TTypeInterface>.Instance;
}
