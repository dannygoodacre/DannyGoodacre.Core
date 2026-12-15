using Xunit.Sdk;

namespace DannyGoodacre.Testing.Tests;

public sealed class ValidationStateAssertionExtensionsTests
{
    [Fact]
    public void ShouldMatch_WhenPropertiesDiffer_NamesTheMissingAndUnexpectedProperties()
    {
        // Arrange
        var actual = new ValidationState();
        actual.AddError("Email", new ValidationError("Email is invalid.", "Email"));
        var expected = new ValidationState();
        expected.AddError("Name", new ValidationError("Name is required.", "Required"));

        // Act & Assert
        var exception = Assert.Throws<FailException>(() => actual.ShouldMatch(expected));
        Assert.Equal(
            "Expected the validation states to have the same properties. Missing: [Name]. Unexpected: [Email [Email \"Email is invalid.\"]].",
            exception.Message);
    }

    [Fact]
    public void ShouldMatch_WhenActualIsEmpty_NamesTheMissingProperty()
    {
        // Arrange
        var expected = new ValidationState();
        expected.AddError("Name", new ValidationError("Name is required.", "Required"));

        // Act & Assert
        var exception = Assert.Throws<FailException>(() => new ValidationState().ShouldMatch(expected));
        Assert.Equal("Expected the validation states to have the same properties. Missing: [Name]. Unexpected: [].", exception.Message);
    }

    [Fact]
    public void ShouldMatch_WhenPropertyNamesDifferOnlyInCase_Passes()
    {
        // Arrange
        var actual = new ValidationState();
        actual.AddError("name", new ValidationError("Name is required.", "Required"));
        var expected = new ValidationState();
        expected.AddError("Name", new ValidationError("Name is required.", "Required"));

        // Act & Assert
        actual.ShouldMatch(expected);
    }

    [Fact]
    public void ShouldMatch_WhenExpectedIsNull_Fails()
        => Assert.Throws<NotNullException>(() => new ValidationState().ShouldMatch(null!));

    private static ValidationState StateWith(string property, params ValidationError[] errors)
    {
        var state = new ValidationState();

        foreach (var error in errors)
        {
            state.AddError(property, error);
        }

        return state;
    }

    private static readonly ValidationError Required = new("Required.", "Required");
    private static readonly ValidationError TooLong = new("Too long.", "MaxLength");

    [Fact]
    public void ShouldHaveNoErrors_WhenEmpty_Passes()
        => new ValidationState().ShouldHaveNoErrors();

    [Fact]
    public void ShouldHaveNoErrors_WhenErrorsExist_Fails()
    {
        // Arrange
        var state = StateWith("Name", Required);

        // Act & Assert
        var exception = Assert.Throws<FalseException>(() => state.ShouldHaveNoErrors());
        Assert.Contains("Name", exception.Message);
    }

    [Fact]
    public void ShouldHaveErrorCode_WhenCodeIsAmongOthers_Passes()
        => StateWith("Name", Required, TooLong).ShouldHaveErrorCode("Name", "MaxLength");

    [Fact]
    public void ShouldHaveErrorCode_WhenCodeIsMissing_Fails()
        => Assert.Throws<TrueException>(() => StateWith("Name", Required).ShouldHaveErrorCode("Name", "MaxLength"));

    [Fact]
    public void ShouldHaveErrorCode_WhenPropertyIsMissing_Fails()
        => Assert.Throws<TrueException>(() => StateWith("Name", Required).ShouldHaveErrorCode("Email", "Required"));

    [Fact]
    public void ShouldHaveError_WhenArgumentsAreInADifferentOrder_Passes()
    {
        // Arrange
        var state = StateWith("Name", new ValidationError("Bad.", "Range", new Dictionary<string, string> { ["min"] = "1", ["max"] = "5" }));
        var expected = new ValidationError("Bad.", "Range", new Dictionary<string, string> { ["max"] = "5", ["min"] = "1" });

        // Act & Assert
        state.ShouldHaveError("Name", expected);
    }

    [Fact]
    public void ShouldHaveError_WhenArgumentValuesDiffer_Fails()
    {
        // Arrange
        var state = StateWith("Name", new ValidationError("Bad.", "Range", new Dictionary<string, string> { ["min"] = "1" }));
        var expected = new ValidationError("Bad.", "Range", new Dictionary<string, string> { ["min"] = "2" });

        // Act & Assert
        Assert.Throws<TrueException>(() => state.ShouldHaveError("Name", expected));
    }

