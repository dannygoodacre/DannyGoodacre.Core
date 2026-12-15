using Xunit.Sdk;

namespace DannyGoodacre.Results.Tests;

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
}
