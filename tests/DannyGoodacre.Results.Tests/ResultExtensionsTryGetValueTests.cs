namespace DannyGoodacre.Results.Tests;

public sealed class ResultExtensionsTryGetValueTests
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
    public void TryGetValue_WhenSuccess_ReturnsTrueWithValueAndNoFailure()
    {
        // Act
        var succeeded = new Success<int>(2).TryGetValue(out var value, out IResult<string>? failure);

        // Assert
        Assert.True(succeeded);
        Assert.Equal(2, value);
        Assert.Null(failure);
    }

    [Theory]
    [MemberData(nameof(Failures))]
    public void TryGetValue_WhenFailure_ReturnsFalseWithMappedFailure(IResult<int> result)
    {
        // Act
        var succeeded = result.TryGetValue(out var value, out IResult<string>? failure);

        // Assert
        Assert.False(succeeded);
        Assert.Equal(default, value);
        Assert.Equal(result.MapFailure<string>(), failure);
    }

    [Fact]
    public void TryGetValue_WhenSuccessIsUpcast_ReturnsValue()
    {
        // Arrange
        IResult<object> upcast = new Success<string>("value");

        // Act
        var succeeded = upcast.TryGetValue(out var value, out IResult<int>? _);

        // Assert
        Assert.True(succeeded);
        Assert.Equal("value", value);
    }
}
