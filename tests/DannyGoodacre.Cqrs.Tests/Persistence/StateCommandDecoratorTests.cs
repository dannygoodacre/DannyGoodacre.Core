namespace DannyGoodacre.Cqrs.Tests;

public sealed class StateCommandDecoratorTests
{
    public sealed class Command : ICommand<Guid>;

    public sealed class StateCommand : IStateCommand, ICommand<Guid>;

    public sealed class TransactedStateCommand : ITransactedStateCommand, ICommand<Guid>;

    private readonly StateCommandTestContext<StateCommand, Guid> _stateCommandContext = new(MockBehavior.Strict);

    [Fact]
    public async Task HandleAsync_WhenInnerHandlerFails_DoesNotSaveStateOrExecuteHook()
    {
        // Arrange
        var command = new StateCommand();

        var failureResult = new Conflict<Guid>("Database validation error");

        _stateCommandContext.InnerMock
            .Setup(x => x.HandleAsync(command, It.IsAny<CancellationToken>()))
            .ReturnsAsync(failureResult);

        var pipeline = _stateCommandContext.CreatePipeline(includePostCommitHook: true);

        // Act
        IResult<Guid> result = await pipeline.HandleAsync(command, CancellationToken.None);

        // Assert
        result.ShouldBeConflict("Database validation error");

        _stateCommandContext.StateUnitMock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);

