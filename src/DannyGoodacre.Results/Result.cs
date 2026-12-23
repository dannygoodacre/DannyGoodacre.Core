namespace DannyGoodacre.Results;

/// <summary>
/// Defines the contract for an operation result without throwing exceptions.
/// </summary>
/// <remarks>
/// Implemented only by the outcome types in this library. Code that switches over results, such as
/// <c>MapFailure</c>, does not handle other implementations. Deriving from a non-generic outcome record is not
/// supported either: <c>MapFailure</c> returns the library's own type
/// and drops the derived type and its extra members.
/// </remarks>
public interface IResult
{
    /// <summary>
    /// Indicates whether the operation succeeded.
    /// </summary>
    public bool IsSuccess => this is ISuccessResult;

    /// <summary>
    /// Indicates whether the operation failed.
    /// </summary>
    public bool IsFailure => !IsSuccess;
}

/// <summary>
/// Marker interface representing a successful operation outcome.
/// </summary>
public interface ISuccessResult : IResult;

/// <summary>
/// Represents a successful operation without a return payload.
/// </summary>
public sealed record Success : ISuccessResult
{
    /// <inheritdoc/>
    public override string ToString() => "Success";
}

/// <summary>
/// Represents an operation that was canceled before it completed.
/// </summary>
public record Canceled : IResult
{
    /// <inheritdoc/>
    /// <remarks>Sealed, so that <see cref="Canceled{T}"/> uses the same format.</remarks>
    public sealed override string ToString() => "Canceled";
}

/// <summary>
/// Represents an operation that the current state prevents, for example a duplicate key or a stale version.
/// </summary>
/// <param name="Message">A description of the conflict. A <see langword="null"/> or blank message becomes <c>"A conflict occurred."</c>.</param>
public record Conflict(string Message) : IResult
{
    private const string DefaultMessage = "A conflict occurred.";

    /// <summary>
    /// Gets a description of the conflict. Never <see langword="null"/> or blank: defaults to <c>"A conflict occurred."</c>.
    /// </summary>
    public string Message { get; init => field = OrDefault(value); } = OrDefault(Message);

    private static string OrDefault(string? message) => string.IsNullOrWhiteSpace(message) ? DefaultMessage : message;

    /// <inheritdoc/>
    /// <remarks>Sealed, so that <see cref="Conflict{T}"/> uses the same format.</remarks>
    public sealed override string ToString() => $"Conflict: {Message}";
}

/// <summary>
/// Represents an operation that a business rule stopped.
/// </summary>
/// <param name="Message">A description of the rule that stopped the operation. A <see langword="null"/> or blank message becomes <c>"A business rule was violated."</c>.</param>
public record DomainError(string Message) : IResult
{
    private const string DefaultMessage = "A business rule was violated.";

    /// <summary>
    /// Gets a description of the rule that stopped the operation. Never <see langword="null"/> or blank: defaults to <c>"A business rule was violated."</c>.
    /// </summary>
    public string Message { get; init => field = OrDefault(value); } = OrDefault(Message);

    private static string OrDefault(string? message) => string.IsNullOrWhiteSpace(message) ? DefaultMessage : message;

    /// <inheritdoc/>
    /// <remarks>Sealed, so that <see cref="DomainError{T}"/> uses the same format.</remarks>
    public sealed override string ToString() => $"DomainError: {Message}";
}

/// <summary>
/// Represents an operation that failed because of an unexpected fault.
/// </summary>
/// <param name="Error">The details of the fault.</param>
public record InternalError(Error Error) : IResult
{
    /// <inheritdoc/>
    /// <remarks>Sealed, so that <see cref="InternalError{T}"/> uses the same format.</remarks>
    public sealed override string ToString() => $"InternalError: {Error}";
}

/// <summary>
/// Represents an operation whose input is not valid.
/// </summary>
/// <param name="ValidationState">The validation errors, grouped by property name.</param>
/// <remarks>
/// The result holds <paramref name="ValidationState"/> itself, not a copy. Do not change the state after creating
/// the result.
/// </remarks>
public record Invalid(ValidationState ValidationState) : IResult
{
    /// <inheritdoc/>
    /// <remarks>
    /// Sealed, so that <see cref="Invalid{T}"/> uses the same format. Prints each error on one line as
    /// <c>Property: message</c>, separated by <c>"; "</c>.
    /// </remarks>
    public sealed override string ToString()
        => ValidationState.HasErrors
            ? $"Invalid: {string.Join("; ", ValidationState.Errors.SelectMany(kvp => kvp.Value.Select(error => $"{kvp.Key}: {error.Message}")))}"
            : "Invalid";
}

/// <summary>
/// Represents an operation whose requested data does not exist.
/// </summary>
public record NotFound : IResult
{
    /// <inheritdoc/>
    /// <remarks>Sealed, so that <see cref="NotFound{T}"/> uses the same format.</remarks>
    public sealed override string ToString() => "NotFound";
}

/// <summary>
/// Provides static factory methods for creating <see cref="IResult"/> instances.
/// </summary>
public static class Result
{
    /// <summary>
    /// Creates a <see cref="Results.Success"/> result.
    /// </summary>
    /// <returns>A success.</returns>
    public static IResult Success() => new Success();

    /// <summary>
    /// Creates a <see cref="Success{T}"/> result that carries <paramref name="value"/>.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="value">The value of the successful operation.</param>
    /// <returns>A success.</returns>
    public static IResult<T> Success<T>(T value) => new Success<T>(value);

    /// <summary>
    /// Creates a <see cref="Results.Canceled"/> result.
    /// </summary>
    /// <returns>A canceled result.</returns>
    public static IResult Canceled() => new Canceled();

    /// <summary>
    /// Creates a <see cref="Results.Conflict"/> result.
    /// </summary>
    /// <param name="message">A description of the conflict.</param>
    /// <returns>A conflict.</returns>
    public static IResult Conflict(string message) => new Conflict(message);

    /// <summary>
    /// Creates a <see cref="Results.DomainError"/> result.
    /// </summary>
    /// <param name="message">A description of the rule that stopped the operation.</param>
    /// <returns>A domain error.</returns>
    public static IResult DomainError(string message) => new DomainError(message);

    /// <summary>
    /// Creates an <see cref="Results.InternalError"/> result.
    /// </summary>
    /// <param name="error">The details of the fault.</param>
    /// <returns>An internal error.</returns>
    public static IResult InternalError(Error error) => new InternalError(error);

    /// <summary>
    /// Creates an <see cref="Results.InternalError"/> result with an <see cref="Error"/> that has this message
    /// and the default code.
    /// </summary>
    /// <param name="message">A description of the fault.</param>
    /// <returns>An internal error.</returns>
    public static IResult InternalError(string message) => new InternalError(new Error(message));

    /// <summary>
    /// Creates an <see cref="Results.InternalError"/> result with an <see cref="Error"/> created from
    /// <paramref name="exception"/>, using the exception type name as the code.
    /// </summary>
    /// <param name="exception">The exception that caused the fault.</param>
    /// <returns>An internal error.</returns>
    public static IResult InternalError(Exception exception) => new InternalError(new Error(exception));

    /// <summary>
    /// Creates an <see cref="Results.Invalid"/> result.
    /// </summary>
    /// <param name="state">The validation errors.</param>
    /// <returns>An invalid result.</returns>
    public static IResult Invalid(ValidationState state) => new Invalid(state);

    /// <summary>
    /// Creates a <see cref="Results.NotFound"/> result.
    /// </summary>
    /// <returns>A not-found result.</returns>
    public static IResult NotFound() => new NotFound();
}
