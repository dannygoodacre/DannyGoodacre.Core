using DannyGoodacre.Cqrs.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DannyGoodacre.Cqrs.EntityFrameworkCore.Tests;

public sealed record AddEntityCommand(string Name, bool Fail = false) : IStateCommand;

public sealed class AddEntityCommandValidator : IValidator<AddEntityCommand>
{
    public void Validate(AddEntityCommand request, ValidationState validationState)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            validationState.AddError(nameof(request.Name), new ValidationError("Name is required.", "Required"));
        }
    }
}

public sealed class AddEntityCommandHandler(UnitTestDbContext context) : ICommandHandler<AddEntityCommand>
{
    public Task<IResult> HandleAsync(AddEntityCommand command, CancellationToken cancellationToken = default)
    {
        context.TestEntities.Add(new TestEntity { Name = command.Name });

        return Task.FromResult<IResult>(command.Fail ? new Conflict($"{command.Name} failed") : new Success());
    }
}

public sealed record FailingPlainCommand : ICommand;

public sealed class FailingPlainCommandHandler : ICommandHandler<FailingPlainCommand>
{
    public Task<IResult> HandleAsync(FailingPlainCommand command, CancellationToken cancellationToken = default)
        => Task.FromResult<IResult>(new DomainError("Plain command failed"));
}

public sealed record MissingEntityQuery : IQuery<int>;

public sealed class MissingEntityQueryHandler : IQueryHandler<MissingEntityQuery, int>
{
    public Task<IResult<int>> HandleAsync(MissingEntityQuery query, CancellationToken cancellationToken = default)
        => Task.FromResult<IResult<int>>(new NotFound<int>());
}

public enum FailingStep
{
    HandlerFailure,
    ValidationFailure,
    PlainCommandFailure,
    Cancellation,
    QueryFailure,
}

public sealed record CarryOnAfterFailureCommand(FailingStep Step) : ITransactedStateCommand;

public sealed class CarryOnAfterFailureCommandHandler(
    UnitTestDbContext context,
    ICommandHandler<AddEntityCommand> addEntityHandler,
    ICommandHandler<FailingPlainCommand> failingPlainHandler,
    IQueryHandler<MissingEntityQuery, int> missingEntityHandler)
    : ICommandHandler<CarryOnAfterFailureCommand>
{
    public async Task<IResult> HandleAsync(CarryOnAfterFailureCommand command, CancellationToken cancellationToken = default)
    {
        await addEntityHandler.HandleAsync(new AddEntityCommand("Saved"), cancellationToken);

        IResult failure = command.Step switch
        {
            FailingStep.HandlerFailure => await addEntityHandler.HandleAsync(new AddEntityCommand("Failed", Fail: true), cancellationToken),
            FailingStep.ValidationFailure => await addEntityHandler.HandleAsync(new AddEntityCommand(""), cancellationToken),
            FailingStep.PlainCommandFailure => await failingPlainHandler.HandleAsync(new FailingPlainCommand(), cancellationToken),
            FailingStep.Cancellation => await addEntityHandler.HandleAsync(new AddEntityCommand("Canceled"), new CancellationToken(canceled: true)),
            FailingStep.QueryFailure => await missingEntityHandler.HandleAsync(new MissingEntityQuery(), cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(command)),
        };

        Assert.True(failure.IsFailure);

        context.TestEntities.Add(new TestEntity { Name = "Parent" });

        return new Success();
    }
}

public sealed class NestedCommandFailurePipelineTests : IAsyncLifetime
{
    private SqliteConnection _connection = null!;

    private CqrsTestHost _host = null!;

    public async ValueTask InitializeAsync()
    {
        _connection = new SqliteConnection("DataSource=:memory:");

        await _connection.OpenAsync();

        _host = CqrsTestHost.Create(services => services
            .AddDbContext<UnitTestDbContext>(options => options.UseSqlite(_connection))
            .AddEntityFrameworkUnits<UnitTestDbContext>()
            .AddCqrsHandlers(typeof(CarryOnAfterFailureCommand).Assembly));

        await using AsyncServiceScope scope = _host.CreateScope();

        await scope.ServiceProvider.GetRequiredService<UnitTestDbContext>().Database.EnsureCreatedAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _host.DisposeAsync();
        await _connection.DisposeAsync();
    }

    private async Task<string[]> GetPersistedNamesAsync()
    {
        await using AsyncServiceScope scope = _host.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<UnitTestDbContext>().TestEntities
            .Select(e => e.Name)
            .OrderBy(n => n)
            .ToArrayAsync(TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData(FailingStep.HandlerFailure)]
    [InlineData(FailingStep.ValidationFailure)]
    [InlineData(FailingStep.PlainCommandFailure)]
    [InlineData(FailingStep.Cancellation)]
    public async Task SendAsync_WhenParentCarriesOnAfterChildCommandFails_CommitsNothingAndReturnsInternalError(FailingStep step)
    {
        // Act
        IResult result = await _host.SendAsync(new CarryOnAfterFailureCommand(step), TestContext.Current.CancellationToken);

        // Assert
        Assert.StartsWith("A nested command failed", result.ShouldBeInternalError().Message);

        _host.LogCollector.ShouldHaveLogged(CqrsLogEvent.RequestFailed, LogLevel.Warning);

        Assert.Empty(await GetPersistedNamesAsync());
    }

    [Fact]
    public async Task SendAsync_WhenParentCarriesOnAfterChildQueryFails_Commits()
    {
        // Act
        IResult result = await _host.SendAsync(new CarryOnAfterFailureCommand(FailingStep.QueryFailure), TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBeSuccess();

        Assert.Equal(["Parent", "Saved"], await GetPersistedNamesAsync());
    }
}
