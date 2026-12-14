using System.Text.Json;
using System.Text.Json.Serialization;
using DannyGoodacre.Results;

namespace DannyGoodacre.Results.AotSmokeTest;

public static class Program
{
    private static readonly List<string> Failures = [];

    public static async Task<int> Main()
    {
        IResult success = new Success();
        IResult<int> typedSuccess = new Success<int>(42);

        Check(success.IsSuccess, "Success.IsSuccess");
        Check(typedSuccess is Success<int> { Value: 42 }, "Success<int> keeps its value");

        var state = new ValidationState();
        state.AddError("Name", new ValidationError("Name is required.", "Required"));

        IResult[] failed =
        [
            new Canceled(),
            new Conflict("conflict"),
            new DomainError("domain"),
            new InternalError(new Error(new InvalidOperationException("boom"))),
            new Invalid(state),
            new NotFound(),
        ];

        foreach (IResult result in failed)
        {
            Check(result.IsFailure, $"{result.GetType().Name}.IsFailure");

            IResult<int> mapped = result.MapFailure<int>();

            Check(mapped.IsFailure, $"{result.GetType().Name} maps to a failure");
            Check(mapped.GetType().BaseType == result.GetType(), $"{result.GetType().Name} maps to its generic form");
        }

        Check(failed[3].MapFailure<int>() is InternalError { Error.Code: "InvalidOperationException" }, "Error code from exception type");
        Check(failed[4].MapFailure<int>() is Invalid { ValidationState.HasErrors: true }, "Invalid keeps its validation state");

        Check(new Success<int>(2).TryGetValue(out var tryValue, out IResult<string>? _) && tryValue == 2, "TryGetValue gets the value of a success");
        Check(!new NotFound<int>().TryGetValue(out _, out IResult<string>? tryFailure) && tryFailure is NotFound<string>, "TryGetValue maps a failure");

        Check(new Success<int>(2).Map(v => v + 1) is Success<int>(3), "Map runs on success");
        Check(new Success<int>(2).Bind(v => new Success<string>($"#{v}")) is Success<string>("#2"), "Bind runs on success");
        Check(((IResult<object>)new Success<string>("a")).Map(v => $"#{v}") is Success<string>("#a"), "Map runs on an upcast success");
        Check(new NotFound<int>().Bind(v => new Success<int>(v)) is NotFound<int>, "Bind keeps a failure");

        IResult<string> chained = await Task.FromResult<IResult<int>>(new Success<int>(2))
            .BindAsync(async v => { await Task.Yield(); return Result<string>.Success($"#{v}"); })
            .MapAsync(v => v + "!");
        Check(chained is Success<string>("#2!"), "BindAsync and MapAsync chain on success");
        Check(await Task.FromResult<IResult<int>>(new NotFound<int>()).MapAsync(async v => { await Task.Yield(); return v; }) is NotFound<int>, "MapAsync keeps a failure");

        var tapped = 0;
        IResult<int> ensured = new Success<int>(2).Tap(v => tapped = v).Ensure(v => v > 5, v => new DomainError<int>("small"));
        Check(tapped == 2 && ensured is DomainError<int>, "Tap runs and Ensure fails on success");
        Check(await Task.FromResult<IResult<int>>(new NotFound<int>()).EnsureAsync(async v => { await Task.Yield(); return false; }, v => new DomainError<int>("x")) is NotFound<int>, "EnsureAsync keeps a failure");

        Check(new Success<int>(2).Then(_ => new Conflict("stale")) is Conflict { Message: "stale" }, "Then returns the step result");
        Check(await Task.FromResult<IResult<int>>(new NotFound<int>()).ThenAsync(async _ => { await Task.Yield(); return new Success(); }) is NotFound<int>, "ThenAsync keeps a failure");

        var json = JsonSerializer.Serialize(state, SmokeJsonContext.Default.ValidationState);
        Check(json == """{"Name":[{"Message":"Name is required.","Code":"Required","Arguments":{}}]}""", "ValidationState writes a flat property map");
        Check(state.Equals(JsonSerializer.Deserialize(json, SmokeJsonContext.Default.ValidationState)), "ValidationState round-trips through JSON");

        var invalidJson = JsonSerializer.Serialize(new Invalid<int>(state), SmokeJsonContext.Default.InvalidInt32);
        Check(new Invalid(state).Equals(JsonSerializer.Deserialize(invalidJson, SmokeJsonContext.Default.Invalid)), "Invalid round-trips through JSON");
        Check(new Invalid<int>(state).Equals(JsonSerializer.Deserialize(invalidJson, SmokeJsonContext.Default.InvalidInt32)), "Invalid<T> round-trips through JSON");

        foreach (string failure in Failures)
        {
            Console.Error.WriteLine($"FAIL: {failure}");
        }

        Console.WriteLine(Failures.Count == 0 ? "AOT smoke test passed." : $"{Failures.Count} check(s) failed.");

        return Failures.Count == 0 ? 0 : 1;
    }

    private static void Check(bool condition, string description)
    {
        if (!condition)
        {
            Failures.Add(description);
        }
    }
}

[JsonSerializable(typeof(ValidationState))]
[JsonSerializable(typeof(ValidationError))]
[JsonSerializable(typeof(Invalid))]
[JsonSerializable(typeof(Invalid<int>))]
internal sealed partial class SmokeJsonContext : JsonSerializerContext;

