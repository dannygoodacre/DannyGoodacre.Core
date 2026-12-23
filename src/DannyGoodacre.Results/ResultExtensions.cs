using System.Diagnostics.CodeAnalysis;

namespace DannyGoodacre.Results;

/// <summary>
/// Provides extension methods for <see cref="IResult"/>.
/// </summary>
public static class ResultExtensions
{
    /// <param name="result">The result to convert.</param>
    extension(IResult result)
    {
        /// <summary>
        /// Converts a non-success <see cref="IResult"/> into a strongly-typed failure
        /// <see cref="IResult{TOut}"/> carrying the original failure metadata.
        /// </summary>
        /// <typeparam name="TOut">The underlying value type of the target result.</typeparam>
        /// <returns>
        /// A new <see cref="IResult{TOut}"/> failure instance corresponding to the original failure state.
        /// </returns>
        /// <exception cref="ArgumentNullException">The result is <see langword="null"/>.</exception>
        /// <exception cref="InvalidOperationException">
        /// Thrown when attempting to map a successful result (<see cref="ISuccessResult"/>).
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// Thrown when the result is an unrecognized failure implementation.
        /// </exception>
        public IResult<TOut> MapFailure<TOut>()
            => (result ?? throw new ArgumentNullException(nameof(result))) switch
            {
                Canceled => new Canceled<TOut>(),
                Conflict conflict => new Conflict<TOut>(conflict.Message),
                DomainError domainError => new DomainError<TOut>(domainError.Message),
                InternalError internalError => new InternalError<TOut>(internalError.Error),
                Invalid invalid => new Invalid<TOut>(invalid.ValidationState),
                NotFound => new NotFound<TOut>(),

                ISuccessResult => throw new InvalidOperationException("Cannot map a successful result to a failure."),

                _ => throw new ArgumentOutOfRangeException(nameof(result), $"Unsupported result type '{result.GetType().Name}'.")
            };
    }

    /// <typeparam name="T">The value type of the result.</typeparam>
    /// <param name="result">The result to read.</param>
    extension<T>(IResult<T> result)
    {
        /// <summary>
        /// Gets the value of a successful result, or converts a failure with <see cref="MapFailure{TOut}"/> so a method
        /// that returns <see cref="IResult{TOut}"/> can return it.
        /// </summary>
        /// <typeparam name="TOut">
        /// The value type of the failure to return. It is inferred from an explicitly typed <paramref name="failure"/>,
        /// such as <c>out IResult&lt;Order&gt;? failure</c>.
        /// </typeparam>
        /// <param name="value">The value of the result if it is a success; otherwise the default value.</param>
        /// <param name="failure">The failure as an <see cref="IResult{TOut}"/> if the result is a failure; otherwise <see langword="null"/>.</param>
        /// <returns><see langword="true"/> if the result is a success; otherwise <see langword="false"/>.</returns>
        /// <exception cref="ArgumentNullException">The result is <see langword="null"/>.</exception>
        /// <exception cref="InvalidOperationException">
        /// The result is an <see cref="ISuccessResult"/> that is not an <see cref="ISuccessValue{T}"/>.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">The result is an unrecognized failure implementation.</exception>
        public bool TryGetValue<TOut>([MaybeNullWhen(false)] out T value, [NotNullWhen(false)] out IResult<TOut>? failure)
        {
            ArgumentNullException.ThrowIfNull(result);

            if (result is ISuccessValue<T> { Value: var successValue })
            {
                value = successValue;
                failure = null;

                return true;
            }

            value = default;
            failure = result.MapFailure<TOut>();

            return false;
        }
    }
}
