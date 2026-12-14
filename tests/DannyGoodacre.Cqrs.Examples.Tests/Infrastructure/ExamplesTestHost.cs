using DannyGoodacre.Cqrs.Examples.Notifications;
using DannyGoodacre.Cqrs.Examples.Persistence;
using DannyGoodacre.Cqrs.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DannyGoodacre.Cqrs.Examples.Tests.Infrastructure;

/// <summary>
/// Builds the example application on a <see cref="CqrsTestHost"/> with a private in-memory SQLite database for one test.
/// </summary>
internal static class ExamplesTestHost
{
    /// <param name="databaseActivity">Records the SQL commands and transactions that the pipeline sends to the database.</param>
    /// <param name="emailSender">
    /// Replaces the stub email sender. When omitted, a strict mock with no setups is used. A hook failure does not
    /// change the command result, so a test that expects no email must verify it with <c>Times.Never</c>.
    /// </param>
    /// <param name="configureServices">Adds or replaces services after the application's registrations.</param>
    public static async Task<CqrsTestHost> CreateAsync(
        DatabaseActivity? databaseActivity = null,
        IEmailSender? emailSender = null,
        Action<IServiceCollection>? configureServices = null)
    {
        CqrsTestHost host = CqrsTestHost.Create(services =>
        {
            // The in-memory database lives as long as its connection, which the host disposes.
            services.AddSingleton(_ =>
            {
                var connection = new SqliteConnection("Data Source=:memory:");
                connection.Open();
                return connection;
            });

            services.AddCustomerOnboarding((provider, options) =>
            {
                options.UseSqlite(provider.GetRequiredService<SqliteConnection>());

                if (databaseActivity is not null)
                {
                    options.AddInterceptors(databaseActivity);
                }
            });

            // The last registration wins, so the mock replaces the stub email sender.
            services.AddSingleton(emailSender ?? new Mock<IEmailSender>(MockBehavior.Strict).Object);

            configureServices?.Invoke(services);
        });

        await using (AsyncServiceScope scope = host.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<ExamplesDbContext>().Database.EnsureCreatedAsync();
        }

        databaseActivity?.Reset();

        return host;
    }
}