    [Fact]
    public void ShouldHaveError_WhenErrorIsAmongOthers_Passes()
        => StateWith("Name", Required, TooLong).ShouldHaveError("Name", TooLong);

    [Fact]
    public void ShouldHaveError_WhenMessageDiffers_Fails()
        => Assert.Throws<TrueException>(() => StateWith("Name", Required).ShouldHaveError("Name", new ValidationError("Other.", "Required")));

    [Fact]
    public void ShouldHaveError_WhenPropertyIsMissing_Fails()
        => Assert.Throws<TrueException>(() => StateWith("Name", Required).ShouldHaveError("Email", Required));

    [Fact]
    public void ShouldHaveErrorCodesFor_WhenCodesMatchInOrder_Passes()
        => StateWith("Name", Required, TooLong).ShouldHaveErrorCodesFor("Name", "Required", "MaxLength");

    [Fact]
    public void ShouldHaveErrorCodesFor_WhenCodesAreInTheWrongOrder_Fails()
        => Assert.Throws<TrueException>(() => StateWith("Name", Required, TooLong).ShouldHaveErrorCodesFor("Name", "MaxLength", "Required"));

    [Fact]
    public void ShouldHaveErrorCodesFor_WhenThereAreExtraOrFewerCodes_Fails()
    {
        // Arrange
        var state = StateWith("Name", Required, TooLong);

        // Act & Assert
        Assert.Throws<TrueException>(() => state.ShouldHaveErrorCodesFor("Name", "Required"));
        Assert.Throws<TrueException>(() => state.ShouldHaveErrorCodesFor("Name", "Required", "MaxLength", "Other"));
    }

    [Fact]
    public void ShouldHaveErrorCodesFor_WhenPropertyIsMissing_Fails()
        => Assert.Throws<TrueException>(() => StateWith("Name", Required).ShouldHaveErrorCodesFor("Email", "Required"));

    [Fact]
    public void ShouldHaveErrorsFor_WhenErrorsMatchInOrder_Passes()
        => StateWith("Name", Required, TooLong).ShouldHaveErrorsFor("Name", Required, TooLong);

    [Fact]
    public void ShouldHaveErrorsFor_WhenErrorsAreInTheWrongOrder_Fails()
        => Assert.Throws<TrueException>(() => StateWith("Name", Required, TooLong).ShouldHaveErrorsFor("Name", TooLong, Required));

    [Fact]
    public void ShouldHaveErrorsFor_WhenThereAreExtraOrFewerErrors_Fails()
    {
        // Arrange
        var state = StateWith("Name", Required, TooLong);

        // Act & Assert
        Assert.Throws<TrueException>(() => state.ShouldHaveErrorsFor("Name", Required));
        Assert.Throws<TrueException>(() => state.ShouldHaveErrorsFor("Name", Required, TooLong, Required));
    }

    [Fact]
    public void ShouldHaveErrorsFor_WhenPropertyIsMissing_Fails()
        => Assert.Throws<TrueException>(() => StateWith("Name", Required).ShouldHaveErrorsFor("Email", Required));

    [Fact]
    public void ShouldMatch_WhenStatesAreEqual_Passes()
        => StateWith("Name", Required, TooLong).ShouldMatch(StateWith("Name", Required, TooLong));

    [Fact]
    public void ShouldMatch_WhenActualHasAnExtraProperty_Fails()
    {
        // Arrange
        var actual = StateWith("Name", Required);
        actual.AddError("Email", Required);

        // Act & Assert
        Assert.Throws<FailException>(() => actual.ShouldMatch(StateWith("Name", Required)));
    }

    [Fact]
    public void ShouldMatch_WhenActualIsMissingAProperty_Fails()
    {
        // Arrange
        var expected = StateWith("Name", Required);
        expected.AddError("Email", Required);

        // Act & Assert
        Assert.Throws<FailException>(() => StateWith("Name", Required).ShouldMatch(expected));
    }

    [Fact]
    public void ShouldMatch_WhenErrorsDifferForAProperty_Fails()
    {
        // Act & Assert
        Assert.Throws<TrueException>(() => StateWith("Name", Required).ShouldMatch(StateWith("Name", TooLong)));
        Assert.Throws<TrueException>(() => StateWith("Name", Required, TooLong).ShouldMatch(StateWith("Name", TooLong, Required)));
    }

    [Fact]
    public void ShouldMatch_WhenActualIsNull_Fails()
        => Assert.Throws<NotNullException>(() => ((ValidationState)null!).ShouldMatch(new ValidationState()));
}