        _stateCommandContext.PostCommitHookMock.Verify(x => x.AfterCommitAsync(It.IsAny<StateCommand>(), It.IsAny<IResult<Guid>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task HandleAsync_WhenCommandIsNotIStateCommand_BypassesSaveStateAndHook()
    {
        // Arrange
        var context = new StateCommandTestContext<Command, Guid>(MockBehavior.Strict);

        var command = new Command();

        var expectedId = Guid.NewGuid();

        var successResult = new Success<Guid>(expectedId);

        context.InnerMock
            .Setup(x => x.HandleAsync(command, It.IsAny<CancellationToken>()))
            .ReturnsAsync(successResult);

        var pipeline = context.CreatePipeline(includePostCommitHook: true);

        // Act
        IResult<Guid> result = await pipeline.HandleAsync(command, CancellationToken.None);

        // Assert
        result.ShouldBeSuccess(expectedId);

        context.StateUnitMock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);

        context.PostCommitHookMock.Verify(x => x.AfterCommitAsync(It.IsAny<Command>(), It.IsAny<IResult<Guid>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task HandleAsync_WhenCommandIsITransactedCommand_BypassesSaveStateAndHook()
    {
        // Arrange
        var context = new StateCommandTestContext<TransactedStateCommand, Guid>(MockBehavior.Strict);

        var command = new TransactedStateCommand();

        var expectedId = Guid.NewGuid();

        var successResult = new Success<Guid>(expectedId);

        context.InnerMock
            .Setup(x => x.HandleAsync(command, It.IsAny<CancellationToken>()))
            .ReturnsAsync(successResult);

        var pipeline = context.CreatePipeline(includePostCommitHook: true);

        // Act
        IResult<Guid> result = await pipeline.HandleAsync(command, CancellationToken.None);

        // Assert
        result.ShouldBeSuccess(expectedId);

        context.StateUnitMock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);

        context.PostCommitHookMock.Verify(x => x.AfterCommitAsync(It.IsAny<TransactedStateCommand>(), It.IsAny<IResult<Guid>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task HandleAsync_WhenSaveChangesIsCanceledByCaller_LogsAndReturnsCanceled()
    {
        // Arrange
        using var cts = new CancellationTokenSource();

        await cts.CancelAsync();

        var command = new StateCommand();

        var successResult = new Success<Guid>(Guid.NewGuid());

        _stateCommandContext.InnerMock
            .Setup(x => x.HandleAsync(command, It.IsAny<CancellationToken>()))
            .ReturnsAsync(successResult);

        _stateCommandContext.StateUnitMock
            .Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException(cts.Token));

        var pipeline = _stateCommandContext.CreatePipeline();

        // Act
        IResult<Guid> result = await pipeline.HandleAsync(command, cts.Token);

        // Assert
        result.ShouldBeCanceled();

        _stateCommandContext.LogCollector.ShouldHaveLogged(CqrsLogEvent.SaveChangesCanceled, LogLevel.Warning);
    }

    [Fact]
    public async Task HandleAsync_WhenSaveChangesThrowsOperationCanceledWithoutCallerCancellation_LogsFaultAndReturnsInternalError()
    {
        // Arrange
        var command = new StateCommand();

        var successResult = new Success<Guid>(Guid.NewGuid());

        _stateCommandContext.InnerMock
            .Setup(x => x.HandleAsync(command, It.IsAny<CancellationToken>()))
            .ReturnsAsync(successResult);

        _stateCommandContext.StateUnitMock
            .Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException());

        var pipeline = _stateCommandContext.CreatePipeline();

        // Act
        IResult<Guid> result = await pipeline.HandleAsync(command, CancellationToken.None);

        // Assert
        result.ShouldBeInternalError();

        _stateCommandContext.LogCollector.ShouldHaveLogged(CqrsLogEvent.SaveChangesFaulted, LogLevel.Error);
    }

    [Fact]
    public async Task HandleAsync_WhenSaveChangesThrowsUnhandledException_LogsFaultAndReturnsInternalError()
    {
        // Arrange
        var command = new StateCommand();

        var successResult = new Success<Guid>(Guid.NewGuid());

        var dbException = new InvalidOperationException("DB deadlock");

        _stateCommandContext.InnerMock
            .Setup(x => x.HandleAsync(command, It.IsAny<CancellationToken>()))
            .ReturnsAsync(successResult);

        _stateCommandContext.StateUnitMock
            .Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(dbException);

        var pipeline = _stateCommandContext.CreatePipeline();

        // Act
        IResult<Guid> result = await pipeline.HandleAsync(command, CancellationToken.None);

        // Assert
        result.ShouldBeInternalError(dbException);

        var faultLog = _stateCommandContext.LogCollector.ShouldHaveLogged(CqrsLogEvent.SaveChangesFaulted, LogLevel.Error);

        Assert.Equal(dbException, faultLog.Exception);
    }

    [Fact]
    public async Task HandleAsync_WhenPostCommitHookIsNull_SavesStateAndReturnsResult()
    {
        // Arrange
        var command = new StateCommand();

        var expectedId = Guid.NewGuid();

        var successResult = new Success<Guid>(expectedId);

        _stateCommandContext.InnerMock
            .Setup(x => x.HandleAsync(command, It.IsAny<CancellationToken>()))
            .ReturnsAsync(successResult);

        _stateCommandContext.StateUnitMock
            .Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        var pipeline = _stateCommandContext.CreatePipeline(includePostCommitHook: false);

        // Act
        IResult<Guid> result = await pipeline.HandleAsync(command, CancellationToken.None);

        // Assert
        result.ShouldBeSuccess(expectedId);

        _stateCommandContext.StateUnitMock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task HandleAsync_WhenTokenCanceledAfterSave_StillRunsHookWithoutTheCallerToken()
    {
        // Arrange
        var command = new StateCommand();

        var expectedId = Guid.NewGuid();

        var successResult = new Success<Guid>(expectedId);

        _stateCommandContext.InnerMock
            .Setup(x => x.HandleAsync(command, It.IsAny<CancellationToken>()))
            .ReturnsAsync(successResult);

        _stateCommandContext.StateUnitMock
            .Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        using var cts = new CancellationTokenSource();

        await cts.CancelAsync();

        _stateCommandContext.PostCommitHookMock
            .Setup(x => x.AfterCommitAsync(command, successResult, CancellationToken.None))
            .Returns(Task.CompletedTask);

        var pipeline = _stateCommandContext.CreatePipeline(includePostCommitHook: true);

        // Act
        IResult<Guid> result = await pipeline.HandleAsync(command, cts.Token);

        // Assert
        result.ShouldBeSuccess(expectedId);


        // The data is committed, so the hook runs with CancellationToken.None.
        _stateCommandContext.PostCommitHookMock.Verify(x => x.AfterCommitAsync(command, successResult, CancellationToken.None), Times.Once);
    }

    [Fact]
    public async Task HandleAsync_WhenHookThrowsOperationCanceled_LogsMidExecutionCancellationAndSwallowsException()
    {
        // Arrange
        var command = new StateCommand();

        var expectedId = Guid.NewGuid();

        var successResult = new Success<Guid>(expectedId);

        _stateCommandContext.InnerMock
            .Setup(x => x.HandleAsync(command, It.IsAny<CancellationToken>()))
            .ReturnsAsync(successResult);

        _stateCommandContext.StateUnitMock
            .Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        _stateCommandContext.PostCommitHookMock
            .Setup(x => x.AfterCommitAsync(command, successResult, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException());

        var pipeline = _stateCommandContext.CreatePipeline(includePostCommitHook: true);

        // Act
        IResult<Guid> result = await pipeline.HandleAsync(command, CancellationToken.None);

        // Assert
        result.ShouldBeSuccess(expectedId);

        _stateCommandContext.LogCollector.ShouldHaveLogged(CqrsLogEvent.PostCommitHookCanceledMidExecution, LogLevel.Warning);
    }

    [Fact]
    public async Task HandleAsync_WhenHookThrowsUnhandledException_LogsFaultAndReturnsOriginalResult()
    {
        // Arrange
        var command = new StateCommand();

        var expectedId = Guid.NewGuid();

        var successResult = new Success<Guid>(expectedId);

        var hookException = new InvalidOperationException("Event publication failed");

        _stateCommandContext.InnerMock
            .Setup(x => x.HandleAsync(command, It.IsAny<CancellationToken>()))
            .ReturnsAsync(successResult);

        _stateCommandContext.StateUnitMock
            .Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        _stateCommandContext.PostCommitHookMock
            .Setup(x => x.AfterCommitAsync(command, successResult, It.IsAny<CancellationToken>()))
            .ThrowsAsync(hookException);

        var pipeline = _stateCommandContext.CreatePipeline(includePostCommitHook: true);

        // Act
        IResult<Guid> result = await pipeline.HandleAsync(command, CancellationToken.None);

        // Assert
        // The data is committed, so a hook failure does not change the result.
        result.ShouldBeSuccess();

        var faultLog = _stateCommandContext.LogCollector.ShouldHaveLogged(CqrsLogEvent.PostCommitFaulted, LogLevel.Error);

        Assert.Equal(hookException, faultLog.Exception);
    }

    [Fact]
    public async Task HandleAsync_WhenAllSucceed_SavesStateExecutesHookAndReturnsSuccess()
    {
        // Arrange
        var command = new StateCommand();

        var expectedId = Guid.NewGuid();

        var successResult = new Success<Guid>(expectedId);

        _stateCommandContext.InnerMock
            .Setup(x => x.HandleAsync(command, It.IsAny<CancellationToken>()))
            .ReturnsAsync(successResult);

        _stateCommandContext.StateUnitMock
            .Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        _stateCommandContext.PostCommitHookMock
            .Setup(x => x.AfterCommitAsync(command, successResult, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var pipeline = _stateCommandContext.CreatePipeline(includePostCommitHook: true);

        // Act
        IResult<Guid> result = await pipeline.HandleAsync(command, CancellationToken.None);

        // Assert
        result.ShouldBeSuccess(expectedId);

        _stateCommandContext.StateUnitMock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);

        _stateCommandContext.PostCommitHookMock.Verify(x => x.AfterCommitAsync(command, successResult, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task HandleAsync_WhenUnmanagedTransactionIsOpen_LogsWarningAndRunsHook()
    {
        // Arrange
        var command = new StateCommand();

        var successResult = new Success<Guid>(Guid.NewGuid());

        _stateCommandContext.InnerMock
            .Setup(x => x.HandleAsync(command, It.IsAny<CancellationToken>()))
            .ReturnsAsync(successResult);

        _stateCommandContext.SetupSaveChangesAsync();

        // A transaction is open, but the pipeline did not start it.
        _stateCommandContext.SetupHasActiveTransaction(true);

        _stateCommandContext.PostCommitHookMock
            .Setup(x => x.AfterCommitAsync(command, successResult, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var pipeline = _stateCommandContext.CreatePipeline(includePostCommitHook: true);

        // Act
        IResult<Guid> result = await pipeline.HandleAsync(command, CancellationToken.None);

        // Assert
        result.ShouldBeSuccess();

        _stateCommandContext.LogCollector.ShouldHaveLogged(CqrsLogEvent.PostCommitHookInUnmanagedTransaction, LogLevel.Warning);

        _stateCommandContext.PostCommitHookMock.Verify(
            x => x.AfterCommitAsync(command, successResult, It.IsAny<CancellationToken>()),
            Times.Once);
    }
}
