using Xunit.Sdk;

namespace DannyGoodacre.Results.Tests;

public sealed class ErrorAssertionExtensionsTests
{
    [Fact]
    public void ShouldHaveException_WhenErrorHasNoException_NamesTheTypeAndTheError()
    {
        // Arrange
        var error = new Error("Gateway down.", "GATEWAY");

        // Act & Assert
        var exception = Assert.Throws<FailException>(() => error.ShouldHaveException<HttpRequestException>());
        Assert.Equal(
            "Expected an exception of type HttpRequestException, but got none on error [GATEWAY] Gateway down.",
            exception.Message);
    }

    [Fact]
    public void ShouldHaveException_WhenExceptionIsAnotherType_NamesBothTypes()
    {
        // Arrange
        var error = new Error(new InvalidOperationException("boom"));

        // Act & Assert
        var exception = Assert.Throws<FailException>(() => error.ShouldHaveException<HttpRequestException>());
        Assert.StartsWith("Expected an exception of type HttpRequestException, but got InvalidOperationException on error", exception.Message);
    }

    [Fact]
    public void ShouldHaveException_WhenExceptionIsDerived_ReturnsIt()
    {
        // Arrange
        var thrown = new ArgumentNullException("value");
        var error = new Error(thrown);

        // Act & Assert
        Assert.Same(thrown, error.ShouldHaveException<ArgumentException>());
    }

    [Fact]
    public void ShouldMatch_WhenExceptionIsADifferentInstance_SaysTheyAreNotTheSame()
    {
        // Arrange
        var error = new Error(new InvalidOperationException("boom"));

        // Act & Assert
        Assert.Throws<SameException>(() => error.ShouldMatch(new Error(new InvalidOperationException("boom"))));
    }
}
