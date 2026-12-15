using Xunit.Sdk;

namespace DannyGoodacre.Testing.Tests;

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

    [Fact]
    public void ShouldHaveMessage_WhenMessageMatches_Passes()
        => new Error("Gateway down.").ShouldHaveMessage("Gateway down.");

    [Fact]
    public void ShouldHaveMessage_WhenMessageDiffers_Fails()
    {
        // Arrange
        var error = new Error("Gateway down.");

        // Act & Assert
        Assert.Throws<EqualException>(() => error.ShouldHaveMessage("Gateway up."));
    }

    [Fact]
    public void ShouldHaveCode_WhenCodeMatches_Passes()
        => new Error("Gateway down.", "GATEWAY").ShouldHaveCode("GATEWAY");

    [Fact]
    public void ShouldHaveCode_WhenCodeDiffers_Fails()
    {
        // Arrange
        var error = new Error("Gateway down.", "GATEWAY");

        // Act & Assert
        Assert.Throws<EqualException>(() => error.ShouldHaveCode("OTHER"));
    }

    [Fact]
    public void ShouldMatch_Message_WhenMessageAndCodeMatch_Passes()
    {
        // Arrange
        var error = new Error("Gateway down.", "GATEWAY");

        // Act & Assert
        error.ShouldMatch("Gateway down.", "GATEWAY");
    }

    [Fact]
    public void ShouldMatch_Message_WhenCodeIsOmitted_ComparesAgainstTheDefaultCode()
    {
        // Arrange
        var error = new Error("Gateway down.", "GATEWAY");

        // Act & Assert
        Assert.Throws<EqualException>(() => error.ShouldMatch("Gateway down."));
    }

    [Fact]
    public void ShouldMatch_Message_WhenMessageDiffers_Fails()
    {
        // Arrange
        var error = new Error("Gateway down.", "GATEWAY");

        // Act & Assert
        Assert.Throws<EqualException>(() => error.ShouldMatch("Gateway up.", "GATEWAY"));
    }

    [Fact]
    public void ShouldMatch_Error_WhenAllPartsMatch_Passes()
    {
        // Arrange
        var exception = new InvalidOperationException("boom");

        // Act & Assert
        new Error("Gateway down.", "GATEWAY", exception).ShouldMatch(new Error("Gateway down.", "GATEWAY", exception));
    }

    [Fact]
    public void ShouldMatch_Error_WhenCodeDiffers_Fails()
        => Assert.Throws<EqualException>(() => new Error("Gateway down.", "A").ShouldMatch(new Error("Gateway down.", "B")));

    [Fact]
    public void ShouldMatch_Error_WhenMessageDiffers_Fails()
        => Assert.Throws<EqualException>(() => new Error("Down.", "A").ShouldMatch(new Error("Up.", "A")));
}
