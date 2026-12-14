using System.Data.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;

namespace DannyGoodacre.Cqrs.EntityFrameworkCore.Tests;

public sealed class NoSavepointTransactionFactory(ISqlGenerationHelper sqlGenerationHelper) : IRelationalTransactionFactory
{
    public RelationalTransaction Create(
        IRelationalConnection connection,
        DbTransaction transaction,
        Guid transactionId,
        IDiagnosticsLogger<DbLoggerCategory.Database.Transaction> logger,
        bool transactionOwned)
        => new NoSavepointTransaction(connection, transaction, transactionId, logger, transactionOwned, sqlGenerationHelper);

    private sealed class NoSavepointTransaction(
        IRelationalConnection connection,
        DbTransaction transaction,
        Guid transactionId,
        IDiagnosticsLogger<DbLoggerCategory.Database.Transaction> logger,
        bool transactionOwned,
        ISqlGenerationHelper sqlGenerationHelper)
        : RelationalTransaction(connection, transaction, transactionId, logger, transactionOwned, sqlGenerationHelper)
    {
        public override bool SupportsSavepoints => false;
    }
}

public sealed class RetryOnTimeoutExecutionStrategy(ExecutionStrategyDependencies dependencies)
    : ExecutionStrategy(dependencies, maxRetryCount: 1, maxRetryDelay: TimeSpan.Zero)
{
    protected override bool ShouldRetryOn(Exception exception) => exception is TimeoutException;
}

public sealed class DbContextUnitWithoutSavepointsTests : IAsyncLifetime
{
    private static readonly string[] SeededNames = ["Test Entity 1", "Test Entity 2"];

    private SqliteConnection _connection = null!;

    private UnitTestDbContext CreateDbContext() => new(new DbContextOptionsBuilder<UnitTestDbContext>()
        .UseSqlite(_connection, sqlite => sqlite.ExecutionStrategy(d => new RetryOnTimeoutExecutionStrategy(d)))
        .ReplaceService<IRelationalTransactionFactory, NoSavepointTransactionFactory>()
        .Options);

    public async ValueTask InitializeAsync()
    {
        _connection = new SqliteConnection("DataSource=:memory:");

        await _connection.OpenAsync();

        await using UnitTestDbContext context = CreateDbContext();

        await context.Database.EnsureCreatedAsync();

        context.TestEntities.AddRange(SeededNames.Select(name => new TestEntity { Name = name }));

        await context.SaveChangesAsync();
    }

    public async ValueTask DisposeAsync() => await _connection.DisposeAsync();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExecuteInTransactionAsync_WhenNestedCallFailsAndParentCarriesOn_RollsBackEverythingAndThrows(bool nestedThrows)
    {
        // Arrange
        await using UnitTestDbContext unitTestContext = CreateDbContext();

        var transactionUnit = new DbContextUnit<UnitTestDbContext>(unitTestContext);

        // Act
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            transactionUnit.ExecuteInTransactionAsync<IResult>(async cancellationToken =>
            {
                unitTestContext.TestEntities.Add(new TestEntity { Name = "Parent" });

                try
                {
                    await transactionUnit.ExecuteInTransactionAsync<IResult>(async innerCancellationToken =>
                    {
                        unitTestContext.TestEntities.Add(new TestEntity { Name = "Child" });

                        await transactionUnit.SaveChangesAsync(innerCancellationToken);

                        return nestedThrows ? throw new TimeoutException() : new DomainError("Child failed");
                    }, cancellationToken);
                }
                catch (TimeoutException)
                {
                }

                await transactionUnit.SaveChangesAsync(cancellationToken);

                return new Success();
            }, TestContext.Current.CancellationToken));

        // Assert
        Assert.Contains("savepoints", exception.Message);

        Assert.Empty(unitTestContext.ChangeTracker.Entries());

        await AssertPersistedNamesAsync(SeededNames);
    }

    [Fact]
    public async Task ExecuteInTransactionAsync_WhenNestedCallSucceeds_CommitsAllChanges()
    {
        // Arrange
        await using UnitTestDbContext unitTestContext = CreateDbContext();

        var transactionUnit = new DbContextUnit<UnitTestDbContext>(unitTestContext);

        // Act
        IResult result = await transactionUnit.ExecuteInTransactionAsync<IResult>(async cancellationToken =>
        {
            unitTestContext.TestEntities.Add(new TestEntity { Name = "Parent" });

            IResult nestedResult = await transactionUnit.ExecuteInTransactionAsync<IResult>(async innerCancellationToken =>
            {
                unitTestContext.TestEntities.Add(new TestEntity { Name = "Child" });

                await transactionUnit.SaveChangesAsync(innerCancellationToken);

                return new Success();
            }, cancellationToken);

            await transactionUnit.SaveChangesAsync(cancellationToken);

            return nestedResult;
        }, TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBeSuccess();

        await AssertPersistedNamesAsync([..SeededNames, "Child", "Parent"]);
    }

    [Fact]
    public async Task ExecuteInTransactionAsync_WhenParentReturnsNestedFailure_RollsBackAndReturnsTheFailure()
    {
        // Arrange
        const string testErrorMessage = "Child failed";

        await using UnitTestDbContext unitTestContext = CreateDbContext();

        var transactionUnit = new DbContextUnit<UnitTestDbContext>(unitTestContext);

        // Act
        IResult result = await transactionUnit.ExecuteInTransactionAsync<IResult>(async cancellationToken =>
        {
            unitTestContext.TestEntities.Add(new TestEntity { Name = "Parent" });

            return await transactionUnit.ExecuteInTransactionAsync<IResult>(async innerCancellationToken =>
            {
                unitTestContext.TestEntities.Add(new TestEntity { Name = "Child" });

                await transactionUnit.SaveChangesAsync(innerCancellationToken);

                return new DomainError(testErrorMessage);
            }, cancellationToken);
        }, TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBeDomainError(testErrorMessage);

        Assert.Empty(unitTestContext.ChangeTracker.Entries());

        await AssertPersistedNamesAsync(SeededNames);
    }

    [Fact]
    public async Task ExecuteInTransactionAsync_WhenRetriedAfterNestedFailure_StartsTheRetryUndoomedAndCommits()
    {
        // Arrange
        int attempts = 0;

        await using UnitTestDbContext unitTestContext = CreateDbContext();

        var transactionUnit = new DbContextUnit<UnitTestDbContext>(unitTestContext);

        // Act
        IResult result = await transactionUnit.ExecuteInTransactionAsync<IResult>(async cancellationToken =>
        {
            bool firstAttempt = ++attempts == 1;

            await transactionUnit.ExecuteInTransactionAsync<IResult>(
                _ => Task.FromResult<IResult>(firstAttempt ? new DomainError("Child failed") : new Success()),
                cancellationToken);

            if (firstAttempt)
            {
                throw new TimeoutException();
            }

            unitTestContext.TestEntities.Add(new TestEntity { Name = "Parent" });

            await transactionUnit.SaveChangesAsync(cancellationToken);

            return new Success();
        }, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(2, attempts);

        result.ShouldBeSuccess();

        await AssertPersistedNamesAsync([..SeededNames, "Parent"]);
    }

    private async Task AssertPersistedNamesAsync(string[] expectedNames)
    {
        await using UnitTestDbContext assertionContext = CreateDbContext();

        Assert.Equal(expectedNames.Order(), assertionContext.TestEntities.Select(e => e.Name).OrderBy(n => n));
    }
}
