using Microsoft.Extensions.Logging.Abstractions;

namespace DannyGoodacre.Cqrs.Tests;

/// <summary>
/// Tests a transacted parent command whose child command fails, with the real decorators.
/// </summary>
public sealed class NestedCommandFailureTests
{
    public sealed class StateChildCommand : IStateCommand;

    public sealed class TransactedChildCommand : ITransactedStateCommand;

    public sealed class ParentCommand : ITransactedStateCommand;

    public sealed class ParentCommandWithResult : ITransactedStateCommand<int>;

    private static readonly Error DoomedError = new(PostCommitScope.DoomedMessage);

    private readonly List<string> _events = [];

    private readonly PostCommitScope _postCommitScope = new();

    private readonly Mock<ITransactionUnit> _transactionUnitMock = new(MockBehavior.Strict);

    private readonly Mock<ICommandHandler<StateChildCommand>> _stateChildHandlerMock = new(MockBehavior.Strict);

    private readonly Mock<ICommandHandler<TransactedChildCommand>> _transactedChildHandlerMock = new(MockBehavior.Strict);

    private readonly Mock<ICommandHandler<ParentCommand>> _parentHandlerMock = new(MockBehavior.Strict);

    private readonly Mock<ICommandHandler<ParentCommandWithResult, int>> _parentWithResultHandlerMock = new(MockBehavior.Strict);

    private readonly ICommandHandler<StateChildCommand> _stateChildPipeline;

    private readonly ICommandHandler<TransactedChildCommand> _transactedChildPipeline;

    public NestedCommandFailureTests()
    {
        _transactionUnitMock
            .Setup(x => x.HasActiveTransaction)
            .Returns(false);

        _transactionUnitMock
            .Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Callback(() => _events.Add("save"))
            .ReturnsAsync(1);

        _stateChildPipeline = new StateCommandDecorator<StateChildCommand>(
            _stateChildHandlerMock.Object,
            _transactionUnitMock.Object,
            NullLogger<StateChildCommand>.Instance,
            _postCommitScope,
            []);

        _transactedChildPipeline = new TransactedStateCommandDecorator<TransactedChildCommand>(
            new StateCommandDecorator<TransactedChildCommand>(
                _transactedChildHandlerMock.Object,
                _transactionUnitMock.Object,
                NullLogger<TransactedChildCommand>.Instance,
                _postCommitScope,
                []),
            _transactionUnitMock.Object,
            NullLogger<TransactedChildCommand>.Instance,
            _postCommitScope,
            []);
    }

    private ICommandHandler<ParentCommand> CreateParentPipeline()
        => new TransactedStateCommandDecorator<ParentCommand>(
            _parentHandlerMock.Object,
            _transactionUnitMock.Object,
            NullLogger<ParentCommand>.Instance,
            _postCommitScope,
            []);

    private void SetupParentHandler(Func<CancellationToken, Task<IResult>> handle)
        => _parentHandlerMock
            .Setup(x => x.HandleAsync(It.IsAny<ParentCommand>(), It.IsAny<CancellationToken>()))
            .Returns((ParentCommand _, CancellationToken ct) => handle(ct));

