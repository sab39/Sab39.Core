using System.Reflection;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Sab39.Core.Entities;

public static class ServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Registers every type of entity in a family that's marked with one of the family's attributes, each as a
        /// <typeparamref name="TTypeInterface"/>.
        /// </summary>
        /// <remarks>
        /// Asking for every <typeparamref name="TTypeInterface"/> gives them in order of identifier within each call to this.
        /// Registering the same one again does nothing.
        ///
        /// A class that implements <typeparamref name="TEntityInterface"/> by hand, without the static members, can be registered
        /// this way too, as long as its attribute asks for a type.
        /// </remarks>
        /// <param name="assemblies">Where to look, or nothing for only the assembly the family itself is in.</param>
        public IServiceCollection AddEntityTypes<TEntityInterface, TTypeInterface>(params IReadOnlyList<Assembly> assemblies)
            where TEntityInterface : IEntity<TEntityInterface, TTypeInterface>
            where TTypeInterface : class, IEntityType<TEntityInterface, TTypeInterface>
        {
            if (assemblies.Count == 0) assemblies = [typeof(TEntityInterface).Assembly];

            var types = from assembly in assemblies
                        from type in assembly.GetTypes()
                        where type.IsDefined(typeof(EntityAttribute<TEntityInterface, TTypeInterface>), inherit: false)
                        select GetEntityType<TEntityInterface, TTypeInterface>(type);

            services.TryAddEnumerable(types.OrderBy(type => type.Identifier, StringComparer.Ordinal).Select(ServiceDescriptor.Singleton));
            return services;
        }
    }

    private static TTypeInterface GetEntityType<TEntityInterface, TTypeInterface>(Type entity)
        where TEntityInterface : IEntity<TEntityInterface, TTypeInterface>
        where TTypeInterface : IEntityType<TEntityInterface, TTypeInterface>
    {
        var hasStaticMembers = entity.GetInterfaces().Any(type => type.IsGenericType
            && type.GetGenericTypeDefinition() == typeof(IEntity<,,>)
            && type.GenericTypeArguments[0] == entity);

        if (!hasStaticMembers)
        {
            return entity.GetCustomAttribute<EntityAttribute<TEntityInterface, TTypeInterface>>(inherit: false)!.CreateCustomType()
                ?? throw new InvalidOperationException($"{entity} has an attribute that doesn't ask for a type, and no static members to make one from.");
        }

        var type =typeof(EntityTypeBase<,,>).MakeGenericType(entity, typeof(TEntityInterface), typeof(TTypeInterface));
        return (TTypeInterface)type.GetProperty(nameof(EntityTypeBase<,,>.Instance))!.GetValue(null, BindingFlags.DoNotWrapExceptions, null, null, null)!;
    }
}
