namespace DannyGoodacre.Results.Functional.Tests;

public sealed class ResultExtensionsTapEnsureTests
{
        private static readonly IResult<int> Two = new Success<int>(2);

    private static IResult<int> TooSmall(int value) => new DomainError<int>($"{value} is too small");

    [Fact]
    public void Tap_WhenSuccess_RunsActionAndReturnsSameResult()
    {
        // Arrange
        var seen = 0;

        // Act
        IResult<int> result = Two.Tap(v => seen = v);

        // Assert
        Assert.Equal(2, seen);
        Assert.Same(Two, result);
    }

    [Theory]
    [MemberData(nameof(ResultExtensionsTests.Failures), MemberType = typeof(ResultExtensionsTests))]
    public async Task Tap_WhenFailure_ReturnsSameFailureAndSkipsAction(IResult<int> failure)
    {
        // Arrange
        var calls = 0;
        var source = Task.FromResult(failure);

        // Act
        var results = new[]
        {
            failure.Tap(_ => calls++),
            await failure.TapAsync(async _ => { calls++; await Task.Yield(); }),
            await source.TapAsync(_ => calls++),
            await source.TapAsync(async _ => { calls++; await Task.Yield(); })
        };

        // Assert
        Assert.Equal(0, calls);
        Assert.All(results, result => Assert.Same(failure, result));
    }

    [Fact]
    public async Task TapAsync_WhenSuccess_RunsAndAwaitsActionForEveryOverload()
    {
        // Arrange
        var seen = new List<int>();
        var source = Task.FromResult(Two);

        // Act
        // An async lambda must bind to Func<T, Task>; bound to Action it would be async void and not awaited.
        Task<IResult<int>> fromSyncSource = Two.TapAsync(async v => { await Task.Delay(10); seen.Add(v); });
        Task<IResult<int>> fromTaskSyncStep = source.TapAsync(v => seen.Add(v));
        Task<IResult<int>> fromTaskAsyncStep = source.TapAsync(async v => { await Task.Delay(10); seen.Add(v); });

        // Assert
        Assert.Same(Two, await fromSyncSource);
        Assert.Same(Two, await fromTaskSyncStep);
        Assert.Same(Two, await fromTaskAsyncStep);
        Assert.Equal([2, 2, 2], seen);
    }

    [Fact]
    public void Ensure_WhenRuleSatisfied_ReturnsSameResult()
    {
        // Act
        IResult<int> result = Two.Ensure(v => v > 1, TooSmall);

        // Assert
        Assert.Same(Two, result);
    }

    [Fact]
    public void Ensure_WhenRuleNotSatisfied_ReturnsOnFailureResult()
    {
        // Act
        IResult<int> result = Two.Ensure(v => v > 5, TooSmall);

        // Assert
        Assert.Equal(new DomainError<int>("2 is too small"), result);
    }

    [Theory]
    [MemberData(nameof(ResultExtensionsTests.Failures), MemberType = typeof(ResultExtensionsTests))]
    public async Task Ensure_WhenFailure_ReturnsSameFailureAndSkipsRule(IResult<int> failure)
    {
        // Arrange
        var calls = 0;
        var source = Task.FromResult(failure);

        // Act
        var results = new[]
        {
            failure.Ensure(_ => { calls++; return false; }, TooSmall),
            await failure.EnsureAsync(async _ => { calls++; await Task.Yield(); return false; }, TooSmall),
            await source.EnsureAsync(_ => { calls++; return false; }, TooSmall),
            await source.EnsureAsync(async _ => { calls++; await Task.Yield(); return false; }, TooSmall)
        };

        // Assert
        Assert.Equal(0, calls);
        Assert.All(results, result => Assert.Same(failure, result));
    }

