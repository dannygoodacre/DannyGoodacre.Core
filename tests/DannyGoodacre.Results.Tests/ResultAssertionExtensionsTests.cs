using Xunit.Sdk;

namespace DannyGoodacre.Results.Tests;

public sealed class ResultAssertionExtensionsTests
{
    public static TheoryData<IResult<int>> Failures =>
    [
        new Canceled<int>(),
        new Conflict<int>("conflict"),
        new DomainError<int>("rule"),
        new InternalError<int>(new Error("fault")),
        new Invalid<int>(new ValidationState()),
        new NotFound<int>()
    ];

    [Fact]
    public void ShouldBeSuccess_WhenSuccessIsUpcast_ReturnsValue()
    {
        // Arrange
        IResult<object> upcast = new Success<string>("value");

        // Act
        object value = upcast.ShouldBeSuccess();

        // Assert
        Assert.Equal("value", value);
    }

    [Fact]
    public void ShouldBeSuccess_WhenSuccessIsUpcastAndValueDiffers_Fails()
    {
        // Arrange
        IResult<object> upcast = new Success<string>("value");

        // Act & Assert
        upcast.ShouldBeSuccess("value");
        Assert.Throws<EqualException>(() => upcast.ShouldBeSuccess("other"));
    }

    [Theory]
    [MemberData(nameof(Failures))]
    public void ShouldBeSuccess_WhenFailure_Fails(IResult<int> failure)
        => Assert.Throws<FailException>(() => failure.ShouldBeSuccess());

    [Fact]
    public void ShouldBeSuccess_WhenNull_Fails()
    {
        // Arrange
        IResult<int> result = null!;

        // Act & Assert
        var exception = Assert.Throws<FailException>(() => result.ShouldBeSuccess());
        Assert.Equal("Expected Success, but got null", exception.Message);
    }

    [Fact]
    public void ShouldBeSuccess_NonGeneric_WhenNull_Fails()
    {
        // Arrange
        IResult result = null!;

        // Act & Assert
        var exception = Assert.Throws<FailException>(() => result.ShouldBeSuccess());
        Assert.Equal("Expected Success, but got null", exception.Message);
    }

    [Fact]
    public void ShouldBeSuccess_WhenInternalErrorWrapsAnException_DoesNotRepeatIt()
    {
        // Arrange
        IResult<int> result = new InternalError<int>(new InvalidOperationException("boom"));

        // Act & Assert
        var exception = Assert.Throws<FailException>(() => result.ShouldBeSuccess());
        Assert.Equal("Expected Success, but got InternalError: [InvalidOperationException] boom", exception.Message);
    }

    [Fact]
    public void ShouldBeSuccess_WhenInternalErrorHasCustomCode_ShowsTheException()
    {
        // Arrange
        IResult<int> result = new InternalError<int>(new Error(new InvalidOperationException("boom"), "GATEWAY"));

        // Act & Assert
        var exception = Assert.Throws<FailException>(() => result.ShouldBeSuccess());
        Assert.Equal(
            "Expected Success, but got InternalError: [GATEWAY] boom (InvalidOperationException: boom)",
            exception.Message);
    }

    [Fact]
    public void ShouldBeSuccess_WhenInternalErrorHasCustomMessage_ShowsTheException()
    {
        // Arrange
        var error = new Error("Gateway down.", nameof(InvalidOperationException), new InvalidOperationException("boom"));
        IResult<int> result = new InternalError<int>(error);

        // Act & Assert
        var exception = Assert.Throws<FailException>(() => result.ShouldBeSuccess());
        Assert.Equal(
            "Expected Success, but got InternalError: [InvalidOperationException] Gateway down. (InvalidOperationException: boom)",
            exception.Message);
    }

    [Fact]
    public void ShouldBeSuccess_NonGeneric_WhenInvalid_ShowsTheErrors()
    {
        // Arrange
        var state = new ValidationState();
        state.AddError("Name", new ValidationError("Name is required.", "Required"));
        state.AddError("Email", new ValidationError("Email is invalid.", "Email"));
        IResult result = new Invalid(state);

        // Act & Assert
        var exception = Assert.Throws<FailException>(() => result.ShouldBeSuccess());
        Assert.Equal(
            "Expected Success, but got Invalid: Name [Required \"Name is required.\"]; Email [Email \"Email is invalid.\"]",
            exception.Message);
    }

    public static TheoryData<Action<IResult>, string> FailedAssertions => new()
    {
        { r => r.ShouldBeCanceled(), "Canceled" },
        { r => r.ShouldBeDomainError(), "DomainError" },
        { r => r.ShouldBeInternalError(), "InternalError" },
        { r => r.ShouldBeInvalid(), "Invalid" },
        { r => r.ShouldBeNotFound(), "NotFound" },
    };

    [Theory]
    [MemberData(nameof(FailedAssertions))]
    public void ShouldBe_WhenOutcomeDiffers_DescribesTheActualResult(Action<IResult> assertion, string expectedOutcome)
    {
        // Arrange
        IResult result = new Conflict<int>("Taken.");

        // Act & Assert
        var exception = Assert.Throws<FailException>(() => assertion(result));
        Assert.Equal($"Expected {expectedOutcome}, but got Conflict: Taken.", exception.Message);
    }

    [Fact]
    public void ShouldBeConflict_WhenOutcomeDiffers_DescribesTheActualResult()
    {
        // Arrange
        IResult result = new DomainError("Closed.");

        // Act & Assert
        var exception = Assert.Throws<FailException>(() => result.ShouldBeConflict());
        Assert.Equal("Expected Conflict, but got DomainError: Closed.", exception.Message);
    }

    [Fact]
    public void ShouldBeInternalError_WhenExceptionIsADifferentInstance_SaysTheyAreNotTheSame()
    {
        // Arrange
        IResult result = new InternalError(new InvalidOperationException("boom"));

        // Act & Assert
        Assert.Throws<SameException>(() => result.ShouldBeInternalError(new InvalidOperationException("boom")));
        Assert.Throws<SameException>(() => result.ShouldBeInternalError(new Error(new InvalidOperationException("boom"))));
    }

    [Fact]
    public void ShouldBeInternalError_WhenErrorIsEqual_Passes()
    {
        // Arrange
        var error = new Error(new InvalidOperationException("boom"));
        IResult result = new InternalError(error);

        // Act & Assert
        result.ShouldBeInternalError(error);
        result.ShouldBeInternalError(error.Exception!);
    }
}
