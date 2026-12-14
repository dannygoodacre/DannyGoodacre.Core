namespace DannyGoodacre.Results.Tests;

public sealed class ResultToStringTests
{
    private static ValidationState CreateState()
    {
        var state = new ValidationState();
        state.AddError("Name", new ValidationError("Name is required.", "Required"));
        state.AddError("Email", new ValidationError("Email format is invalid.", "Email"));
        state.AddError("Name", new ValidationError("Name is too short.", "MinLength"));
        return state;
    }

    public static TheoryData<IResult, IResult, string> Results => new()
    {
        { new Canceled(), new Canceled<int>(), "Canceled" },
        { new Conflict("Taken."), new Conflict<int>("Taken."), "Conflict: Taken." },
        { new DomainError("Closed."), new DomainError<int>("Closed."), "DomainError: Closed." },
        { new InternalError(new Error("Boom.", "Code")), new InternalError<int>(new Error("Boom.", "Code")), "InternalError: [Code] Boom." },
        { new NotFound(), new NotFound<int>(), "NotFound" },
        { new Invalid(new ValidationState()), new Invalid<int>(new ValidationState()), "Invalid" },
        {
            new Invalid(CreateState()),
            new Invalid<int>(CreateState()),
            "Invalid: Name: Name is required.; Name: Name is too short.; Email: Email format is invalid."
        },
    };

    [Theory]
    [MemberData(nameof(Results))]
    public void ToString_GenericAndNonGeneric_GiveTheSameText(IResult nonGeneric, IResult generic, string expected)
    {
        // Act & Assert
        Assert.Equal(expected, nonGeneric.ToString());
        Assert.Equal(expected, generic.ToString());
    }

    [Theory]
    [InlineData(typeof(Canceled<int>), typeof(Canceled))]
    [InlineData(typeof(Conflict<int>), typeof(Conflict))]
    [InlineData(typeof(DomainError<int>), typeof(DomainError))]
    [InlineData(typeof(InternalError<int>), typeof(InternalError))]
    [InlineData(typeof(NotFound<int>), typeof(NotFound))]
    [InlineData(typeof(Invalid<int>), typeof(Invalid))]
    public void ToString_IsNotRedeclaredByTheGenericRecord(Type generic, Type nonGeneric)
    {
        // Act
        var method = generic.GetMethod(nameof(ToString), Type.EmptyTypes)!;

        // Assert
        Assert.Equal(nonGeneric, method.DeclaringType);
        Assert.True(method.IsFinal);
    }

    [Fact]
    public void Success_ToString_PrintsTheTypeName()
        => Assert.Equal("Success", new Success().ToString());

    [Fact]
    public void SuccessGeneric_ToString_PrintsTheValue()
        => Assert.Equal("Success: 42", new Success<int>(42).ToString());
}
