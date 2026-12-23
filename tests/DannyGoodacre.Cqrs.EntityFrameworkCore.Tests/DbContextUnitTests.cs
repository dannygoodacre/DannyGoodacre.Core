using System.ComponentModel.DataAnnotations;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;

namespace DannyGoodacre.Cqrs.EntityFrameworkCore.Tests;

public sealed class TestEntity
{
    public int Id { get; init; }

    [MaxLength(10)]
    public string Name { get; init; } = null!;
}

public sealed class UnitTestDbContext(DbContextOptions<UnitTestDbContext> options) : DbContext(options)
{
    public DbSet<TestEntity> TestEntities => Set<TestEntity>();
}

public sealed class TransientTestException : Exception;

public sealed class TransientTestExecutionStrategy(ExecutionStrategyDependencies dependencies)
    : ExecutionStrategy(dependencies, 3, TimeSpan.Zero)
{
    protected override bool ShouldRetryOn(Exception exception) => exception is TransientTestException;
}

public sealed class FailFirstCommitInterceptor : DbTransactionInterceptor
{
    private int _failures;

    public override Task TransactionCommittedAsync(
        DbTransaction transaction,
        TransactionEndEventData eventData,
        CancellationToken cancellationToken = default)
        => Interlocked.Increment(ref _failures) == 1 ? throw new TransientTestException() : Task.CompletedTask;
}

public sealed class DbContextUnitTests : IAsyncLifetime
{
    private SqliteConnection _connection = null!;

    private DbContextOptions<UnitTestDbContext> _options = null!;

    private readonly List<TestEntity> _expectedEntities = [];

    private UnitTestDbContext CreateDbContext() => new(_options);

    public async ValueTask InitializeAsync()
    {
        _connection = new SqliteConnection("DataSource=:memory:");

        await _connection.OpenAsync();

        _options = new DbContextOptionsBuilder<UnitTestDbContext>()
            .UseSqlite(_connection)
            .Options;

        await using UnitTestDbContext context = CreateDbContext();

        await context.Database.EnsureCreatedAsync();

        _expectedEntities.Add(context.TestEntities.Add(new TestEntity { Name = "Test Entity 1" }).Entity);
        _expectedEntities.Add(context.TestEntities.Add(new TestEntity { Name = "Test Entity 2" }).Entity);
        _expectedEntities.Add(context.TestEntities.Add(new TestEntity { Name = "Test Entity 3" }).Entity);

        await context.SaveChangesAsync();
    }

    public async ValueTask DisposeAsync()
    {
        _expectedEntities.Clear();

        await _connection.DisposeAsync();
    }

    private UnitTestDbContext CreateRetryingDbContext(params IInterceptor[] interceptors)
        => new(new DbContextOptionsBuilder<UnitTestDbContext>()
            .UseSqlite(_connection, o => o.ExecutionStrategy(d => new TransientTestExecutionStrategy(d)))
            .AddInterceptors(interceptors)
            .Options);

