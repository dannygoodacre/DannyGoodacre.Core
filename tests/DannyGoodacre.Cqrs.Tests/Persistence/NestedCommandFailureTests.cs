using Microsoft.Extensions.Logging.Abstractions;

namespace DannyGoodacre.Cqrs.Tests;

/// <summary>
/// Tests a transacted parent command whose child request fails, with the real decorators in pipeline order.
/// </summary>
public sealed class NestedCommandFailureTests
{
    public sealed class PlainChildCommand : ICommand;

    public sealed class StateChildCommand : IStateCommand;

    public sealed class TransactedChildCommand : ITransactedStateCommand;

    public sealed class ChildQuery : IQuery<int>;

    public sealed class ParentCommand : ITransactedStateCommand;

    public sealed class ParentCommandWithResult : ITransactedStateCommand<int>;

    private static readonly Error DoomedError = new(PostCommitScope.DoomedMessage);

    private readonly List<string> _events = [];

    private readonly PostCommitScope _postCommitScope = new();

    private readonly Mock<ITransactionUnit> _transactionUnitMock = new(MockBehavior.Strict);

    private readonly Mock<ICommandHandler<PlainChildCommand>> _plainChildHandlerMock = new(MockBehavior.Strict);

    private readonly Mock<ICommandHandler<StateChildCommand>> _stateChildHandlerMock = new(MockBehavior.Strict);

    private readonly Mock<ICommandHandler<TransactedChildCommand>> _transactedChildHandlerMock = new(MockBehavior.Strict);

    private readonly Mock<IQueryHandler<ChildQuery, int>> _childQueryHandlerMock = new(MockBehavior.Strict);

    private readonly Mock<IValidator<StateChildCommand>> _stateChildValidatorMock = new(MockBehavior.Strict);

    private readonly Mock<ICommandHandler<ParentCommand>> _parentHandlerMock = new(MockBehavior.Strict);

    private readonly Mock<ICommandHandler<ParentCommandWithResult, int>> _parentWithResultHandlerMock = new(MockBehavior.Strict);

    private readonly ICommandHandler<PlainChildCommand> _plainChildPipeline;

    private readonly ICommandHandler<StateChildCommand> _stateChildPipeline;

    private readonly ICommandHandler<TransactedChildCommand> _transactedChildPipeline;

    private readonly IQueryHandler<ChildQuery, int> _childQueryPipeline;

    public NestedCommandFailureTests()
    {
        _transactionUnitMock
            .Setup(x => x.HasActiveTransaction)
            .Returns(false);

        _transactionUnitMock
            .Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Callback(() => _events.Add("save"))
            .ReturnsAsync(1);

        _stateChildValidatorMock
            .Setup(x => x.Validate(It.IsAny<StateChildCommand>(), It.IsAny<ValidationState>()));

        _plainChildPipeline = CreatePipeline(_plainChildHandlerMock.Object);
        _stateChildPipeline = CreatePipeline(_stateChildHandlerMock.Object, _stateChildValidatorMock.Object);
        _transactedChildPipeline = CreatePipeline(_transactedChildHandlerMock.Object);
        _childQueryPipeline = new QueryLoggingDecorator<ChildQuery, int>(
            _childQueryHandlerMock.Object,
            NullLogger<ChildQuery>.Instance);
    }

    private ICommandHandler<TCommand> CreatePipeline<TCommand>(
        ICommandHandler<TCommand> handler,
        params IValidator<TCommand>[] validators)
        where TCommand : ICommand
    {
        var logger = NullLogger<TCommand>.Instance;

        ICommandHandler<TCommand> pipeline = new StateCommandDecorator<TCommand>(handler, _transactionUnitMock.Object, logger, _postCommitScope, []);
        pipeline = new TransactedStateCommandDecorator<TCommand>(pipeline, _transactionUnitMock.Object, logger, _postCommitScope, []);
        pipeline = new CommandValidationDecorator<TCommand>(pipeline, logger, validators);

        return new CommandLoggingDecorator<TCommand>(pipeline, logger, _postCommitScope);
    }

    private ICommandHandler<ParentCommand> CreateParentPipeline() => CreatePipeline(_parentHandlerMock.Object);

    private void SetupParentHandler(Func<CancellationToken, Task<IResult>> handle)
        => _parentHandlerMock
            .Setup(x => x.HandleAsync(It.IsAny<ParentCommand>(), It.IsAny<CancellationToken>()))
            .Returns((ParentCommand _, CancellationToken ct) => handle(ct));

    private void SetupParentCarriesOnAfter(Func<CancellationToken, Task> child)
        => SetupParentHandler(async ct =>
        {
            await child(ct);

            return new Success();
        });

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

    private async Task AssertParentReturnsDoomedErrorWithoutSavingAsync()
    {
        IResult result = await CreateParentPipeline().HandleAsync(new ParentCommand(), CancellationToken.None);

        result.ShouldBeInternalError(DoomedError);

        Assert.Empty(_events);
    }

