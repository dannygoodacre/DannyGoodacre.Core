namespace DannyGoodacre.Results.Functional.Tests;

// The explicit variable types are the assertions: a wrong overload gives a different return type.
public sealed class ResultExtensionsThenTests
{
    private static readonly IResult<int> Two = new Success<int>(2);

    private static IResult Save(int _) => new Success();

    private static Task<IResult> SaveAsync(int _) => Task.FromResult<IResult>(new Success());

    private static Task<IResult> FailAsync(int _) => Task.FromResult<IResult>(new Conflict("stale"));

    [Fact]
    public void Then_WhenSuccess_ReturnsStepResult()
    {
        IResult result = Two.Then(Save);

        Assert.Equal(new Success(), result);
    }

    [Fact]
    public void Then_WhenSuccessAndStepFails_ReturnsStepFailure()
    {
        IResult result = Two.Then(_ => new Conflict("stale"));

        Assert.Equal(new Conflict("stale"), result);
    }

    [Theory]
    [MemberData(nameof(ResultExtensionsTests.Failures), MemberType = typeof(ResultExtensionsTests))]
    public async Task Then_WhenFailure_ReturnsSameFailureAndSkipsStep(IResult<int> failure)
    {
        var calls = 0;
        var source = Task.FromResult(failure);

        var results = new[]
        {
            failure.Then(_ => { calls++; return new Success(); }),
            await failure.ThenAsync(async _ => { calls++; await Task.Yield(); return new Success(); }),
            await source.ThenAsync(_ => { calls++; return new Success(); }),
            await source.ThenAsync(async _ => { calls++; await Task.Yield(); return new Success(); })
        };

        Assert.Equal(0, calls);
        Assert.All(results, result => Assert.Same(failure, result));
    }

    [Fact]
    public async Task ThenAsync_ResolvesEveryOverloadFromTheLambda()
    {
        var source = Task.FromResult(Two);

        Task<IResult> syncSourceAsyncStep = Two.ThenAsync(async _ => { await Task.Yield(); return new Success(); });
        Task<IResult> taskSourceSyncStep = source.ThenAsync(_ => new Success());
        Task<IResult> taskSourceAsyncStep = source.ThenAsync(async _ => { await Task.Yield(); return new Success(); });
        Task<IResult> methodGroup = source.ThenAsync(SaveAsync);
        Task<IResult> failingMethodGroup = source.ThenAsync(FailAsync);

        Assert.Equal(new Success(), await syncSourceAsyncStep);
        Assert.Equal(new Success(), await taskSourceSyncStep);
        Assert.Equal(new Success(), await taskSourceAsyncStep);
        Assert.Equal(new Success(), await methodGroup);
        Assert.Equal(new Conflict("stale"), await failingMethodGroup);
    }

    [Fact]
    public async Task Then_WhenSuccessIsUpcast_RunsStepForEveryOverload()
    {
        IResult<object> upcast = new Success<string>("value");
        var source = Task.FromResult(upcast);

        var results = new[]
        {
            upcast.Then(_ => new Conflict("stale")),
            await upcast.ThenAsync(async _ => { await Task.Yield(); return new Conflict("stale"); }),
            await source.ThenAsync(_ => new Conflict("stale")),
            await source.ThenAsync(async _ => { await Task.Yield(); return new Conflict("stale"); })
        };

        Assert.All(results, result => Assert.Equal(new Conflict("stale"), result));
    }

    [Fact]
    public void Then_WhenStepTakesBaseType_RunsStep()
    {
        IResult<string> source = new Success<string>("value");
        Func<object, IResult> step = _ => new Conflict("stale");

        IResult result = source.Then(step);

        Assert.Equal(new Conflict("stale"), result);
    }

    [Fact]
    public async Task Chain_MixesBindEnsureAndThen()
    {
        Task<IResult> chained = Two
            .Ensure(v => v > 1, v => new DomainError<int>("small"))
            .BindAsync(async v => { await Task.Yield(); return Result<int>.Success(v + 1); })
            .ThenAsync(SaveAsync);

        Assert.Equal(new Success(), await chained);
    }
}
