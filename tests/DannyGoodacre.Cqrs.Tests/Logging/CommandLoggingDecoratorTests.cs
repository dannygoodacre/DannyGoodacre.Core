namespace DannyGoodacre.Cqrs.Tests;

public sealed class CommandLoggingDecoratorTests
{
    public sealed class TestCommand : ICommand<string>;

    private sealed class CommandLoggingTestContext<TCommand, TResult>(MockBehavior mockBehavior = MockBehavior.Default)
        : TestContext<TCommand>
        where TCommand : class, ICommand<TResult>
        where TResult : notnull
    {
        public Mock<ICommandHandler<TCommand, TResult>> InnerMock { get; } = new(mockBehavior);

        public PostCommitScope PostCommitScope { get; } = new();

        public ICommandHandler<TCommand, TResult> CreatePipeline()
            => new CommandLoggingDecorator<TCommand, TResult>(InnerMock.Object, Logger, PostCommitScope);
    }

    private readonly CommandLoggingTestContext<TestCommand, string> _context = new(MockBehavior.Strict);

    [Fact]
    public async Task HandleAsync_WhenInnerHandlerSucceeds_LogsStartedAndSucceededAndReturnsResult()
    {
        // Arrange
        var command = new TestCommand();

        const string expectedPayload = "Payload";

        var expectedResult = new Success<string>(expectedPayload);

        _context.InnerMock
            .Setup(x => x.HandleAsync(command, It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedResult);

        var pipeline = _context.CreatePipeline();

        // Act
        IResult<string> result = await pipeline.HandleAsync(command, CancellationToken.None);

        // Assert
        result.ShouldBeSuccess(expectedPayload);

        _context.LogCollector.ShouldHaveLogged(CqrsLogEvent.RequestStarted, LogLevel.Information);
        Assert.Matches(@"completed successfully in \d+\.\dms$", _context.LogCollector.ShouldHaveLogged(CqrsLogEvent.RequestSucceeded, LogLevel.Information).Message);
    }

    [Fact]
    public async Task HandleAsync_WhenInnerHandlerFails_LogsStartedAndFailedAndReturnsFailure()
    {
        // Arrange
        var command = new TestCommand();

        const string expectedMessage = "Already exists";

        var expectedResult = new Conflict<string>(expectedMessage);

        _context.InnerMock
            .Setup(x => x.HandleAsync(command, It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedResult);

        var pipeline = _context.CreatePipeline();

        // Act
        IResult<string> result = await pipeline.HandleAsync(command, CancellationToken.None);

        // Assert
        result.ShouldBeConflict(expectedMessage);

        _context.LogCollector.ShouldHaveLogged(CqrsLogEvent.RequestStarted, LogLevel.Information);
        Assert.Matches(@"failed after \d+\.\dms: ", _context.LogCollector.ShouldHaveLogged(CqrsLogEvent.RequestFailed, LogLevel.Warning).Message);
    }

    [Fact]
    public async Task HandleAsync_WhenTokenCancelledPreExecution_LogsPreExecutionCancellationAndShortCircuits()
    {
        // Arrange
        var command = new TestCommand();

        using var cts = new CancellationTokenSource();

        await cts.CancelAsync();

        var pipeline = _context.CreatePipeline();

        // Act
        IResult<string> result = await pipeline.HandleAsync(command, cts.Token);

        // Assert
        result.ShouldBeCanceled();

        _context.LogCollector.ShouldHaveLogged(CqrsLogEvent.RequestStarted, LogLevel.Information);
        _context.LogCollector.ShouldHaveLogged(CqrsLogEvent.RequestCanceledPreExecution, LogLevel.Warning);
    }

    [Fact]
    public async Task HandleAsync_WhenCallerCancelsDuringExecution_LogsMidExecutionCancellationAndReturnsCanceled()
    {
        // Arrange
        using var cts = new CancellationTokenSource();

        var command = new TestCommand();

        _context.InnerMock
            .Setup(x => x.HandleAsync(command, It.IsAny<CancellationToken>()))
            .Callback(() => cts.Cancel())
            .ThrowsAsync(new OperationCanceledException());

        var pipeline = _context.CreatePipeline();

        // Act
        IResult<string> result = await pipeline.HandleAsync(command, cts.Token);

        // Assert
        result.ShouldBeCanceled();

        _context.LogCollector.ShouldHaveLogged(CqrsLogEvent.RequestStarted, LogLevel.Information);
        Assert.Matches(@"canceled after \d+\.\dms during handling$", _context.LogCollector.ShouldHaveLogged(CqrsLogEvent.RequestCanceledMidExecution, LogLevel.Warning).Message);
    }

    [Fact]
    public async Task HandleAsync_WhenInnerHandlerThrowsOperationCanceledWithoutCallerCancellation_LogsFaultAndReturnsInternalError()
    {
        // Arrange
        var command = new TestCommand();

        _context.InnerMock
            .Setup(x => x.HandleAsync(command, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException());

        var pipeline = _context.CreatePipeline();

        // Act
        IResult<string> result = await pipeline.HandleAsync(command, CancellationToken.None);

        // Assert
        result.ShouldBeInternalError();

        _context.LogCollector.ShouldHaveLogged(CqrsLogEvent.RequestStarted, LogLevel.Information);
        _context.LogCollector.ShouldHaveLogged(CqrsLogEvent.RequestFaulted, LogLevel.Error);
    }

    [Fact]
    public async Task HandleAsync_WhenInnerHandlerThrowsUnhandledException_LogsFaultWithExceptionAndReturnsInternalError()
    {
        // Arrange
        var command = new TestCommand();

        var expectedException = new InvalidOperationException("Exception message");

        _context.InnerMock
            .Setup(x => x.HandleAsync(command, It.IsAny<CancellationToken>()))
            .ThrowsAsync(expectedException);

        var pipeline = _context.CreatePipeline();

        // Act
        IResult<string> result = await pipeline.HandleAsync(command, CancellationToken.None);

        // Assert
        result.ShouldBeInternalError(expectedException);

        _context.LogCollector.ShouldHaveLogged(CqrsLogEvent.RequestStarted, LogLevel.Information);

        var faultLog = _context.LogCollector.ShouldHaveLogged(CqrsLogEvent.RequestFaulted, LogLevel.Error);

        Assert.Equal(expectedException, faultLog.Exception);
        Assert.Matches(@"threw an exception after \d+\.\dms$", faultLog.Message);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public async Task HandleAsync_WhenInnerHandlerFails_DoomsOnlyATransactionInProgress(bool inTransaction, bool expectedDoomed)
    {
        // Arrange
        var command = new TestCommand();

        _context.InnerMock
            .Setup(x => x.HandleAsync(command, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Conflict<string>("Failed"));

        if (inTransaction)
        {
            _context.PostCommitScope.Begin();
        }

        var pipeline = _context.CreatePipeline();

        // Act
        await pipeline.HandleAsync(command, CancellationToken.None);

        // Assert
        Assert.Equal(expectedDoomed, _context.PostCommitScope.IsDoomed);
    }
}
