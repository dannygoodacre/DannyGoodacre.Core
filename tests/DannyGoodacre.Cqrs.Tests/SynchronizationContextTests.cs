// The tests block on purpose: that is the caller the library must not deadlock.
#pragma warning disable xUnit1031, xUnit1051

namespace DannyGoodacre.Cqrs.Tests;

public sealed class SynchronizationContextTests
{
    private sealed class NeverRunsContext : SynchronizationContext
    {
        public int Posts { get; private set; }

        public override void Post(SendOrPostCallback d, object? state) => Posts++;
    }

    public sealed class Command : ITransactedStateCommand<string>;

    [Fact]
    public void HandleAsync_WhenCallerBlocksOnContextThatNeverRuns_Completes()
    {
        // Arrange
        var command = new Command();
        var result = new Success<string>("Handled");
        var context = new TransactedStateCommandTestContext<Command, string>(MockBehavior.Strict);

        context.SetupExecuteInTransaction();
        context.TransactionUnitMock
            .Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Returns(async () =>
            {
                await Task.Delay(1).ConfigureAwait(false);

                return 1;
            });
        context.InnerMock
            .Setup(x => x.HandleAsync(command, It.IsAny<CancellationToken>()))
            .Returns(async () =>
            {
                await Task.Delay(1).ConfigureAwait(false);

                return (IResult<string>)result;
            });
        context.PostCommitHookMock
            .Setup(x => x.AfterCommitAsync(command, result, It.IsAny<CancellationToken>()))
            .Returns(() => Task.Delay(1));

        var validation = new CommandValidationDecorator<Command, string>(
            context.CreatePipeline(includePostCommitHook: true),
            context.Logger,
            []);

        var pipeline = new CommandLoggingDecorator<Command, string>(validation, context.Logger, context.PostCommitScope);

        var previous = SynchronizationContext.Current;
        var syncContext = new NeverRunsContext();
        SynchronizationContext.SetSynchronizationContext(syncContext);

        try
        {
            // Act
            Task<IResult<string>> handle = pipeline.HandleAsync(command);

            // Assert
            Assert.True(handle.Wait(TimeSpan.FromSeconds(10)), "The pipeline did not complete; a continuation was posted to the caller's context.");
            Assert.Equal(0, syncContext.Posts);
            handle.Result.ShouldBeSuccess("Handled");
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }
}
