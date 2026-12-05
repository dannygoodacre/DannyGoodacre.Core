using DannyGoodacre.Results;

namespace DannyGoodacre.Results.AotSmokeTest;

public static class Program
{
    private static readonly List<string> Failures = [];

    public static int Main()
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