    [Fact]
    public async Task EnsureAsync_ForEveryOverload_ReturnsFailureWhenRuleNotSatisfiedAndSameResultWhenSatisfied()
    {
        // Arrange
        var source = Task.FromResult(Two);
        var expected = new DomainError<int>("2 is too small");

        // Act
        Task<IResult<int>> syncSourceFails = Two.EnsureAsync(async v => { await Task.Yield(); return v > 5; }, TooSmall);
        Task<IResult<int>> taskSyncStepFails = source.EnsureAsync(v => v > 5, TooSmall);
        Task<IResult<int>> taskAsyncStepFails = source.EnsureAsync(async v => { await Task.Yield(); return v > 5; }, TooSmall);
        Task<IResult<int>> taskAsyncStepPasses = source.EnsureAsync(async v => { await Task.Yield(); return v > 1; }, TooSmall);

        // Assert
        Assert.Equal(expected, await syncSourceFails);
        Assert.Equal(expected, await taskSyncStepFails);
        Assert.Equal(expected, await taskAsyncStepFails);
        Assert.Same(Two, await taskAsyncStepPasses);
    }

    [Fact]
    public async Task Tap_WhenSuccessIsUpcast_RunsActionForEveryOverload()
    {
        // Arrange
        IResult<object> upcast = new Success<string>("value");
        var source = Task.FromResult(upcast);
        var seen = new List<object>();

        // Act
        var results = new[]
        {
            upcast.Tap(v => seen.Add(v)),
            await upcast.TapAsync(async v => { await Task.Yield(); seen.Add(v); }),
            await source.TapAsync(v => seen.Add(v)),
            await source.TapAsync(async v => { await Task.Yield(); seen.Add(v); })
        };

        // Assert
        Assert.Equal(["value", "value", "value", "value"], seen);
        Assert.All(results, result => Assert.Same(upcast, result));
    }

    [Fact]
    public void Tap_WhenActionTakesBaseType_RunsAction()
    {
        // Arrange
        IResult<string> source = new Success<string>("value");
        object? seen = null;
        Action<object> action = v => seen = v;

        // Act
        source.Tap(action);

        // Assert
        Assert.Equal("value", seen);
    }

    [Fact]
    public async Task Ensure_WhenSuccessIsUpcast_ChecksRuleForEveryOverload()
    {
        // Arrange
        IResult<object> upcast = new Success<string>("value");
        var source = Task.FromResult(upcast);
        var expected = new DomainError<object>("rule");

        // Act
        var results = new[]
        {
            upcast.Ensure(_ => false, _ => expected),
            await upcast.EnsureAsync(async _ => { await Task.Yield(); return false; }, _ => expected),
            await source.EnsureAsync(_ => false, _ => expected),
            await source.EnsureAsync(async _ => { await Task.Yield(); return false; }, _ => expected)
        };

        // Assert
        Assert.All(results, result => Assert.Same(expected, result));
    }

    [Fact]
    public void Ensure_WhenRuleTakesBaseType_ChecksRule()
    {
        // Arrange
        IResult<string> source = new Success<string>("value");
        Func<object, bool> rule = _ => false;
        Func<object, IResult<object>> onFailure = _ => new DomainError<object>("rule");

        // Act
        IResult<object> result = source.Ensure(rule, onFailure);

        // Assert
        Assert.Equal(new DomainError<object>("rule"), result);
    }

    [Fact]
    public async Task TapAsync_WhenValueTaskStepIsWrappedInAsyncLambda_AwaitsStep()
    {
        // Arrange
        var gate = new TaskCompletionSource();
        var saved = false;

        async ValueTask SaveAsync(int _)
        {
            await gate.Task;
            saved = true;
        }

        // Act
        Task<IResult<int>> tapped = Task.FromResult(Two).TapAsync(async v => await SaveAsync(v));

        // Assert
        Assert.False(tapped.IsCompleted);
        gate.SetResult();
        Assert.Same(Two, await tapped);
        Assert.True(saved);
    }

    [Fact]
    public async Task Chain_MixesTapEnsureAndMap()
    {
        // Arrange
        var seen = 0;

        // Act
        Task<IResult<string>> chained = Two
            .Ensure(v => v > 1, TooSmall)
            .Tap(v => seen = v)
            .MapAsync(async v => { await Task.Yield(); return $"#{v}"; });

        // Assert
        Assert.Equal(new Success<string>("#2"), await chained);
        Assert.Equal(2, seen);
    }
}