    [Fact]
    public async Task ExecuteInTransactionAsync_WhenTransientFailureBeforeCommit_ReplaysOperationWithClearedChangeTrackerAndCommitsOnce()
    {
        // Arrange
        await using UnitTestDbContext context = CreateRetryingDbContext();

        var transactionUnit = new DbContextUnit<UnitTestDbContext>(context);

        int attempts = 0;
        var trackedEntriesAtStart = new List<int>();

        // Act
        IResult result = await transactionUnit.ExecuteInTransactionAsync(async cancellationToken =>
        {
            attempts++;
            trackedEntriesAtStart.Add(context.ChangeTracker.Entries().Count());

            context.TestEntities.Add(new TestEntity { Name = "Retried" });

            await transactionUnit.SaveChangesAsync(cancellationToken);

            if (attempts == 1)
            {
                throw new TransientTestException();
            }

            return new Success();
        }, TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBeSuccess();

        Assert.Equal(2, attempts);
        Assert.All(trackedEntriesAtStart, count => Assert.Equal(0, count));

        await using UnitTestDbContext assertionContext = CreateDbContext();

        Assert.Equal(1, assertionContext.TestEntities.Count(e => e.Name == "Retried"));
    }

    [Fact]
    public async Task ExecuteInTransactionAsync_WhenTransientFailureAfterCommit_ReplaysOperationThatAlreadyCommitted()
    {
        // Arrange
        await using UnitTestDbContext context = CreateRetryingDbContext(new FailFirstCommitInterceptor());

        var transactionUnit = new DbContextUnit<UnitTestDbContext>(context);

        int attempts = 0;

        // Act
        IResult result = await transactionUnit.ExecuteInTransactionAsync(async cancellationToken =>
        {
            attempts++;

            context.TestEntities.Add(new TestEntity { Name = "Duplicated" });

            await transactionUnit.SaveChangesAsync(cancellationToken);

            return new Success();
        }, TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBeSuccess();

        Assert.Equal(2, attempts);

        await using UnitTestDbContext assertionContext = CreateDbContext();

        Assert.Equal(2, assertionContext.TestEntities.Count(e => e.Name == "Duplicated"));
    }

    [Fact]
    public async Task SaveChangesAsync_PersistsPendingChangesToDatabase()
    {
        // Arrange
        await using var context = CreateDbContext();

        var transactionUnit = new DbContextUnit<UnitTestDbContext>(context);

        var newEntity = new TestEntity { Name = "Entity 4" };

        context.TestEntities.Add(newEntity);

        // Act
        int savedChanges = await transactionUnit.SaveChangesAsync(CancellationToken.None);

        // Assert
        Assert.Equal(1, savedChanges);

        await using var assertionContext = CreateDbContext();

        Assert.Contains(assertionContext.TestEntities, e => e.Name == "Entity 4");
    }

    [Fact]
    public async Task ExecuteInTransactionAsync_WhenAlreadyInTransaction_DoesNotStartNestedTransaction()
    {
        // Arrange
        var testEntity1 = new TestEntity { Name = "New Entity 1" };
        var testEntity2 = new TestEntity { Name = "New Entity 2" };

        _expectedEntities.Add(testEntity1);
        _expectedEntities.Add(testEntity2);

        IResult result;

        await using (UnitTestDbContext unitTestContext = CreateDbContext())
        {
            await using IDbContextTransaction transaction = await unitTestContext.Database.BeginTransactionAsync(TestContext.Current.CancellationToken);

            var transactionUnit = new DbContextUnit<UnitTestDbContext>(unitTestContext);

            // Act
            result = await transactionUnit.ExecuteInTransactionAsync(async cancellationToken =>
            {
                unitTestContext.TestEntities.Add(testEntity1);
                unitTestContext.TestEntities.Add(testEntity2);

                await transactionUnit.SaveChangesAsync(cancellationToken);

                return new Success();
            }, TestContext.Current.CancellationToken);

            await transaction.CommitAsync(TestContext.Current.CancellationToken);
        }

        // Assert
        result.ShouldBeSuccess();

        await using UnitTestDbContext assertionContext = CreateDbContext();

        Assert.Equal(_expectedEntities.Select(e => e.Name), assertionContext.TestEntities.Select(e => e.Name));
    }

    [Fact]
    public async Task ExecuteInTransactionAsync_WhenSuccessful_CommitsTransactionAndPersistsChanges()
    {
        // Arrange
        var testEntity1 = new TestEntity { Name = "New Entity 1" };
        var testEntity2 = new TestEntity { Name = "New Entity 2" };

        _expectedEntities.Add(testEntity1);
        _expectedEntities.Add(testEntity2);

        const string testResponse = "Test Response";

        IResult<string> result;

        await using (UnitTestDbContext unitTestContext = CreateDbContext())
        {
            var transactionUnit = new DbContextUnit<UnitTestDbContext>(unitTestContext);

            // Act
            result = await transactionUnit.ExecuteInTransactionAsync(async cancellationToken =>
            {
                unitTestContext.TestEntities.Add(testEntity1);
                unitTestContext.TestEntities.Add(testEntity2);

                await transactionUnit.SaveChangesAsync(cancellationToken);

                return new Success<string>(testResponse);
            }, TestContext.Current.CancellationToken);
        }

        // Assert
        result.ShouldBeSuccess(testResponse);

        await using UnitTestDbContext assertionContext = CreateDbContext();

        Assert.Equal(_expectedEntities.Select(e => e.Name), assertionContext.TestEntities.Select(e => e.Name));
    }

    [Fact]
    public async Task ExecuteInTransactionAsync_WhenUnsuccessful_RollsBackTransactionClearsChangeTrackerAndDoesNotPersistChanges()
    {
        // Arrange
        var testEntity1 = new TestEntity { Name = "New Entity 1" };
        var testEntity2 = new TestEntity { Name = "New Entity 2" };

        const string testErrorMessage = "Test Domain Error";

        IResult result;

        await using (UnitTestDbContext unitTestContext = CreateDbContext())
        {
            var transactionUnit = new DbContextUnit<UnitTestDbContext>(unitTestContext);

            // Act
            result = await transactionUnit.ExecuteInTransactionAsync(async cancellationToken =>
            {
                unitTestContext.TestEntities.Add(testEntity1);
                unitTestContext.TestEntities.Add(testEntity2);

                await transactionUnit.SaveChangesAsync(cancellationToken);

                return new DomainError(testErrorMessage);
            }, TestContext.Current.CancellationToken);

            // Assert ChangeTracker is cleared on failure
            Assert.Empty(unitTestContext.ChangeTracker.Entries());
        }

        // Assert
        result.ShouldBeDomainError(testErrorMessage);

        await using UnitTestDbContext assertionContext = CreateDbContext();

        Assert.Equal(_expectedEntities.Select(e => e.Name), assertionContext.TestEntities.Select(e => e.Name));
    }

    [Fact]
    public async Task ExecuteInTransactionAsync_WhenUnsuccessfulAndTokenCanceled_ReturnsFailureAndDoesNotPersistChanges()
    {
        // Arrange
        await using UnitTestDbContext context = CreateDbContext();

        var transactionUnit = new DbContextUnit<UnitTestDbContext>(context);

        using var cancellationTokenSource = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

        var failure = new DomainError("Test Domain Error");

        // Act
        IResult result = await transactionUnit.ExecuteInTransactionAsync(async cancellationToken =>
        {
            context.TestEntities.Add(new TestEntity { Name = "Canceled" });

            await transactionUnit.SaveChangesAsync(cancellationToken);

            await cancellationTokenSource.CancelAsync();

            return failure;
        }, cancellationTokenSource.Token);

        // Assert
        Assert.Same(failure, result);
        Assert.Empty(context.ChangeTracker.Entries());

        await using UnitTestDbContext assertionContext = CreateDbContext();

        Assert.Equal(_expectedEntities.Select(e => e.Name), assertionContext.TestEntities.Select(e => e.Name));
    }

    [Fact]
    public async Task ExecuteInTransactionAsync_WhenExceptionOccurs_RollsBackTransactionClearsChangeTrackerAndRethrowsException()
    {
        // Arrange
        var testEntity1 = new TestEntity { Name = "New Entity 1" };
        var testEntity2 = new TestEntity { Name = "New Entity 2" };

        const string testExceptionMessage = "Test Exception Message";

        await using UnitTestDbContext unitTestContext = CreateDbContext();

        var transactionUnit = new DbContextUnit<UnitTestDbContext>(unitTestContext);

        // Act & Assert
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            await transactionUnit.ExecuteInTransactionAsync<IResult>(async cancellationToken =>
            {
                unitTestContext.TestEntities.Add(testEntity1);
                unitTestContext.TestEntities.Add(testEntity2);

                await transactionUnit.SaveChangesAsync(cancellationToken);

                throw new InvalidOperationException(testExceptionMessage);
            }, TestContext.Current.CancellationToken);
        });

        Assert.Equal(testExceptionMessage, exception.Message);

        // Assert ChangeTracker is cleared on exception
        Assert.Empty(unitTestContext.ChangeTracker.Entries());

        await using UnitTestDbContext assertionContext = CreateDbContext();

        Assert.Equal(_expectedEntities.Select(e => e.Name), assertionContext.TestEntities.Select(e => e.Name));
    }

    [Fact]
    public async Task HasActiveTransaction_ReflectsTheTransactionOnTheDbContext()
    {
        // Arrange
        await using UnitTestDbContext context = CreateDbContext();

        IStateUnit stateUnit = new DbContextUnit<UnitTestDbContext>(context);

        // Act & Assert
        Assert.False(stateUnit.HasActiveTransaction);

        await using (IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(TestContext.Current.CancellationToken))
        {
            Assert.True(stateUnit.HasActiveTransaction);

            await transaction.CommitAsync(TestContext.Current.CancellationToken);
        }

        Assert.False(stateUnit.HasActiveTransaction);
    }
}