    private void SetupStateChild(IResult result)
        => _stateChildHandlerMock
            .Setup(x => x.HandleAsync(It.IsAny<StateChildCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(result);

    private void SetupTransactedChild(IResult result)
        => _transactedChildHandlerMock
            .Setup(x => x.HandleAsync(It.IsAny<TransactedChildCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(result);

    // Every call, nested or not, runs its operation; a TimeoutException on an earlier attempt simulates an
    // execution strategy retry.
    private void SetupTransaction<TResultWrapper>(int attempts = 1)
        where TResultWrapper : IResult
        => _transactionUnitMock
            .Setup(x => x.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<TResultWrapper>>>(), It.IsAny<CancellationToken>()))
            .Returns(async (Func<CancellationToken, Task<TResultWrapper>> operation, CancellationToken ct) =>
            {
                for (int attempt = 1; ; attempt++)
                {
                    try
                    {
                        return await operation(ct);
                    }
                    catch (TimeoutException) when (attempt < attempts)
                    {
                    }
                }
            });

    [Fact]
    public async Task HandleAsync_WhenTransactedChildFailsAndParentCarriesOn_ReturnsInternalErrorWithoutSaving()
    {
        // Arrange
        SetupTransaction<IResult>();
        SetupTransactedChild(new Conflict("Child failed"));
        SetupParentHandler(async ct =>
        {
            await _transactedChildPipeline.HandleAsync(new TransactedChildCommand(), ct);

            return new Success();
        });

        // Act
        IResult result = await CreateParentPipeline().HandleAsync(new ParentCommand(), CancellationToken.None);

        // Assert
        result.ShouldBeInternalError(DoomedError);

        Assert.Empty(_events);
    }

    [Fact]
    public async Task HandleAsync_WhenStateChildFailsAndParentCarriesOn_ReturnsInternalErrorWithoutSaving()
    {
        // Arrange
        SetupTransaction<IResult>();
        SetupStateChild(new Conflict("Child failed"));
        SetupParentHandler(async ct =>
        {
            await _stateChildPipeline.HandleAsync(new StateChildCommand(), ct);

            return new Success();
        });

        // Act
        IResult result = await CreateParentPipeline().HandleAsync(new ParentCommand(), CancellationToken.None);

        // Assert
        result.ShouldBeInternalError(DoomedError);

        Assert.Empty(_events);
    }

    [Fact]
    public async Task HandleAsync_WhenChildThrowsAndParentCarriesOn_ReturnsInternalErrorWithoutSaving()
    {
        // Arrange
        SetupTransaction<IResult>();

        _stateChildHandlerMock
            .Setup(x => x.HandleAsync(It.IsAny<StateChildCommand>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Child threw"));

        SetupParentHandler(async ct =>
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => _stateChildPipeline.HandleAsync(new StateChildCommand(), ct));

            return new Success();
        });

        // Act
        IResult result = await CreateParentPipeline().HandleAsync(new ParentCommand(), CancellationToken.None);

        // Assert
        result.ShouldBeInternalError(DoomedError);

        Assert.Empty(_events);
    }

    [Fact]
    public async Task HandleAsync_WhenParentReturnsTheChildFailure_ReturnsTheChildFailure()
    {
        // Arrange
        SetupTransaction<IResult>();
        SetupTransactedChild(new Conflict("Child failed"));
        SetupParentHandler(ct => _transactedChildPipeline.HandleAsync(new TransactedChildCommand(), ct));

        // Act
        IResult result = await CreateParentPipeline().HandleAsync(new ParentCommand(), CancellationToken.None);

        // Assert
        result.ShouldBeConflict("Child failed");

        Assert.Empty(_events);
    }

    [Fact]
    public async Task HandleAsync_WhenChildrenSucceed_SavesAndReturnsTheParentResult()
    {
        // Arrange
        SetupTransaction<IResult>();
        SetupStateChild(new Success());
        SetupTransactedChild(new Success());
        SetupParentHandler(async ct =>
        {
            (await _stateChildPipeline.HandleAsync(new StateChildCommand(), ct)).ShouldBeSuccess();
            (await _transactedChildPipeline.HandleAsync(new TransactedChildCommand(), ct)).ShouldBeSuccess();

            return new Success();
        });

        // Act
        IResult result = await CreateParentPipeline().HandleAsync(new ParentCommand(), CancellationToken.None);

        // Assert
        result.ShouldBeSuccess();

        Assert.Equal(["save", "save", "save"], _events);
    }

    [Fact]
    public async Task HandleAsync_WhenExecutionStrategyRetriesAfterChildFailure_StartsTheRetryUndoomed()
    {
        // Arrange
        int attempts = 0;

        SetupTransaction<IResult>(attempts: 2);
        SetupParentHandler(async ct =>
        {
            bool firstAttempt = ++attempts == 1;

            SetupStateChild(firstAttempt ? new Conflict("Child failed") : new Success());

            await _stateChildPipeline.HandleAsync(new StateChildCommand(), ct);

            return firstAttempt ? throw new TimeoutException() : new Success();
        });

        // Act
        IResult result = await CreateParentPipeline().HandleAsync(new ParentCommand(), CancellationToken.None);

        // Assert
        result.ShouldBeSuccess();

        Assert.Equal(2, attempts);
    }

    [Fact]
    public async Task HandleAsync_WhenParentWithResultCarriesOnAfterChildFailure_ReturnsTypedInternalError()
    {
        // Arrange
        SetupTransaction<IResult<int>>();
        SetupStateChild(new Conflict("Child failed"));

        _parentWithResultHandlerMock
            .Setup(x => x.HandleAsync(It.IsAny<ParentCommandWithResult>(), It.IsAny<CancellationToken>()))
            .Returns(async (ParentCommandWithResult _, CancellationToken ct) =>
            {
                await _stateChildPipeline.HandleAsync(new StateChildCommand(), ct);

                return new Success<int>(1);
            });

        var pipeline = new TransactedStateCommandDecorator<ParentCommandWithResult, int>(
            _parentWithResultHandlerMock.Object,
            _transactionUnitMock.Object,
            NullLogger<ParentCommandWithResult>.Instance,
            _postCommitScope,
            []);

        // Act
        IResult<int> result = await pipeline.HandleAsync(new ParentCommandWithResult(), CancellationToken.None);

        // Assert
        Assert.IsType<InternalError<int>>(result);

        result.ShouldBeInternalError(DoomedError);

        Assert.Empty(_events);
    }
}
