namespace DannyGoodacre.Results.Functional.Tests;

public sealed class ResultExtensionsTests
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
    public void Map_WhenSuccess_WrapsReturnedValue()
    {
        // Act
        IResult<string> result = new Success<int>(2).Map(value => $"#{value}");

        // Assert
        Assert.Equal(new Success<string>("#2"), result);
    }

    [Theory]
    [MemberData(nameof(Failures))]
    public void Map_WhenFailure_ReturnsFailureAndSkipsStep(IResult<int> failure)
    {
        // Arrange
        var called = false;

        // Act
        IResult<string> result = failure.Map(value =>
        {
            called = true;
            return value.ToString();
        });

        // Assert
        Assert.False(called);
        Assert.True(result.IsFailure);
        Assert.Equal(failure.MapFailure<string>(), result);
    }

    [Fact]
    public void Bind_WhenSuccess_ReturnsStepResult()
    {
        // Act
        IResult<string> result = new Success<int>(2).Bind(value => new Success<string>($"#{value}"));

        // Assert
        Assert.Equal(new Success<string>("#2"), result);
    }

    [Fact]
    public void Bind_WhenSuccessAndStepFails_ReturnsStepFailure()
    {
        // Act
        IResult<string> result = new Success<int>(2).Bind(_ => new NotFound<string>());

        // Assert
        Assert.IsType<NotFound<string>>(result);
    }

    [Theory]
    [MemberData(nameof(Failures))]
    public void Bind_WhenFailure_ReturnsFailureAndSkipsStep(IResult<int> failure)
    {
        // Arrange
        var called = false;

        // Act
        IResult<string> result = failure.Bind(value =>
        {
            called = true;
            return new Success<string>(value.ToString());
        });

        // Assert
        Assert.False(called);
        Assert.Equal(failure.MapFailure<string>(), result);
    }

    [Fact]
    public async Task MapAsync_WhenTaskSourceAndSyncStepAndSuccess_WrapsReturnedValue()
    {
        // Act
        IResult<string> result = await Task.FromResult<IResult<int>>(new Success<int>(2)).MapAsync(value => $"#{value}");

        // Assert
        Assert.Equal(new Success<string>("#2"), result);
    }

    [Fact]
    public async Task MapAsync_WhenTaskSourceAndAsyncStepAndSuccess_WrapsReturnedValue()
    {
        // Act
        IResult<string> result = await Task.FromResult<IResult<int>>(new Success<int>(2)).MapAsync(async value =>
        {
            await Task.Yield();
            return $"#{value}";
        });

        // Assert
        Assert.Equal(new Success<string>("#2"), result);
    }

    [Fact]
    public async Task MapAsync_WhenSyncSourceAndAsyncStepAndSuccess_WrapsReturnedValue()
    {
        // Act
        IResult<string> result = await new Success<int>(2).MapAsync(async value =>
        {
            await Task.Yield();
            return $"#{value}";
        });

        // Assert
        Assert.Equal(new Success<string>("#2"), result);
    }

    [Fact]
    public async Task BindAsync_WhenTaskSourceAndSyncStepAndSuccess_ReturnsStepResult()
    {
        // Act
        IResult<string> result = await Task.FromResult<IResult<int>>(new Success<int>(2))
            .BindAsync(value => new Success<string>($"#{value}"));

        // Assert
        Assert.Equal(new Success<string>("#2"), result);
    }

    [Fact]
    public async Task BindAsync_WhenTaskSourceAndAsyncStepAndSuccess_ReturnsStepResult()
    {
        // Act
        IResult<string> result = await Task.FromResult<IResult<int>>(new Success<int>(2)).BindAsync(async value =>
        {
            await Task.Yield();
            return Result<string>.Success($"#{value}");
        });

        // Assert
        Assert.Equal(new Success<string>("#2"), result);
    }

    [Fact]
    public async Task BindAsync_WhenSyncSourceAndAsyncStepAndStepFails_ReturnsStepFailure()
    {
        // Act
        IResult<string> result = await new Success<int>(2).BindAsync(async _ =>
        {
            await Task.Yield();
            return Result<string>.NotFound();
        });

        // Assert
        Assert.IsType<NotFound<string>>(result);
    }

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task AsyncOverloads_WhenFailure_ReturnFailureAndSkipStep(IResult<int> failure)
    {
        // Arrange
        var calls = 0;
        var expected = failure.MapFailure<string>();
        var source = Task.FromResult(failure);

        // Act
        var results = new[]
        {
            await source.MapAsync(v => { calls++; return v.ToString(); }),
            await source.MapAsync(async v => { calls++; await Task.Yield(); return v.ToString(); }),
            await failure.MapAsync(async v => { calls++; await Task.Yield(); return v.ToString(); }),
            await source.BindAsync(v => { calls++; return Result<string>.Success(v.ToString()); }),
            await source.BindAsync(async v => { calls++; await Task.Yield(); return Result<string>.Success(v.ToString()); }),
            await failure.BindAsync(async v => { calls++; await Task.Yield(); return Result<string>.Success(v.ToString()); })
        };

        // Assert
        Assert.Equal(0, calls);
        Assert.All(results, result => Assert.Equal(expected, result));
    }

    [Fact]
    public void Map_WhenSuccessIsUpcast_WrapsReturnedValue()
    {
        // Arrange
        IResult<object> upcast = new Success<string>("value");

        // Act
        IResult<string> result = upcast.Map(value => $"#{value}");

        // Assert
        Assert.Equal(new Success<string>("#value"), result);
    }

    [Fact]
    public void Map_WhenStepTakesBaseType_WrapsReturnedValue()
    {
        // Arrange
        IResult<string> source = new Success<string>("value");
        Func<object, string> step = value => $"#{value}";

        // Act
        IResult<string> result = source.Map(step);

        // Assert
        Assert.Equal(new Success<string>("#value"), result);
    }

    [Fact]
    public void Bind_WhenSuccessIsUpcast_ReturnsStepResult()
    {
        // Arrange
        IResult<object> upcast = new Success<string>("value");

        // Act
        IResult<string> result = upcast.Bind(_ => new Conflict<string>("stale"));

        // Assert
        Assert.Equal(new Conflict<string>("stale"), result);
    }

    [Fact]
    public void Bind_WhenStepTakesBaseType_ReturnsStepResult()
    {
        // Arrange
        IResult<string> source = new Success<string>("value");
        Func<object, IResult<string>> step = _ => new Conflict<string>("stale");

        // Act
        IResult<string> result = source.Bind(step);

        // Assert
        Assert.Equal(new Conflict<string>("stale"), result);
    }

    [Fact]
    public async Task AsyncOverloads_WhenSuccessIsUpcast_RunStep()
    {
        // Arrange
        IResult<object> upcast = new Success<string>("value");
        var source = Task.FromResult(upcast);

        // Act
        var results = new[]
        {
            await source.MapAsync(v => $"#{v}"),
            await source.MapAsync(async v => { await Task.Yield(); return $"#{v}"; }),
            await upcast.MapAsync(async v => { await Task.Yield(); return $"#{v}"; }),
            await source.BindAsync(v => Result<string>.Success($"#{v}")),
            await source.BindAsync(async v => { await Task.Yield(); return Result<string>.Success($"#{v}"); }),
            await upcast.BindAsync(async v => { await Task.Yield(); return Result<string>.Success($"#{v}"); })
        };

        // Assert
        Assert.All(results, result => Assert.Equal(new Success<string>("#value"), result));
    }
}
