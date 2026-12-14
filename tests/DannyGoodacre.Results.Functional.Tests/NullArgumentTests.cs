namespace DannyGoodacre.Results.Functional.Tests;

public sealed class NullArgumentTests
{
    private static readonly IResult<int> Success = new Success<int>(1);

    private static readonly IResult<int> Failure = new NotFound<int>();

    private static readonly IResult<int> NullResult = null!;

    private static readonly Task<IResult<int>> NullTask = null!;

    // Each case calls a method with one null argument and names the parameter that must be reported.
    public static TheoryData<string, string, Action> Calls(IResult<int> result)
    {
        Task<IResult<int>> task = Task.FromResult(result);

        return new()
        {
            { "Map result", "result", () => NullResult.Map(value => value) },
            { "Map", "map", () => result.Map((Func<int, int>)null!) },
            { "Bind result", "result", () => NullResult.Bind(value => result) },
            { "Bind", "bind", () => result.Bind((Func<int, IResult<int>>)null!) },
            { "Tap result", "result", () => NullResult.Tap(_ => { }) },
            { "Tap", "action", () => result.Tap(null!) },
            { "Ensure result", "result", () => NullResult.Ensure(_ => true, _ => result) },
            { "Ensure predicate", "predicate", () => result.Ensure(null!, _ => result) },
            { "Ensure onFailure", "onFailure", () => result.Ensure(_ => true, null!) },
            { "Then result", "result", () => NullResult.Then(_ => new Success()) },
            { "Then", "next", () => result.Then(null!) },

            { "MapAsync result", "result", () => NullResult.MapAsync(value => Task.FromResult(value)) },
            { "MapAsync", "map", () => result.MapAsync((Func<int, Task<int>>)null!) },
            { "BindAsync result", "result", () => NullResult.BindAsync(_ => task) },
            { "BindAsync", "bind", () => result.BindAsync((Func<int, Task<IResult<int>>>)null!) },
            { "TapAsync result", "result", () => NullResult.TapAsync(_ => Task.CompletedTask) },
            { "TapAsync", "action", () => result.TapAsync((Func<int, Task>)null!) },
            { "EnsureAsync result", "result", () => NullResult.EnsureAsync(_ => Task.FromResult(true), _ => result) },
            { "EnsureAsync predicate", "predicate", () => result.EnsureAsync((Func<int, Task<bool>>)null!, _ => result) },
            { "EnsureAsync onFailure", "onFailure", () => result.EnsureAsync(_ => Task.FromResult(true), null!) },
            { "ThenAsync result", "result", () => NullResult.ThenAsync(_ => Task.FromResult<IResult>(new Success())) },
            { "ThenAsync", "next", () => result.ThenAsync((Func<int, Task<IResult>>)null!) },

            { "Task MapAsync task", "resultTask", () => NullTask.MapAsync(value => value) },
            { "Task MapAsync", "map", () => task.MapAsync((Func<int, int>)null!) },
            { "Task BindAsync task", "resultTask", () => NullTask.BindAsync(_ => result) },
            { "Task BindAsync", "bind", () => task.BindAsync((Func<int, IResult<int>>)null!) },
            { "Task MapAsync async task", "resultTask", () => NullTask.MapAsync(value => Task.FromResult(value)) },
            { "Task MapAsync async", "map", () => task.MapAsync((Func<int, Task<int>>)null!) },
            { "Task BindAsync async task", "resultTask", () => NullTask.BindAsync(_ => task) },
            { "Task BindAsync async", "bind", () => task.BindAsync((Func<int, Task<IResult<int>>>)null!) },
            { "Task TapAsync task", "resultTask", () => NullTask.TapAsync((Action<int>)(_ => { })) },
            { "Task TapAsync", "action", () => task.TapAsync((Action<int>)null!) },
            { "Task TapAsync async task", "resultTask", () => NullTask.TapAsync(_ => Task.CompletedTask) },
            { "Task TapAsync async", "action", () => task.TapAsync((Func<int, Task>)null!) },
            { "Task EnsureAsync task", "resultTask", () => NullTask.EnsureAsync(_ => true, _ => result) },
            { "Task EnsureAsync predicate", "predicate", () => task.EnsureAsync((Func<int, bool>)null!, _ => result) },
            { "Task EnsureAsync onFailure", "onFailure", () => task.EnsureAsync(_ => true, null!) },
            { "Task EnsureAsync async task", "resultTask", () => NullTask.EnsureAsync(_ => Task.FromResult(true), _ => result) },
            { "Task EnsureAsync async predicate", "predicate", () => task.EnsureAsync((Func<int, Task<bool>>)null!, _ => result) },
            { "Task EnsureAsync async onFailure", "onFailure", () => task.EnsureAsync(_ => Task.FromResult(true), null!) },
            { "Task ThenAsync task", "resultTask", () => NullTask.ThenAsync(_ => new Success()) },
            { "Task ThenAsync", "next", () => task.ThenAsync((Func<int, IResult>)null!) },
            { "Task ThenAsync async task", "resultTask", () => NullTask.ThenAsync(_ => Task.FromResult<IResult>(new Success())) },
            { "Task ThenAsync async", "next", () => task.ThenAsync((Func<int, Task<IResult>>)null!) },
        };
    }

    public static TheoryData<string, string, Action> SuccessCalls => Calls(Success);

    public static TheoryData<string, string, Action> FailureCalls => Calls(Failure);

    [Theory]
    [MemberData(nameof(SuccessCalls))]
    public void Method_WhenArgumentIsNullOnSuccess_ThrowsArgumentNullExceptionAtCall(string method, string parameter, Action call)
        => AssertThrowsAtCall(method, parameter, call);

    [Theory]
    [MemberData(nameof(FailureCalls))]
    public void Method_WhenArgumentIsNullOnFailure_ThrowsArgumentNullExceptionAtCall(string method, string parameter, Action call)
        => AssertThrowsAtCall(method, parameter, call);

    // Assert.Throws on an Action fails if the call returns a faulted task instead of throwing.
    private static void AssertThrowsAtCall(string method, string parameter, Action call)
    {
        var exception = Assert.Throws<ArgumentNullException>(call);
        Assert.True(parameter == exception.ParamName, $"{method}: expected '{parameter}', got '{exception.ParamName}'.");
    }
}
