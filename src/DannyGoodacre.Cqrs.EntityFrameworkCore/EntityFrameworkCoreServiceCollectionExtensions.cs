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
        /// <typeparam name="TDbContext">
        /// The type of <see cref="DbContext"/> managed by the transaction unit.
        /// </typeparam>
        /// <returns>
        /// The updated <see cref="IServiceCollection"/> instance for method chaining.
        /// </returns>
        public IServiceCollection AddEntityFrameworkUnits<TDbContext>()
            where TDbContext : DbContext
        {
            services.AddScoped<DbContextUnit<TDbContext>>();

            services.AddScoped<IStateUnit>(
                sp => sp.GetRequiredService<DbContextUnit<TDbContext>>());

            services.AddScoped<ITransactionUnit>(
                sp => sp.GetRequiredService<DbContextUnit<TDbContext>>());

            return services;
        }
    }
}
