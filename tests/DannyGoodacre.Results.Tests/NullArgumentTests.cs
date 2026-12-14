namespace DannyGoodacre.Results.Tests;

public sealed class NullArgumentTests
{
    private static readonly ValidationError Error = new("Name is required.", "Required");

    [Fact]
    public void AddError_WhenPropertyIsNull_ThrowsArgumentNullException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentNullException>(() => new ValidationState().AddError(null!, Error));
        Assert.Equal("property", exception.ParamName);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AddErrorIf_WhenPropertyIsNull_ThrowsArgumentNullException(bool condition)
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentNullException>(() => new ValidationState().AddErrorIf(condition, null!, Error));
        Assert.Equal("property", exception.ParamName);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void AddError_WhenPropertyIsEmptyOrWhitespace_AddsObjectLevelError(string property)
    {
        // Arrange
        var state = new ValidationState();

        // Act
        state.AddError(property, Error);

        // Assert
        Assert.Equal([Error], state.Errors[property]);
    }

    [Fact]
    public void Merge_WhenOtherIsNull_ThrowsArgumentNullException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentNullException>(() => new ValidationState().Merge(null!));
        Assert.Equal("other", exception.ParamName);
    }

    [Fact]
    public void MapFailure_WhenResultIsNull_ThrowsArgumentNullException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentNullException>(() => ((IResult)null!).MapFailure<int>());
        Assert.Equal("result", exception.ParamName);
    }

    [Fact]
    public void TryGetValue_WhenResultIsNull_ThrowsArgumentNullException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentNullException>(
            () => ((IResult<int>)null!).TryGetValue(out _, out IResult<string>? _));
        Assert.Equal("result", exception.ParamName);
    }

    public static TheoryData<string?> BlankMessages => [null!, "", "   "];

    [Theory]
    [MemberData(nameof(BlankMessages))]
    public void Conflict_WhenMessageIsNullOrBlank_UsesDefaultMessage(string? message)
    {
        // Act
        Conflict conflict = new(message!);
        Conflict<int> typedConflict = new(message!);

        // Assert
        Assert.Equal("A conflict occurred.", conflict.Message);
        Assert.Equal("A conflict occurred.", typedConflict.Message);
        Assert.Equal("Conflict: A conflict occurred.", conflict.ToString());
        Assert.Equal("Conflict: A conflict occurred.", typedConflict.ToString());
        Assert.Equal("A conflict occurred.", (conflict with { Message = message! }).Message);
    }

    [Theory]
    [MemberData(nameof(BlankMessages))]
    public void DomainError_WhenMessageIsNullOrBlank_UsesDefaultMessage(string? message)
    {
        // Act
        DomainError domainError = new(message!);
        DomainError<int> typedDomainError = new(message!);

        // Assert
        Assert.Equal("A business rule was violated.", domainError.Message);
        Assert.Equal("A business rule was violated.", typedDomainError.Message);
        Assert.Equal("DomainError: A business rule was violated.", domainError.ToString());
        Assert.Equal("DomainError: A business rule was violated.", typedDomainError.ToString());
        Assert.Equal("A business rule was violated.", (domainError with { Message = message! }).Message);
    }

    [Fact]
    public void Conflict_WhenMessageIsNullOrBlank_EqualsConflictWithDefaultMessage()
    {
        // Assert
        Assert.Equal(new Conflict<int>("A conflict occurred."), new Conflict<int>(null!));
        Assert.Equal(new DomainError("A business rule was violated."), new DomainError(" "));
    }
}
