using System.Diagnostics.CodeAnalysis;

namespace DannyGoodacre.Results.Tests;

// The explicit variable types are the assertions: a wrong overload gives a different return type
// (for example IResult<Task<string>> instead of Task<IResult<string>>), so the test would not compile.
[SuppressMessage("Style", "IDE0008:Use explicit type")]
public sealed class ResultExtensionsOverloadTests
{
    private static readonly IResult<int> Source = new Success<int>(2);

    private static Task<IResult<int>> SourceTask => Task.FromResult(Source);

    private static Task<string> Describe(int value) => Task.FromResult($"#{value}");

    private static IResult<string> DescribeResult(int value) => new Success<string>($"#{value}");

    private static Task<IResult<string>> DescribeResultAsync(int value) => Task.FromResult(DescribeResult(value));

    private static readonly Success<string> Expected = new("#2");

    [Fact]
    public void SyncSource_SyncLambda_ResolvesToMapAndBind()
    {
        IResult<string> mapped = Source.Map(v => $"#{v}");
        IResult<string> bound = Source.Bind(v => new Success<string>($"#{v}"));

        Assert.Equal(Expected, mapped);
        Assert.Equal(Expected, bound);
    }

    [Fact]
    public async Task SyncSource_AsyncLambda_ResolvesToAsyncOverloads()
    {
        Task<IResult<string>> mapped = Source.MapAsync(async v => { await Task.Yield(); return $"#{v}"; });
        Task<IResult<string>> bound = Source.BindAsync(async v => { await Task.Yield(); return DescribeResult(v); });

        Assert.Equal(Expected, await mapped);
        Assert.Equal(Expected, await bound);
    }

    [Fact]
    public async Task TaskSource_SyncLambda_ResolvesToSyncStepOverloads()
    {
        Task<IResult<string>> mapped = SourceTask.MapAsync(v => $"#{v}");
        Task<IResult<string>> bound = SourceTask.BindAsync(v => new Success<string>($"#{v}"));

        Assert.Equal(Expected, await mapped);
        Assert.Equal(Expected, await bound);
    }

    [Fact]
    public async Task TaskSource_AsyncLambda_ResolvesToAsyncStepOverloads()
    {
        // The sync-step overload would infer TOut as Task<string> and return Task<IResult<Task<string>>>.
        Task<IResult<string>> mapped = SourceTask.MapAsync(async v => { await Task.Yield(); return $"#{v}"; });
        Task<IResult<string>> bound = SourceTask.BindAsync(async v => { await Task.Yield(); return DescribeResult(v); });

        Assert.Equal(Expected, await mapped);
        Assert.Equal(Expected, await bound);
    }

    [Fact]
    public async Task TaskSource_MethodGroups_ResolveToAsyncStepOverloads()
    {
        Task<IResult<string>> mapped = SourceTask.MapAsync(Describe);
        Task<IResult<string>> bound = SourceTask.BindAsync(DescribeResultAsync);

        Assert.Equal(Expected, await mapped);
        Assert.Equal(Expected, await bound);
    }

    [Fact]
    public async Task TaskSource_TaskReturningLambdaWithoutAsync_ResolvesToAsyncStepOverloads()
    {
        Task<IResult<string>> mapped = SourceTask.MapAsync(v => Describe(v));
        Task<IResult<string>> bound = SourceTask.BindAsync(v => DescribeResultAsync(v));

        Assert.Equal(Expected, await mapped);
        Assert.Equal(Expected, await bound);
    }

    [Fact]
    public async Task Chain_MixesSyncAndAsyncSteps()
    {
        Task<IResult<string>> chained = Source
            .BindAsync(v => DescribeResultAsync(v))
            .MapAsync(s => s + "!")
            .BindAsync(s => new Success<string>(s + "?"));

        Assert.Equal(new Success<string>("#2!?"), await chained);
    }
}
