using System;
using System.Collections.Generic;
using System.Text;

namespace Sab39.Core.Entities;

/// <summary>
/// A type of entity, for anything that doesn't know which at compile time. There's only one of these for each type.
/// </summary>
/// <remarks>
/// An interface rather than a base class so that a family can have one of its own, and an
/// <see cref="EntityTypeBase{TEntity, TEntityInterface, TTypeInterface}"/> of its own that implements it.
/// </remarks>
public interface IEntityType<TEntityInterface, TTypeInterface>
    where TEntityInterface : IEntity<TEntityInterface, TTypeInterface>
    where TTypeInterface : IEntityType<TEntityInterface, TTypeInterface>
{
    /// <summary>
    /// The stable, programmatic identifier of this entity type. Defaults to the class name, without its
    /// namespace or any family suffix. It has to be unique in its family, so one of two classes with the same name has to override it.
    /// </summary>
    string Identifier { get; }

    /// <summary>
    /// What to call this type of entity when showing it to someone. It doesn't identify the type.
    /// </summary>
    string Name { get; }
}
