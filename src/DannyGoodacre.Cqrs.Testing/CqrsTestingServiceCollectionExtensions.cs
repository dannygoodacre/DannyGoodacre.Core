using DannyGoodacre.Cqrs.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace DannyGoodacre.Cqrs;

/// <summary>
/// Provides <see cref="IServiceCollection"/> extension methods for registering the test persistence unit.
/// </summary>
public static class CqrsTestingServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Registers <see cref="FakeTransactionUnit"/> and forwards its <see cref="IStateUnit"/> and
        /// <see cref="ITransactionUnit"/> service resolution to the same scoped instance.
        /// </summary>
        /// <returns>The updated <see cref="IServiceCollection"/> instance for method chaining.</returns>
        public IServiceCollection AddFakeTransactionUnit()
        {
            services.AddScoped<FakeTransactionUnit>();

            services.AddScoped<IStateUnit>(sp => sp.GetRequiredService<FakeTransactionUnit>());

            services.AddScoped<ITransactionUnit>(sp => sp.GetRequiredService<FakeTransactionUnit>());

            return services;
        }
    }
}
