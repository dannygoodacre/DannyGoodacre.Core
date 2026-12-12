namespace DannyGoodacre.Results;

/// <summary>
/// Provides extension methods for <see cref="IResult"/>.
/// </summary>
public static class ResultExtensions
{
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
        /// <exception cref="InvalidOperationException">
        /// Thrown when attempting to map a successful result (<see cref="ISuccessResult"/>).
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// Thrown when the result is an unrecognized failure implementation.
        /// </exception>
        public IResult<TOut> MapFailure<TOut>()
            => result switch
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

    extension<T>(IResult<T> result)
    {
        /// <summary>
        /// Runs <paramref name="map"/> on the value of a successful result and wraps what it returns in a
        /// <see cref="Success{T}"/>. A failure is converted with <see cref="MapFailure{TOut}"/> and <paramref name="map"/> does not run.
        /// </summary>
        /// <typeparam name="TOut">The type of the value <paramref name="map"/> returns.</typeparam>
        /// <param name="map">A step that cannot fail.</param>
        /// <remarks>An exception thrown by <paramref name="map"/> is not caught.</remarks>
        public IResult<TOut> Map<TOut>(Func<T, TOut> map)
            => result is ISuccessValue<T> { Value: var value }
                ? new Success<TOut>(map(value))
                : result.MapFailure<TOut>();

        /// <summary>
        /// Runs <paramref name="bind"/> on the value of a successful result and returns its result. A failure is
        /// converted with <see cref="MapFailure{TOut}"/> and <paramref name="bind"/> does not run.
        /// </summary>
        /// <typeparam name="TOut">The value type of the result <paramref name="bind"/> returns.</typeparam>
        /// <param name="bind">A step that can fail.</param>
        /// <remarks>An exception thrown by <paramref name="bind"/> is not caught.</remarks>
        public IResult<TOut> Bind<TOut>(Func<T, IResult<TOut>> bind)
            => result is ISuccessValue<T> { Value: var value }
                ? bind(value)
                : result.MapFailure<TOut>();

        /// <summary>
        /// Runs the asynchronous <paramref name="map"/> on the value of a successful result and wraps what it returns
        /// in a <see cref="Success{T}"/>. A failure is converted with <see cref="MapFailure{TOut}"/> and
        /// <paramref name="map"/> does not run.
        /// </summary>
        /// <typeparam name="TOut">The type of the value <paramref name="map"/> returns.</typeparam>
        /// <param name="map">An asynchronous step that cannot fail.</param>
        /// <remarks>An exception thrown by <paramref name="map"/> is not caught.</remarks>
        public async Task<IResult<TOut>> MapAsync<TOut>(Func<T, Task<TOut>> map)
            => result is ISuccessValue<T> { Value: var value }
                ? new Success<TOut>(await map(value))
                : result.MapFailure<TOut>();

        /// <summary>
        /// Runs the asynchronous <paramref name="bind"/> on the value of a successful result and returns its result.
        /// A failure is converted with <see cref="MapFailure{TOut}"/> and <paramref name="bind"/> does not run.
        /// </summary>
        /// <typeparam name="TOut">The value type of the result <paramref name="bind"/> returns.</typeparam>
        /// <param name="bind">An asynchronous step that can fail.</param>
        /// <remarks>An exception thrown by <paramref name="bind"/> is not caught.</remarks>
        public async Task<IResult<TOut>> BindAsync<TOut>(Func<T, Task<IResult<TOut>>> bind)
            => result is ISuccessValue<T> { Value: var value }
                ? await bind(value)
                : result.MapFailure<TOut>();
    }

    extension<T>(Task<IResult<T>> resultTask)
    {
        /// <summary>
        /// Awaits the result, then behaves like <c>Map</c>: runs <paramref name="map"/> on the value of a
        /// successful result, and converts a failure with <see cref="MapFailure{TOut}"/>.
        /// </summary>
        /// <typeparam name="TOut">The type of the value <paramref name="map"/> returns.</typeparam>
        /// <param name="map">A step that cannot fail.</param>
        /// <remarks>An exception thrown by <paramref name="map"/> or by the awaited task is not caught.</remarks>
        public async Task<IResult<TOut>> MapAsync<TOut>(Func<T, TOut> map)
            => (await resultTask).Map(map);

        /// <summary>
        /// Awaits the result, then behaves like <c>Bind</c>: runs <paramref name="bind"/> on the value of a
        /// successful result, and converts a failure with <see cref="MapFailure{TOut}"/>.
        /// </summary>
        /// <typeparam name="TOut">The value type of the result <paramref name="bind"/> returns.</typeparam>
        /// <param name="bind">A step that can fail.</param>
        /// <remarks>An exception thrown by <paramref name="bind"/> or by the awaited task is not caught.</remarks>
        public async Task<IResult<TOut>> BindAsync<TOut>(Func<T, IResult<TOut>> bind)
            => (await resultTask).Bind(bind);

        /// <summary>
        /// Awaits the result, then runs the asynchronous <paramref name="map"/> on the value of a successful result
        /// and wraps what it returns in a <see cref="Success{T}"/>. A failure is converted with
        /// <see cref="MapFailure{TOut}"/>.
        /// </summary>
        /// <typeparam name="TOut">The type of the value <paramref name="map"/> returns.</typeparam>
        /// <param name="map">An asynchronous step that cannot fail.</param>
        /// <remarks>An exception thrown by <paramref name="map"/> or by the awaited task is not caught.</remarks>
        public async Task<IResult<TOut>> MapAsync<TOut>(Func<T, Task<TOut>> map)
            => await (await resultTask).MapAsync(map);

        /// <summary>
        /// Awaits the result, then runs the asynchronous <paramref name="bind"/> on the value of a successful result
        /// and returns its result. A failure is converted with <see cref="MapFailure{TOut}"/>.
        /// </summary>
        /// <typeparam name="TOut">The value type of the result <paramref name="bind"/> returns.</typeparam>
        /// <param name="bind">An asynchronous step that can fail.</param>
        /// <remarks>An exception thrown by <paramref name="bind"/> or by the awaited task is not caught.</remarks>
        public async Task<IResult<TOut>> BindAsync<TOut>(Func<T, Task<IResult<TOut>>> bind)
            => await (await resultTask).BindAsync(bind);
    }
}