    [Fact]
    public async Task HandleAsync_WhenTransactedChildFailsAndParentCarriesOn_ReturnsInternalErrorWithoutSaving()
    {
        // Arrange
        SetupTransaction<IResult>();
        SetupTransactedChild(new Conflict("Child failed"));
        SetupParentCarriesOnAfter(ct => _transactedChildPipeline.HandleAsync(new TransactedChildCommand(), ct));

        // Act & Assert
        await AssertParentReturnsDoomedErrorWithoutSavingAsync();
    }

    [Fact]
    public async Task HandleAsync_WhenStateChildFailsAndParentCarriesOn_ReturnsInternalErrorWithoutSaving()
    {
        // Arrange
        SetupTransaction<IResult>();
        SetupStateChild(new Conflict("Child failed"));
        SetupParentCarriesOnAfter(ct => _stateChildPipeline.HandleAsync(new StateChildCommand(), ct));

        // Act & Assert
        await AssertParentReturnsDoomedErrorWithoutSavingAsync();
    }

    [Fact]
    public async Task HandleAsync_WhenPlainChildFailsAndParentCarriesOn_ReturnsInternalErrorWithoutSaving()
    {
        // Arrange
        SetupTransaction<IResult>();

        _plainChildHandlerMock
            .Setup(x => x.HandleAsync(It.IsAny<PlainChildCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DomainError("Child failed"));

        SetupParentCarriesOnAfter(ct => _plainChildPipeline.HandleAsync(new PlainChildCommand(), ct));

        // Act & Assert
        await AssertParentReturnsDoomedErrorWithoutSavingAsync();
    }

    [Fact]
    public async Task HandleAsync_WhenChildFailsValidationAndParentCarriesOn_ReturnsInternalErrorWithoutSaving()
    {
        // Arrange
        SetupTransaction<IResult>();

        _stateChildValidatorMock
            .Setup(x => x.Validate(It.IsAny<StateChildCommand>(), It.IsAny<ValidationState>()))
            .Callback((StateChildCommand _, ValidationState state) => state.AddError("Name", new ValidationError("Name is required.", "Required")));

        SetupParentCarriesOnAfter(ct => _stateChildPipeline.HandleAsync(new StateChildCommand(), ct));

        // Act & Assert
        await AssertParentReturnsDoomedErrorWithoutSavingAsync();
    }

    [Fact]
    public async Task HandleAsync_WhenChildThrowsAndParentCarriesOn_ReturnsInternalErrorWithoutSaving()
    {
        // Arrange
        SetupTransaction<IResult>();

        _stateChildHandlerMock
            .Setup(x => x.HandleAsync(It.IsAny<StateChildCommand>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Child threw"));

        SetupParentCarriesOnAfter(ct => _stateChildPipeline.HandleAsync(new StateChildCommand(), ct));

        // Act & Assert
        await AssertParentReturnsDoomedErrorWithoutSavingAsync();
    }

    [Fact]
    public async Task HandleAsync_WhenChildIsCanceledAndParentCarriesOn_ReturnsInternalErrorWithoutSaving()
    {
        // Arrange
        using var childCancellation = new CancellationTokenSource();

        await childCancellation.CancelAsync();

        SetupTransaction<IResult>();
        SetupParentCarriesOnAfter(async _ =>
            (await _stateChildPipeline.HandleAsync(new StateChildCommand(), childCancellation.Token)).ShouldBeCanceled());

        // Act & Assert
        await AssertParentReturnsDoomedErrorWithoutSavingAsync();
    }

    [Fact]
    public async Task HandleAsync_WhenChildQueryFailsAndParentCarriesOn_SavesAndReturnsTheParentResult()
    {
        // Arrange
        SetupTransaction<IResult>();

        _childQueryHandlerMock
            .Setup(x => x.HandleAsync(It.IsAny<ChildQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new NotFound<int>());

        SetupParentCarriesOnAfter(ct => _childQueryPipeline.HandleAsync(new ChildQuery(), ct));

        // Act
        IResult result = await CreateParentPipeline().HandleAsync(new ParentCommand(), CancellationToken.None);

        // Assert
        result.ShouldBeSuccess();

        Assert.Equal(["save"], _events);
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
    public async Task HandleAsync_WhenOutermostCommandFails_LeavesNoTransactionDoomed()
    {
        // Arrange
        SetupTransaction<IResult>();
        SetupParentHandler(_ => Task.FromResult<IResult>(new Conflict("Parent failed")));

        // Act
        IResult result = await CreateParentPipeline().HandleAsync(new ParentCommand(), CancellationToken.None);

        // Assert
        result.ShouldBeConflict("Parent failed");

        Assert.False(_postCommitScope.IsInTransaction);
        Assert.False(_postCommitScope.IsDoomed);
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
