using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace DannyGoodacre.Results;

/// <summary>
/// Reads and writes a <see cref="ValidationState"/> as a flat object of property names to arrays of errors,
/// such as <c>{"Name":[{"Message":"Name is required.","Code":"Required","Arguments":{}}]}</c>.
/// </summary>
/// <remarks>
/// Applied to <see cref="ValidationState"/> with <see cref="JsonConverterAttribute"/>, so there is no need to register it.
/// Public because the System.Text.Json source generator creates it from the caller's assembly.
/// </remarks>
public sealed class ValidationStateJsonConverter : JsonConverter<ValidationState>
{
    /// <summary>
    /// Reads a <see cref="ValidationState"/>, adding each error with <see cref="ValidationState.AddError(string, ValidationError)"/>.
    /// </summary>
    /// <param name="reader">The reader, positioned at the start of the object.</param>
    /// <param name="typeToConvert">The type to convert, <see cref="ValidationState"/>.</param>
    /// <param name="options">The options, which must provide metadata for <see cref="ValidationError"/>.</param>
    /// <returns>The state. Property names that differ only in casing are merged into one property.</returns>
    /// <exception cref="JsonException">The JSON is not an object of property names to arrays of errors.</exception>
    /// <exception cref="NotSupportedException"><paramref name="options"/> has no metadata for <see cref="ValidationError"/>.</exception>
    public override ValidationState Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException($"Expected an object for {nameof(ValidationState)}.");
        }

        var errorTypeInfo = ErrorTypeInfo(options);
        var state = new ValidationState();

        while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
        {
            var property = reader.GetString()!;

            if (!reader.Read() || reader.TokenType != JsonTokenType.StartArray)
            {
                throw new JsonException($"Expected an array of errors for property '{property}'.");
            }

            while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
            {
                state.AddError(property, JsonSerializer.Deserialize(ref reader, errorTypeInfo));
            }
        }

        return state;
    }

    /// <summary>
    /// Writes a <see cref="ValidationState"/>, passing each property name through
    /// <see cref="JsonSerializerOptions.DictionaryKeyPolicy"/>. <see cref="ValidationState.HasErrors"/> is not written.
    /// </summary>
    /// <param name="writer">The writer.</param>
    /// <param name="value">The state to write.</param>
    /// <param name="options">The options, which must provide metadata for <see cref="ValidationError"/>.</param>
    /// <exception cref="NotSupportedException"><paramref name="options"/> has no metadata for <see cref="ValidationError"/>.</exception>
    public override void Write(Utf8JsonWriter writer, ValidationState value, JsonSerializerOptions options)
    {
        var errorTypeInfo = ErrorTypeInfo(options);

        writer.WriteStartObject();

        foreach (var (property, errors) in value.Errors)
        {
            writer.WriteStartArray(options.DictionaryKeyPolicy?.ConvertName(property) ?? property);

            foreach (var error in errors)
            {
                JsonSerializer.Serialize(writer, error, errorTypeInfo);
            }

            writer.WriteEndArray();
        }

        writer.WriteEndObject();
    }

    // Through JsonTypeInfo rather than the generic overloads, which are not trim- or AOT-safe.
    private static JsonTypeInfo<ValidationError> ErrorTypeInfo(JsonSerializerOptions options)
        => (JsonTypeInfo<ValidationError>)options.GetTypeInfo(typeof(ValidationError));
}
