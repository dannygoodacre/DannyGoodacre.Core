using Microsoft.Extensions.Logging.Abstractions;

namespace DannyGoodacre.Cqrs.Tests;

/// <summary>
/// Tests a transacted parent command that calls a child command, with the real decorators.
/// </summary>
public sealed class PostCommitHookTests
{
    public sealed class ChildCommand : IStateCommand;

    public sealed class TransactedChildCommand : ITransactedStateCommand;

    public sealed class TransactedChildCommandWithResult : ITransactedStateCommand<int>;

    public sealed class ParentCommand : ITransactedStateCommand;

    public sealed class ParentCommandWithResult : ITransactedStateCommand<int>;

    private readonly List<string> _events = [];

    private readonly PostCommitScope _postCommitScope = new();

    private bool _hasActiveTransaction;

    private readonly Mock<ITransactionUnit> _transactionUnitMock = new(MockBehavior.Strict);

    private readonly Mock<ICommandHandler<ChildCommand>> _childHandlerMock = new(MockBehavior.Strict);

    private readonly Mock<ICommandHandler<ParentCommand>> _parentHandlerMock = new(MockBehavior.Strict);

    private readonly Mock<IPostCommitHook<ChildCommand>> _childHookMock = new(MockBehavior.Strict);

    private readonly Mock<IPostCommitHook<ParentCommand>> _parentHookMock = new(MockBehavior.Strict);

