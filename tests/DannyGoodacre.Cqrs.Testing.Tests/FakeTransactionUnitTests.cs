using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace DannyGoodacre.Cqrs.Testing.Tests;

public sealed class FakeTransactionUnitTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private readonly FakeTransactionUnit _unit = new();

    [Fact]
    public async Task ExecuteInTransactionAsync_WhenOperationSucceeds_ShouldCommit()
    {
        IResult result = await _unit.ExecuteInTransactionAsync(_ =>
        {
            Assert.True(_unit.HasActiveTransaction);

            return Task.FromResult<IResult>(new Success());
        }, Token);

        result.ShouldBeSuccess();
        Assert.Equal(1, _unit.TransactionsStarted);
        Assert.Equal(1, _unit.TransactionsCommitted);
        Assert.Equal(0, _unit.TransactionsRolledBack);
        Assert.False(_unit.HasActiveTransaction);
    }

    [Fact]
    public async Task ExecuteInTransactionAsync_WhenOperationFails_ShouldRollBack()
    {
        IResult result = await _unit.ExecuteInTransactionAsync(_ => Task.FromResult<IResult>(new DomainError("Rejected.")), Token);

        result.ShouldBeDomainError("Rejected.");
        Assert.Equal(1, _unit.TransactionsStarted);
        Assert.Equal(0, _unit.TransactionsCommitted);
        Assert.Equal(1, _unit.TransactionsRolledBack);
        Assert.False(_unit.HasActiveTransaction);
    }

    [Fact]
    public async Task ExecuteInTransactionAsync_WhenOperationThrows_ShouldRollBackAndRethrow()
    {
        var exception = new InvalidOperationException("Failed.");

        Assert.Same(exception, await Assert.ThrowsAsync<InvalidOperationException>(
            () => _unit.ExecuteInTransactionAsync<IResult>(_ => throw exception, Token)));

        Assert.Equal(1, _unit.TransactionsStarted);
        Assert.Equal(0, _unit.TransactionsCommitted);
        Assert.Equal(1, _unit.TransactionsRolledBack);
        Assert.False(_unit.HasActiveTransaction);
    }

    [Fact]
    public async Task ExecuteInTransactionAsync_WhenNested_ShouldJoinTheOpenTransaction()
    {
        await _unit.ExecuteInTransactionAsync(
            ct => _unit.ExecuteInTransactionAsync(_ => Task.FromResult<IResult>(new Success()), ct),
            Token);

        Assert.Equal(1, _unit.TransactionsStarted);
        Assert.Equal(1, _unit.TransactionsCommitted);
    }

    [Fact]
    public async Task ExecuteInTransactionAsync_WhenTransactionIsAlreadyActive_ShouldJoinItWithoutCounting()
    {
        _unit.HasActiveTransaction = true;

        await _unit.ExecuteInTransactionAsync(_ => Task.FromResult<IResult>(new Success()), Token);

        Assert.Equal(0, _unit.TransactionsStarted);
        Assert.Equal(0, _unit.TransactionsCommitted);
        Assert.True(_unit.HasActiveTransaction);
    }

    [Fact]
    public async Task SaveChangesAsync_ShouldCountSaves()
    {
        Assert.Equal(0, await _unit.SaveChangesAsync(Token));
        await _unit.SaveChangesAsync(Token);

        Assert.Equal(2, _unit.SaveChangesCount);
    }

    [Fact]
    public async Task SaveChangesAsync_WhenSaveChangesExceptionIsSet_ShouldThrowItWithoutCounting()
    {
        var exception = new InvalidOperationException("Save failed.");
        _unit.SaveChangesException = exception;

        Assert.Same(exception, await Assert.ThrowsAsync<InvalidOperationException>(() => _unit.SaveChangesAsync(Token)));
        Assert.Equal(0, _unit.SaveChangesCount);
    }

    [Fact]
    public async Task Pipeline_WhenTransactedCommandSucceeds_ShouldSaveCommitAndThenRunHooks()
    {
        await using CqrsTestHost host = TestHost.Create(services => services.AddSingleton(_unit));

        IResult result = await host.SendAsync(new TransactedCommand(Outcome.Succeed), Token);

        result.ShouldBeSuccess();
        Assert.Equal(1, _unit.SaveChangesCount);
        Assert.Equal(1, _unit.TransactionsCommitted);
        Assert.Equal((false, 1), Assert.Single(GetHookLog(host).Runs));
    }

    [Fact]
    public async Task Pipeline_WhenTransactedCommandIsNested_ShouldUseOneTransaction()
    {
        await using CqrsTestHost host = TestHost.Create(services => services.AddSingleton(_unit));

        IResult result = await host.SendAsync(new TransactedCommand(Outcome.Nested), Token);

        result.ShouldBeSuccess();
        Assert.Equal(1, _unit.TransactionsStarted);
        Assert.Equal(1, _unit.TransactionsCommitted);
        Assert.Equal(2, _unit.SaveChangesCount);
    }

    [Fact]
    public async Task Pipeline_WhenTransactedCommandFails_ShouldRollBackWithoutRunningHooks()
    {
        await using CqrsTestHost host = TestHost.Create(services => services.AddSingleton(_unit));

        IResult result = await host.SendAsync(new TransactedCommand(Outcome.Fail), Token);

        result.ShouldBeDomainError("Rejected.");
        Assert.Equal(1, _unit.TransactionsRolledBack);
        Assert.Equal(0, _unit.SaveChangesCount);
        Assert.Empty(GetHookLog(host).Runs);
    }

    [Fact]
    public async Task Pipeline_WhenTransactedCommandThrows_ShouldRollBackAndReturnInternalError()
    {
        await using CqrsTestHost host = TestHost.Create(services => services.AddSingleton(_unit));

        IResult result = await host.SendAsync(new TransactedCommand(Outcome.Throw), Token);

        result.ShouldBeInternalError().ShouldHaveException<InvalidOperationException>();
        Assert.Equal(1, _unit.TransactionsRolledBack);
        host.LogCollector.ShouldHaveLogged(CqrsLogEvent.TransactionFaulted, LogLevel.Error);
    }

    [Fact]
    public async Task Pipeline_WhenSaveChangesThrows_ShouldReturnInternalError()
    {
        var exception = new InvalidOperationException("Save failed.");
        _unit.SaveChangesException = exception;

        await using CqrsTestHost host = TestHost.Create(services => services.AddSingleton(_unit));

        IResult result = await host.SendAsync(new StateCommand(), Token);

        result.ShouldBeInternalError(exception);
        host.LogCollector.ShouldHaveLogged(CqrsLogEvent.SaveChangesFaulted, LogLevel.Error);
    }

    [Fact]
    public async Task Pipeline_WhenTransactionIsAlreadyActive_ShouldWarnThatHooksRunBeforeItCommits()
    {
        _unit.HasActiveTransaction = true;

        await using CqrsTestHost host = TestHost.Create(services => services.AddSingleton(_unit));

        await host.SendAsync(new TransactedCommand(Outcome.Succeed), Token);

        Assert.Equal(0, _unit.TransactionsStarted);
        host.LogCollector.ShouldHaveLogged(CqrsLogEvent.PostCommitHookInUnmanagedTransaction, LogLevel.Warning);
    }

    private static HookLog GetHookLog(CqrsTestHost host)
    {
        using IServiceScope scope = host.CreateScope();

        return scope.ServiceProvider.GetRequiredService<HookLog>();
    }
}
