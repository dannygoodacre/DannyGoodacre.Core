using Xunit.Sdk;

namespace DannyGoodacre.Results.Tests;

public sealed class ResultAssertionExtensionsTests
{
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
    [MemberData(nameof(ResultExtensionsTests.Failures), MemberType = typeof(ResultExtensionsTests))]
    public void ShouldBeSuccess_WhenFailure_Fails(IResult<int> failure)
        => Assert.Throws<IsTypeException>(() => failure.ShouldBeSuccess());

    [Fact]
    public void ShouldBeSuccess_WhenNull_Fails()
    {
        // Arrange
        IResult<int> result = null!;

        // Act & Assert
        Assert.Throws<IsTypeException>(() => result.ShouldBeSuccess());
    }
}
