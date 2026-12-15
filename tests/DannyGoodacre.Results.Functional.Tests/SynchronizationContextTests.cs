namespace DannyGoodacre.Results.Functional.Tests;

// The tests block on purpose: that is the caller the library must not deadlock.
#pragma warning disable xUnit1031, xUnit1051
public sealed class SynchronizationContextTests
{
    private sealed class NeverRunsContext : SynchronizationContext
    {
        public int Posts { get; private set; }

        public override void Post(SendOrPostCallback d, object? state) => Posts++;
    }

    private static async Task<int> DelayThenAsync(int value)
    {
        await Task.Delay(1).ConfigureAwait(false);

        return value;
    }

    private static async Task<IResult<int>> DelayThenSuccessAsync(int value)
        => new Success<int>(await DelayThenAsync(value).ConfigureAwait(false));

    [Fact]
    public void AsyncChain_WhenCallerBlocksOnContextThatNeverRuns_Completes()
    {
        var context = new NeverRunsContext();
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(context);

        try
        {
            Task<IResult<int>> chain = DelayThenSuccessAsync(1)
                .MapAsync(DelayThenAsync)
                .BindAsync(DelayThenSuccessAsync)
                .TapAsync(async _ => await Task.Delay(1).ConfigureAwait(false))
                .EnsureAsync(_ => Task.FromResult(true), _ => new Success<int>(0));

            Assert.True(chain.Wait(TimeSpan.FromSeconds(10)), "The chain did not complete; a continuation was posted to the caller's context.");
            Assert.Equal(0, context.Posts);
            chain.Result.ShouldBeSuccess(1);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }
}
