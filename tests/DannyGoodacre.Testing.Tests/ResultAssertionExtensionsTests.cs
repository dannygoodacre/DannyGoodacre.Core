using Xunit.Sdk;

namespace DannyGoodacre.Testing.Tests;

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

    public static TheoryData<IResult> Successes =>
    [
        new Success(),
        new Success<int>(1)
    ];

    public static TheoryData<IResult> NonCanceled =>
    [
        new Success(),
        new Conflict("x"),
        new NotFound(),
        new Conflict<int>("x"),
        new NotFound<int>()
    ];

    [Fact]
    public void ShouldBeCanceled_WhenCanceled_Passes()
    {
        // Act & Assert
        new Canceled().ShouldBeCanceled();
        new Canceled<int>().ShouldBeCanceled();
    }

    [Theory]
    [MemberData(nameof(NonCanceled))]
    public void ShouldBeCanceled_WhenOtherOutcome_Fails(IResult result)
        => Assert.Throws<FailException>(() => result.ShouldBeCanceled());

    [Fact]
    public void ShouldBeNotFound_WhenNotFound_Passes()
    {
        // Act & Assert
        new NotFound().ShouldBeNotFound();
        new NotFound<int>().ShouldBeNotFound();
    }

    [Theory]
    [MemberData(nameof(Successes))]
    public void ShouldBeNotFound_WhenOtherOutcome_Fails(IResult result)
        => Assert.Throws<FailException>(() => result.ShouldBeNotFound());

    [Fact]
    public void ShouldBeDomainError_WhenDomainError_ReturnsMessage()
    {
        // Act & Assert
        Assert.Equal("Closed.", new DomainError("Closed.").ShouldBeDomainError());
        Assert.Equal("Closed.", new DomainError<int>("Closed.").ShouldBeDomainError());
    }

    [Fact]
    public void ShouldBeDomainError_WhenMessageDiffers_Fails()
    {
        // Act & Assert
        Assert.Throws<EqualException>(() => new DomainError("Closed.").ShouldBeDomainError("Open."));
        Assert.Throws<EqualException>(() => new DomainError<int>("Closed.").ShouldBeDomainError("Open."));
    }

    [Fact]
    public void ShouldBeDomainError_WhenMessageMatches_Passes()
    {
        // Act & Assert
        new DomainError("Closed.").ShouldBeDomainError("Closed.");
        new DomainError<int>("Closed.").ShouldBeDomainError("Closed.");
    }

    [Theory]
    [MemberData(nameof(Successes))]
    public void ShouldBeDomainError_WhenOtherOutcome_Fails(IResult result)
        => Assert.Throws<FailException>(() => result.ShouldBeDomainError());

    [Fact]
    public void ShouldBeConflict_WhenMessageDiffers_Fails()
    {
        // Act & Assert
        Assert.Throws<EqualException>(() => new Conflict("Taken.").ShouldBeConflict("Free."));
        Assert.Throws<EqualException>(() => new Conflict<int>("Taken.").ShouldBeConflict("Free."));
    }

    [Fact]
    public void ShouldBeConflict_WhenGeneric_ReturnsMessage()
        => Assert.Equal("Taken.", new Conflict<int>("Taken.").ShouldBeConflict());

    [Fact]
    public void ShouldBeInternalError_WhenErrorDiffers_Fails()
    {
        // Arrange
        IResult result = new InternalError(new Error("fault", "A"));

        // Act & Assert
        Assert.Throws<EqualException>(() => result.ShouldBeInternalError(new Error("fault", "B")));
        Assert.Throws<EqualException>(() => result.ShouldBeInternalError(new Error("other", "A")));
    }

    [Fact]
    public void ShouldBeInternalError_WhenExceptionOverloadAndNoException_Fails()
    {
        // Arrange
        IResult result = new InternalError<int>(new Error("fault"));

        // Act & Assert
        Assert.Throws<SameException>(() => result.ShouldBeInternalError(new InvalidOperationException()));
    }

    [Fact]
    public void ShouldBeInternalError_WhenGenericAndErrorMatches_Passes()
    {
        // Arrange
        var error = new Error(new InvalidOperationException("boom"));
        IResult result = new InternalError<int>(error);

        // Act & Assert
        result.ShouldBeInternalError(error);
        result.ShouldBeInternalError(error.Exception!);
    }

    [Fact]
    public void ShouldBeInvalid_WhenInvalid_ReturnsTheState()
    {
        // Arrange
        var state = new ValidationState();
        state.AddError("Name", new ValidationError("Required.", "Required"));

        // Act & Assert
        Assert.Same(state, new Invalid(state).ShouldBeInvalid());
        Assert.Same(state, new Invalid<int>(state).ShouldBeInvalid());
    }

    [Theory]
    [MemberData(nameof(Successes))]
    public void ShouldBeInvalid_WhenOtherOutcome_Fails(IResult result)
        => Assert.Throws<FailException>(() => result.ShouldBeInvalid());

    [Fact]
    public void ShouldBeInvalid_WhenStateMatches_Passes()
    {
        // Arrange
        var state = new ValidationState();
        state.AddError("Name", new ValidationError("Required.", "Required"));
        var expected = new ValidationState();
        expected.AddError("Name", new ValidationError("Required.", "Required"));

        // Act & Assert
        new Invalid(state).ShouldBeInvalid(expected);
        new Invalid<int>(state).ShouldBeInvalid(expected);
    }

    [Fact]
    public void ShouldBeInvalid_WhenStateDiffers_Fails()
    {
        // Arrange
        var state = new ValidationState();
        state.AddError("Name", new ValidationError("Required.", "Required"));
        var expected = new ValidationState();
        expected.AddError("Email", new ValidationError("Required.", "Required"));

        // Act & Assert
        Assert.Throws<FailException>(() => new Invalid(state).ShouldBeInvalid(expected));
        Assert.Throws<FailException>(() => new Invalid<int>(state).ShouldBeInvalid(expected));
    }

    [Fact]
    public void ShouldBeInvalid_WhenOutcomeDiffersAndStateGiven_Fails()
        => Assert.Throws<FailException>(() => new NotFound().ShouldBeInvalid(new ValidationState()));
}
