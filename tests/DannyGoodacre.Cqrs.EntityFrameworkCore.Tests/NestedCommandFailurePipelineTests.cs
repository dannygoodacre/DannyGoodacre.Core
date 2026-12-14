using DannyGoodacre.Cqrs.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DannyGoodacre.Cqrs.EntityFrameworkCore.Tests;

public sealed record AddEntityCommand(string Name, bool Fail) : IStateCommand;

public sealed class AddEntityCommandHandler(UnitTestDbContext context) : ICommandHandler<AddEntityCommand>
{
    public Task<IResult> HandleAsync(AddEntityCommand command, CancellationToken cancellationToken = default)
    {
        context.TestEntities.Add(new TestEntity { Name = command.Name });

        return Task.FromResult<IResult>(command.Fail ? new Conflict($"{command.Name} failed") : new Success());
    }
}

public sealed record CarryOnAfterFailureCommand : ITransactedStateCommand;

public sealed class CarryOnAfterFailureCommandHandler(
    UnitTestDbContext context,
    ICommandHandler<AddEntityCommand> addEntityHandler)
    : ICommandHandler<CarryOnAfterFailureCommand>
{
    public async Task<IResult> HandleAsync(CarryOnAfterFailureCommand command, CancellationToken cancellationToken = default)
    {
        await addEntityHandler.HandleAsync(new AddEntityCommand("Saved", Fail: false), cancellationToken);
        await addEntityHandler.HandleAsync(new AddEntityCommand("Failed", Fail: true), cancellationToken);

        context.TestEntities.Add(new TestEntity { Name = "Parent" });

        return new Success();
    }
}

public sealed class NestedCommandFailurePipelineTests
{
    [Fact]
    public async Task SendAsync_WhenParentCarriesOnAfterChildFailure_CommitsNothingAndReturnsInternalError()
    {
        // Arrange
        await using var connection = new SqliteConnection("DataSource=:memory:");

        await connection.OpenAsync(TestContext.Current.CancellationToken);

        await using CqrsTestHost host = CqrsTestHost.Create(services => services
            .AddDbContext<UnitTestDbContext>(options => options.UseSqlite(connection))
            .AddEntityFrameworkUnits<UnitTestDbContext>()
            .AddCqrsHandlers(typeof(CarryOnAfterFailureCommand).Assembly));

        await using (AsyncServiceScope scope = host.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<UnitTestDbContext>().Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
        }

        // Act
        IResult result = await host.SendAsync(new CarryOnAfterFailureCommand(), TestContext.Current.CancellationToken);

        // Assert
        Assert.StartsWith("A nested command failed", result.ShouldBeInternalError().Message);

        host.LogCollector.ShouldHaveLogged(CqrsLogEvent.RequestFailed, LogLevel.Warning);

        await using AsyncServiceScope assertionScope = host.CreateScope();

        Assert.Empty(assertionScope.ServiceProvider.GetRequiredService<UnitTestDbContext>().TestEntities);
    }
}
