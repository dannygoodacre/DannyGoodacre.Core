using DannyGoodacre.Results;
using Moq;

namespace DannyGoodacre.Cqrs.Tests.TestContexts;

internal abstract class StateCommandTestContextCore<TCommand, TInnerHandler, TStateUnit>(
    MockBehavior mockBehavior = MockBehavior.Default)
    : TestContext<TCommand>
    where TCommand : class, ICommand
    where TInnerHandler : class
    where TStateUnit : class, IStateUnit
{
    public Mock<TInnerHandler> InnerMock { get; } = new(mockBehavior);

    public Mock<TStateUnit> StateUnitMock { get; } = CreateStateUnitMock(mockBehavior);

    internal PostCommitScope PostCommitScope { get; } = new();

    public void SetupHasActiveTransaction(bool hasActiveTransaction)
        => StateUnitMock
            .Setup(x => x.HasActiveTransaction)
            .Returns(hasActiveTransaction);

    // A strict mock throws for a member with no setup, also for a default interface member.
    private static Mock<TStateUnit> CreateStateUnitMock(MockBehavior mockBehavior)
    {
        var mock = new Mock<TStateUnit>(mockBehavior);

        mock.Setup(x => x.HasActiveTransaction).Returns(false);

        return mock;
    }

    public void SetupSaveChangesAsync(int entriesWritten = 1)
        => StateUnitMock
            .Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(entriesWritten);
}

internal class StateCommandTestContext<TCommand>(MockBehavior mockBehavior = MockBehavior.Default)
    : StateCommandTestContextCore<TCommand, ICommandHandler<TCommand>, IStateUnit>(mockBehavior)
    where TCommand : class, ICommand
{
    public Mock<IPostCommitHook<TCommand>> PostCommitHookMock { get; } = new(mockBehavior);

    public void SetupPostCommitHook(TCommand command, IResult expectedResult)
        => PostCommitHookMock
            .Setup(x => x.AfterCommitAsync(command, expectedResult, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

    public ICommandHandler<TCommand> CreatePipeline(bool includePostCommitHook = false)
        => new StateCommandDecorator<TCommand>(
            InnerMock.Object,
            StateUnitMock.Object,
            Logger,
            PostCommitScope,
            includePostCommitHook ? [PostCommitHookMock.Object] : []);
}

internal class StateCommandTestContext<TCommand, TResult>(MockBehavior mockBehavior = MockBehavior.Default)
    : StateCommandTestContextCore<TCommand, ICommandHandler<TCommand, TResult>, IStateUnit>(mockBehavior)
    where TCommand : class, ICommand<TResult>
    where TResult : notnull
{
    public Mock<IPostCommitHook<TCommand, TResult>> PostCommitHookMock { get; } = new(mockBehavior);

    public void SetupPostCommitHook(TCommand command, IResult<TResult> expectedResult)
        => PostCommitHookMock
            .Setup(x => x.AfterCommitAsync(command, expectedResult, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

    public ICommandHandler<TCommand, TResult> CreatePipeline(bool includePostCommitHook = false)
        => new StateCommandDecorator<TCommand, TResult>(
            InnerMock.Object,
            StateUnitMock.Object,
            Logger,
            PostCommitScope,
            includePostCommitHook ? [PostCommitHookMock.Object] : []);
}
