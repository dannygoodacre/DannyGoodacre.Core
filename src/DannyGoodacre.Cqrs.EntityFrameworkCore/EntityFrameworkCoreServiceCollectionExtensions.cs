using DannyGoodacre.Cqrs.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DannyGoodacre.Cqrs;

/// <summary>
/// Provides <see cref="IServiceCollection"/> extension methods for registering the Entity Framework Core persistence units.
/// </summary>
public static class EntityFrameworkCoreServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Registers <see cref="DbContextUnit{TDbContext}"/> and forwards its
        /// <see cref="IStateUnit"/> and <see cref="ITransactionUnit"/> service resolution
        /// to the same scoped instance.
        /// </summary>
        /// <remarks>
        /// The pipeline saves one <see cref="DbContext"/> per scope, so the units can be registered for only one type.
        /// Calling this again with the same type does nothing.
        /// </remarks>
        /// <typeparam name="TDbContext">
        /// The type of <see cref="DbContext"/> managed by the transaction unit.
        /// </typeparam>
        /// <returns>
        /// The updated <see cref="IServiceCollection"/> instance for method chaining.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// The units are already registered for a different <see cref="DbContext"/> type. The service collection is not
        /// changed.
        /// </exception>
        public IServiceCollection AddEntityFrameworkUnits<TDbContext>()
            where TDbContext : DbContext
        {
            Type[] registeredContexts =
            [
                .. services
                    .Where(d => !d.IsKeyedService
                        && d.ServiceType.IsConstructedGenericType
                        && d.ServiceType.GetGenericTypeDefinition() == typeof(DbContextUnit<>))
                    .Select(d => d.ServiceType.GetGenericArguments()[0]),
            ];

            if (registeredContexts.FirstOrDefault(t => t != typeof(TDbContext)) is { } otherContext)
            {
                throw new InvalidOperationException(
                    $"{nameof(AddEntityFrameworkUnits)} cannot register {typeof(TDbContext).Name}, because the units are already registered for {otherContext.Name}. " +
                    "The pipeline saves one DbContext per scope, so changes made through the other would be lost without an error. " +
                    "Register the units for one DbContext, and either move the entities that commands change into it or call SaveChangesAsync on the other yourself.");
            }

            if (registeredContexts.Length > 0)
            {
                return services;
            }

            services.AddScoped<DbContextUnit<TDbContext>>();

            services.AddScoped<IStateUnit>(
                sp => sp.GetRequiredService<DbContextUnit<TDbContext>>());

            services.AddScoped<ITransactionUnit>(
                sp => sp.GetRequiredService<DbContextUnit<TDbContext>>());

            return services;
        }
    }
}
