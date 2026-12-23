using System.Collections.ObjectModel;
using System.Text;
using System.Text.Json.Serialization;

namespace DannyGoodacre.Results;

/// <summary>
/// A mutable collection of validation errors grouped by property name.
/// </summary>
/// <remarks>
/// Compares by content, so the hash code changes when an error is added. Do not change an instance while it is
/// a key in a dictionary or an item in a set.
/// <para>An instance is not thread-safe. Use one instance per validation operation.</para>
/// </remarks>
[JsonConverter(typeof(ValidationStateJsonConverter))]
public sealed class ValidationState : IEquatable<ValidationState>
{
    private Dictionary<string, List<ValidationError>>? _errors;

    private IReadOnlyDictionary<string, IReadOnlyList<ValidationError>>? _errorsView;

    /// <summary>
    /// Gets a read-only snapshot of the current validation errors. Key lookups are not case-sensitive.
    /// </summary>
    /// <remarks>
    /// The snapshot is created on first read and kept until the next <see cref="AddError(string, ValidationError)"/> call.
    /// A snapshot never changes once returned, so it does not show errors added later; read <see cref="Errors"/> again
    /// to see them. A caller cannot change the internal state through it.
    /// </remarks>
    public IReadOnlyDictionary<string, IReadOnlyList<ValidationError>> Errors
        => _errorsView ??= _errors is null
            ? ReadOnlyDictionary<string, IReadOnlyList<ValidationError>>.Empty
            : new ReadOnlyDictionary<string, IReadOnlyList<ValidationError>>(
                _errors.ToDictionary(
                    kvp => kvp.Key,
                    IReadOnlyList<ValidationError> (kvp) => kvp.Value.ToArray(),
                    StringComparer.OrdinalIgnoreCase));

    /// <summary>
    /// Gets a value indicating whether any validation errors have been recorded.
    /// </summary>
    public bool HasErrors => _errors is not null && _errors.Count > 0;

    /// <summary>
    /// Appends a validation error to the specified property name.
    /// </summary>
    /// <param name="property">The property name. An empty or whitespace name is allowed, for an error on the whole object.</param>
    /// <param name="error">The error to add.</param>
    /// <remarks>Property names are not case-sensitive, and keep the casing of the first error added.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="property"/> is <see langword="null"/>.</exception>
    public void AddError(string property, ValidationError error)
    {
        ArgumentNullException.ThrowIfNull(property);

        _errors ??= new Dictionary<string, List<ValidationError>>(StringComparer.OrdinalIgnoreCase);

        _errorsView = null;

        ref List<ValidationError>? list = ref System.Runtime.InteropServices.CollectionsMarshal.GetValueRefOrAddDefault(
            _errors,
            property,
            out _);

        list ??= [];
        list.Add(error);
    }

    /// <summary>
    /// Appends a validation error to the specified property name only when <paramref name="condition"/> is <see langword="true"/>.
    /// </summary>
    /// <param name="condition">Whether to add the error.</param>
    /// <param name="property">The property name. An empty or whitespace name is allowed, for an error on the whole object.</param>
    /// <param name="error">The error to add.</param>
    /// <returns><paramref name="condition"/>, so the caller knows whether an error was added.</returns>
    /// <remarks>Property names are not case-sensitive, and keep the casing of the first error added.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="property"/> is <see langword="null"/>, even when <paramref name="condition"/> is <see langword="false"/>.</exception>
    public bool AddErrorIf(bool condition, string property, ValidationError error)
    {
        ArgumentNullException.ThrowIfNull(property);

        if (condition)
        {
            AddError(property, error);
        }

        return condition;
    }

    /// <summary>
    /// Merges another <see cref="ValidationState"/> into this instance.
    /// </summary>
    /// <param name="other">The state whose errors to copy.</param>
    /// <remarks>
    /// Errors are appended after the existing ones for the same property. Property names are not case-sensitive.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="other"/> is <see langword="null"/>.</exception>
    public void Merge(ValidationState other)
    {
        ArgumentNullException.ThrowIfNull(other);

        if (other._errors is null)
        {
            return;
        }

        foreach (var (property, errors) in other._errors)
        {
            // Iterate a copy: when merging an instance into itself, AddError appends to this same list.
            foreach (var error in errors.ToArray())
            {
                AddError(property, error);
            }
        }
    }

    /// <summary>
    /// Compares the errors by content.
    /// </summary>
    /// <param name="other">The state to compare with.</param>
    /// <returns>
    /// <see langword="true"/> if both have the same property names (not case-sensitive) and each property has
    /// equal errors in the same order; otherwise, <see langword="false"/>.
    /// </returns>
    public bool Equals(ValidationState? other)
    {
        if (other is null)
        {
            return false;
        }

        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if ((_errors?.Count ?? 0) != (other._errors?.Count ?? 0))
        {
            return false;
        }

        foreach (var (property, errors) in _errors ?? [])
        {
            if (!other._errors!.TryGetValue(property, out var otherErrors) || !errors.SequenceEqual(otherErrors))
            {
                return false;
            }
        }

        return true;
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as ValidationState);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        // Summed, so the hash does not depend on the order of the properties.
        var hash = 0;

        foreach (var (property, errors) in _errors ?? [])
        {
            var errorsHash = new HashCode();

            foreach (var error in errors)
            {
                errorsHash.Add(error);
            }

            hash += HashCode.Combine(StringComparer.OrdinalIgnoreCase.GetHashCode(property), errorsHash.ToHashCode());
        }

        return hash;
    }

    /// <summary>
    /// Formats errors into a human-readable, multi-line string.
    /// </summary>
    /// <returns>
    /// Each property name followed by its error messages, one per line, or an empty string if there are no errors.
    /// </returns>
    public override string ToString()
    {
        if (!HasErrors)
        {
            return string.Empty;
        }

        var stringBuilder = new StringBuilder();

        foreach (var (property, errors) in _errors!)
        {
            stringBuilder.AppendLine($"{property}:");

            foreach (var error in errors)
            {
                stringBuilder.AppendLine($"  - {error.Message}");
            }
        }

        return stringBuilder.ToString().TrimEnd();
    }
}
