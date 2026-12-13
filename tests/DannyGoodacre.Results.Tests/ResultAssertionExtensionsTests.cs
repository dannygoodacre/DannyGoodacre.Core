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