    public PostCommitHookTests()
    {
        _transactionUnitMock
            .Setup(x => x.HasActiveTransaction)
            .Returns(() => _hasActiveTransaction);

        _transactionUnitMock
            .Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Callback(() => _events.Add("save"))
            .ReturnsAsync(1);

        _childHandlerMock
            .Setup(x => x.HandleAsync(It.IsAny<ChildCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Success());

        _childHookMock
            .Setup(x => x.AfterCommitAsync(It.IsAny<ChildCommand>(), It.IsAny<IResult>(), It.IsAny<CancellationToken>()))
            .Callback(() => _events.Add("child hook"))
            .Returns(Task.CompletedTask);

        _parentHookMock
            .Setup(x => x.AfterCommitAsync(It.IsAny<ParentCommand>(), It.IsAny<IResult>(), It.IsAny<CancellationToken>()))
            .Callback(() => _events.Add("parent hook"))
            .Returns(Task.CompletedTask);
    }

    private ICommandHandler<ChildCommand> CreateChildPipeline(params IPostCommitHook<ChildCommand>[] hooks)
        => new StateCommandDecorator<ChildCommand>(
            _childHandlerMock.Object,
            _transactionUnitMock.Object,
            NullLogger<ChildCommand>.Instance,
            _postCommitScope,
            hooks);

    private ICommandHandler<ParentCommand> CreateParentPipeline()
        => new TransactedStateCommandDecorator<ParentCommand>(
            _parentHandlerMock.Object,
            _transactionUnitMock.Object,
            NullLogger<ParentCommand>.Instance,
            _postCommitScope,
            [_parentHookMock.Object]);

    private void SetupParentHandler(IResult parentResult)
    {
        ICommandHandler<ChildCommand> childPipeline = CreateChildPipeline(_childHookMock.Object);

        _parentHandlerMock
            .Setup(x => x.HandleAsync(It.IsAny<ParentCommand>(), It.IsAny<CancellationToken>()))
            .Returns(async (ParentCommand _, CancellationToken ct) =>
            {
                (await childPipeline.HandleAsync(new ChildCommand(), ct)).ShouldBeSuccess();

                return parentResult;
            });
    }

    private void SetupParentOfTransactedChild(Func<IResult> completeParent)
    {
        var childHandlerMock = new Mock<ICommandHandler<TransactedChildCommand>>(MockBehavior.Strict);

        childHandlerMock
            .Setup(x => x.HandleAsync(It.IsAny<TransactedChildCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Success());

        var childHookMock = new Mock<IPostCommitHook<TransactedChildCommand>>(MockBehavior.Strict);

        childHookMock
            .Setup(x => x.AfterCommitAsync(It.IsAny<TransactedChildCommand>(), It.IsAny<IResult>(), It.IsAny<CancellationToken>()))
            .Callback(() => _events.Add("child hook"))
            .Returns(Task.CompletedTask);

        var childPipeline = new TransactedStateCommandDecorator<TransactedChildCommand>(
            childHandlerMock.Object,
            _transactionUnitMock.Object,
            NullLogger<TransactedChildCommand>.Instance,
            _postCommitScope,
            [childHookMock.Object]);

        _parentHandlerMock
            .Setup(x => x.HandleAsync(It.IsAny<ParentCommand>(), It.IsAny<CancellationToken>()))
            .Returns(async (ParentCommand _, CancellationToken ct) =>
            {
                (await childPipeline.HandleAsync(new TransactedChildCommand(), ct)).ShouldBeSuccess();

                return completeParent();
            });
    }

    // Like DbContextUnit, a nested call joins the active transaction, so only the outermost call commits or rolls back.
    private void SetupTransaction<TResultWrapper>(int attempts = 1)
        where TResultWrapper : IResult
        => _transactionUnitMock
            .Setup(x => x.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<TResultWrapper>>>(), It.IsAny<CancellationToken>()))
            .Returns(async (Func<CancellationToken, Task<TResultWrapper>> operation, CancellationToken ct) =>
            {
                if (_hasActiveTransaction)
                {
                    return await operation(ct);
                }

                _hasActiveTransaction = true;

                bool committed = false;

                try
                {
                    TResultWrapper result = await operation(ct);

                    // More than one attempt simulates an execution strategy retry.
                    for (int attempt = 1; attempt < attempts; attempt++)
                    {
                        result = await operation(ct);
                    }

                    committed = result.IsSuccess;

                    return result;
                }
                finally
                {
                    _hasActiveTransaction = false;
                    _events.Add(committed ? "commit" : "rollback");
                }
            });

    [Fact]
    public async Task HandleAsync_WhenChildCommandSucceedsInsideTransaction_RunsChildHookAfterTheOuterCommit()
    {
        // Arrange
        SetupParentHandler(new Success());
        SetupTransaction<IResult>();

        // Act
        IResult result = await CreateParentPipeline().HandleAsync(new ParentCommand(), CancellationToken.None);

        // Assert
        result.ShouldBeSuccess();

        Assert.Equal(["save", "save", "commit", "child hook", "parent hook"], _events);
    }

    [Fact]
    public async Task HandleAsync_WhenTransactionRollsBackAfterChildSave_DoesNotRunChildHook()
    {
        // Arrange
        SetupParentHandler(new DomainError("A later step failed."));
        SetupTransaction<IResult>();

        // Act
        IResult result = await CreateParentPipeline().HandleAsync(new ParentCommand(), CancellationToken.None);

        // Assert
        result.ShouldBeDomainError("A later step failed.");

        Assert.Equal(["save", "rollback"], _events);
    }

    [Fact]
    public async Task HandleAsync_WhenTransactedChildSucceeds_RunsChildHookAfterTheOuterCommitAndBeforeParentHook()
    {
        // Arrange
        SetupParentOfTransactedChild(() => new Success());
        SetupTransaction<IResult>();

        // Act
        IResult result = await CreateParentPipeline().HandleAsync(new ParentCommand(), CancellationToken.None);

        // Assert
        result.ShouldBeSuccess();

        Assert.Equal(["save", "save", "commit", "child hook", "parent hook"], _events);
    }

    [Fact]
    public async Task HandleAsync_WhenTransactionRollsBackAfterTransactedChild_DoesNotRunChildHook()
    {
        // Arrange
        SetupParentOfTransactedChild(() => new DomainError("A later step failed."));
        SetupTransaction<IResult>();

        // Act
        IResult result = await CreateParentPipeline().HandleAsync(new ParentCommand(), CancellationToken.None);

        // Assert
        result.ShouldBeDomainError("A later step failed.");

        Assert.Equal(["save", "rollback"], _events);
    }

    [Fact]
    public async Task HandleAsync_WhenParentThrowsAfterChildSave_ReturnsInternalErrorAndDiscardsChildHook()
    {
        // Arrange
        SetupParentOfTransactedChild(() => throw new InvalidOperationException("A later step threw."));
        SetupTransaction<IResult>();

        // Act
        IResult result = await CreateParentPipeline().HandleAsync(new ParentCommand(), CancellationToken.None);

        // Assert
        Assert.Equal("A later step threw.", result.ShouldBeInternalError().Message);

        Assert.Equal(["save", "rollback"], _events);
        Assert.False(_postCommitScope.IsInTransaction);
    }

    [Fact]
    public async Task HandleAsync_WhenTransactedChildWithResultSucceeds_RunsChildHookAfterTheOuterCommitAndBeforeParentHook()
    {
        // Arrange
        var childHandlerMock = new Mock<ICommandHandler<TransactedChildCommandWithResult, int>>(MockBehavior.Strict);

        childHandlerMock
            .Setup(x => x.HandleAsync(It.IsAny<TransactedChildCommandWithResult>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Success<int>(1));

        var childHookMock = new Mock<IPostCommitHook<TransactedChildCommandWithResult, int>>(MockBehavior.Strict);

        childHookMock
            .Setup(x => x.AfterCommitAsync(It.IsAny<TransactedChildCommandWithResult>(), It.IsAny<IResult<int>>(), It.IsAny<CancellationToken>()))
            .Callback(() => _events.Add("child hook"))
            .Returns(Task.CompletedTask);

        var childPipeline = new TransactedStateCommandDecorator<TransactedChildCommandWithResult, int>(
            childHandlerMock.Object,
            _transactionUnitMock.Object,
            NullLogger<TransactedChildCommandWithResult>.Instance,
            _postCommitScope,
            [childHookMock.Object]);

        var parentHandlerMock = new Mock<ICommandHandler<ParentCommandWithResult, int>>(MockBehavior.Strict);

        parentHandlerMock
            .Setup(x => x.HandleAsync(It.IsAny<ParentCommandWithResult>(), It.IsAny<CancellationToken>()))
            .Returns(async (ParentCommandWithResult _, CancellationToken ct) =>
            {
                (await childPipeline.HandleAsync(new TransactedChildCommandWithResult(), ct)).ShouldBeSuccess(1);

                return new Success<int>(2);
            });

        var parentHookMock = new Mock<IPostCommitHook<ParentCommandWithResult, int>>(MockBehavior.Strict);

        parentHookMock
            .Setup(x => x.AfterCommitAsync(It.IsAny<ParentCommandWithResult>(), It.IsAny<IResult<int>>(), It.IsAny<CancellationToken>()))
            .Callback(() => _events.Add("parent hook"))
            .Returns(Task.CompletedTask);

        var parentPipeline = new TransactedStateCommandDecorator<ParentCommandWithResult, int>(
            parentHandlerMock.Object,
            _transactionUnitMock.Object,
            NullLogger<ParentCommandWithResult>.Instance,
            _postCommitScope,
            [parentHookMock.Object]);

        SetupTransaction<IResult<int>>();

        // Act
        IResult<int> result = await parentPipeline.HandleAsync(new ParentCommandWithResult(), CancellationToken.None);

        // Assert
        result.ShouldBeSuccess(2);

        Assert.Equal(["save", "save", "commit", "child hook", "parent hook"], _events);
    }

    [Fact]
    public async Task HandleAsync_WhenExecutionStrategyRetries_RunsChildHookOneTime()
    {
        // Arrange
        SetupParentHandler(new Success());
        SetupTransaction<IResult>(attempts: 2);

        // Act
        IResult result = await CreateParentPipeline().HandleAsync(new ParentCommand(), CancellationToken.None);

        // Assert
        result.ShouldBeSuccess();

        Assert.Single(_events, e => e == "child hook");
        Assert.Single(_events, e => e == "parent hook");
    }

    [Fact]
    public async Task HandleAsync_WhenStateCommandRunsWithoutTransaction_RunsHookAfterTheSave()
    {
        // Act
        IResult result = await CreateChildPipeline(_childHookMock.Object).HandleAsync(new ChildCommand(), CancellationToken.None);

        // Assert
        result.ShouldBeSuccess();

        Assert.Equal(["save", "child hook"], _events);
    }

    [Fact]
    public async Task HandleAsync_WhenOneOfManyHooksThrows_RunsTheOtherHooksAndReturnsOriginalResult()
    {
        // Arrange
        var failingHookMock = new Mock<IPostCommitHook<ChildCommand>>(MockBehavior.Strict);

        failingHookMock
            .Setup(x => x.AfterCommitAsync(It.IsAny<ChildCommand>(), It.IsAny<IResult>(), It.IsAny<CancellationToken>()))
            .Callback(() => _events.Add("failing hook"))
            .ThrowsAsync(new InvalidOperationException("The email server is not available."));

        ICommandHandler<ChildCommand> pipeline = CreateChildPipeline(failingHookMock.Object, _childHookMock.Object);

        // Act
        IResult result = await pipeline.HandleAsync(new ChildCommand(), CancellationToken.None);

        // Assert
        result.ShouldBeSuccess();

        Assert.Equal(["save", "failing hook", "child hook"], _events);
    }
}
