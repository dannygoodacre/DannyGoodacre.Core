using System.Text.Json;
using System.Text.Json.Serialization;

namespace DannyGoodacre.Results.Tests;

public sealed class JsonSerializationTests
{
    [Fact]
    public void Error_RoundTrips_WithoutTheException()
    {
        var error = new Error("Gateway down.", "Gateway", new InvalidOperationException("boom"));

        var json = JsonSerializer.Serialize(error);
        var result = JsonSerializer.Deserialize<Error>(json);

        Assert.Equal("""{"Message":"Gateway down.","Code":"Gateway"}""", json);
        Assert.Equal(new Error("Gateway down.", "Gateway"), result);
        Assert.Null(result.Exception);
    }

    [Fact]
    public void ValidationError_WithArguments_RoundTrips()
    {
        var error = new ValidationError("Too short.", "TooShort", new Dictionary<string, string> { ["MinLength"] = "3" });

        var json = JsonSerializer.Serialize(error);

        Assert.Equal("""{"Message":"Too short.","Code":"TooShort","Arguments":{"MinLength":"3"}}""", json);
        Assert.Equal(error, JsonSerializer.Deserialize<ValidationError>(json));
    }

    [Fact]
    public void ValidationError_WithoutArguments_RoundTrips()
    {
        var error = new ValidationError("Required.", "Required");

        Assert.Equal(error, JsonSerializer.Deserialize<ValidationError>(JsonSerializer.Serialize(error)));
    }

    [Fact]
    public void ValidationError_WhenArgumentsAreMissing_HasEmptyArguments()
    {
        var error = JsonSerializer.Deserialize<ValidationError>("""{"Message":"Required.","Code":"Required"}""");

        Assert.Equal(new ValidationError("Required.", "Required"), error);
        Assert.Empty(error.Arguments);
    }

    [Theory]
    [InlineData("""{"Code":"Required"}""")]
    [InlineData("""{"Message":" ","Code":"Required"}""")]
    public void ValidationError_WhenMessageIsMissingOrBlank_Throws(string json)
        => Assert.ThrowsAny<ArgumentException>(() => JsonSerializer.Deserialize<ValidationError>(json));

    [Fact]
    public void ValidationState_IsWrittenAsAFlatPropertyMap()
    {
        var state = new ValidationState();
        state.AddError("Name", new ValidationError("Required.", "Required"));

        Assert.Equal(
            """{"Name":[{"Message":"Required.","Code":"Required","Arguments":{}}]}""",
            JsonSerializer.Serialize(state));
    }

    [Fact]
    public void ValidationState_RoundTrips_WithCaseInsensitiveKeys()
    {
        var state = new ValidationState();
        state.AddError("Name", new ValidationError("Required.", "Required"));
        state.AddError("Name", new ValidationError("Too short.", "TooShort", new Dictionary<string, string> { ["MinLength"] = "3" }));
        state.AddError("Email", new ValidationError("Invalid.", "InvalidFormat"));

        var result = JsonSerializer.Deserialize<ValidationState>(JsonSerializer.Serialize(state));

        Assert.NotNull(result);
        Assert.Equal(state, result);
        Assert.True(result.HasErrors);
        Assert.Equal(2, result.Errors["name"].Count);
    }

    [Fact]
    public void ValidationState_Empty_RoundTrips()
    {
        var result = JsonSerializer.Deserialize<ValidationState>(JsonSerializer.Serialize(new ValidationState()));

        Assert.NotNull(result);
        Assert.False(result.HasErrors);
    }

    [Fact]
    public void ValidationState_WithCamelCaseKeyPolicy_RoundTrips()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { DictionaryKeyPolicy = JsonNamingPolicy.CamelCase };
        var state = new ValidationState();
        state.AddError("Name", new ValidationError("Required.", "Required"));

        var json = JsonSerializer.Serialize(state, options);
        var result = JsonSerializer.Deserialize<ValidationState>(json, options);

        Assert.Equal("""{"name":[{"message":"Required.","code":"Required","arguments":{}}]}""", json);
        Assert.NotNull(result);
        Assert.Equal(state, result);
        Assert.Single(result.Errors["Name"]);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("""{"Name":{}}""")]
    public void ValidationState_WhenShapeIsWrong_Throws(string json)
        => Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<ValidationState>(json));

    [Fact]
    public void Invalid_RoundTrips()
    {
        var state = new ValidationState();
        state.AddError("Name", new ValidationError("Required.", "Required"));
        var invalid = new Invalid(state);

        var json = JsonSerializer.Serialize(invalid);

        Assert.Equal("""{"ValidationState":{"Name":[{"Message":"Required.","Code":"Required","Arguments":{}}]}}""", json);
        Assert.Equal(invalid, JsonSerializer.Deserialize<Invalid>(json));
    }

    [Fact]
    public void GenericInvalid_RoundTrips()
    {
        var state = new ValidationState();
        state.AddError("Name", new ValidationError("Required.", "Required"));
        var invalid = new Invalid<int>(state);

        Assert.Equal(invalid, JsonSerializer.Deserialize<Invalid<int>>(JsonSerializer.Serialize(invalid)));
    }

    [Fact]
    public void Invalid_RoundTrips_WithASourceGeneratedContext()
    {
        var state = new ValidationState();
        state.AddError("Name", new ValidationError("Required.", "Required"));

        var json = JsonSerializer.Serialize(new Invalid<int>(state), TestJsonContext.Default.InvalidInt32);

        Assert.Equal(new Invalid(state), JsonSerializer.Deserialize(json, TestJsonContext.Default.Invalid));
        Assert.Equal(new Invalid<int>(state), JsonSerializer.Deserialize(json, TestJsonContext.Default.InvalidInt32));
    }
}

[JsonSerializable(typeof(Invalid))]
[JsonSerializable(typeof(Invalid<int>))]
[JsonSerializable(typeof(ValidationError))]
internal sealed partial class TestJsonContext : JsonSerializerContext;
