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

        /// <summary>
        /// Runs <paramref name="action"/> on the value of a successful result and returns the same result.
        /// A failure is returned unchanged and <paramref name="action"/> does not run.
        /// </summary>
        /// <param name="action">A side effect that uses the value.</param>
        /// <remarks>
        /// An exception thrown by <paramref name="action"/> is not caught. Do not pass an <c>async</c> lambda: it is not
        /// awaited. Use <c>TapAsync</c> instead.
        /// </remarks>
        public IResult<T> Tap(Action<T> action)
        {
            if (result is ISuccessValue<T> { Value: var value })
            {
                action(value);
            }

            return result;
        }

        /// <summary>
        /// Returns the result of <paramref name="onFailure"/> when the value of a successful result does not satisfy
        /// <paramref name="predicate"/>; otherwise returns the same result. A failure is returned unchanged and
        /// <paramref name="predicate"/> does not run.
        /// </summary>
        /// <param name="predicate">The rule the value must satisfy.</param>
        /// <param name="onFailure">
        /// Creates the failure to return when the rule is not satisfied. It must return a failure, because its result is
        /// returned without being checked.
        /// </param>
        /// <remarks>An exception thrown by <paramref name="predicate"/> or <paramref name="onFailure"/> is not caught.</remarks>
        public IResult<T> Ensure(Func<T, bool> predicate, Func<T, IResult<T>> onFailure)
            => result is ISuccessValue<T> { Value: var value } && !predicate(value)
                ? onFailure(value)
                : result;

        /// <summary>
        /// Runs the asynchronous <paramref name="action"/> on the value of a successful result and returns the same result.
        /// A failure is returned unchanged and <paramref name="action"/> does not run.
        /// </summary>
        /// <param name="action">An asynchronous side effect that uses the value.</param>
        /// <remarks>An exception thrown by <paramref name="action"/> is not caught.</remarks>
        public async Task<IResult<T>> TapAsync(Func<T, Task> action)
        {
            if (result is ISuccessValue<T> { Value: var value })
            {
                await action(value);
            }

            return result;
        }

        /// <summary>
        /// Returns the result of <paramref name="onFailure"/> when the value of a successful result does not satisfy
        /// the asynchronous <paramref name="predicate"/>; otherwise returns the same result. A failure is returned
        /// unchanged and <paramref name="predicate"/> does not run.
        /// </summary>
        /// <param name="predicate">The asynchronous rule the value must satisfy.</param>
        /// <param name="onFailure">
        /// Creates the failure to return when the rule is not satisfied. It must return a failure, because its result is
        /// returned without being checked.
        /// </param>
        /// <remarks>An exception thrown by <paramref name="predicate"/> or <paramref name="onFailure"/> is not caught.</remarks>
        public async Task<IResult<T>> EnsureAsync(Func<T, Task<bool>> predicate, Func<T, IResult<T>> onFailure)
            => result is ISuccessValue<T> { Value: var value } && !await predicate(value)
                ? onFailure(value)
                : result;

        /// <summary>
        /// Runs <paramref name="next"/> on the value of a successful result and returns its result. A failure is
        /// returned unchanged and <paramref name="next"/> does not run.
        /// </summary>
        /// <param name="next">A step that returns a result without a value, such as saving changes.</param>
        /// <remarks>An exception thrown by <paramref name="next"/> is not caught.</remarks>
        public IResult Then(Func<T, IResult> next)
            => result is ISuccessValue<T> { Value: var value }
                ? next(value)
                : result;

        /// <summary>
        /// Runs the asynchronous <paramref name="next"/> on the value of a successful result and returns its result.
        /// A failure is returned unchanged and <paramref name="next"/> does not run.
        /// </summary>
        /// <param name="next">An asynchronous step that returns a result without a value.</param>
        /// <remarks>An exception thrown by <paramref name="next"/> is not caught.</remarks>
        public async Task<IResult> ThenAsync(Func<T, Task<IResult>> next)
            => result is ISuccessValue<T> { Value: var value }
                ? await next(value)
                : result;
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

        /// <summary>
        /// Awaits the result, then behaves like <c>Tap</c>: runs <paramref name="action"/> on the value of a
        /// successful result and returns the same result.
        /// </summary>
        /// <param name="action">A side effect that uses the value.</param>
        /// <remarks>
        /// An exception thrown by <paramref name="action"/> or by the awaited task is not caught. A lambda that returns a
        /// <see cref="ValueTask"/> uses this overload and is not awaited; await it inside an <c>async</c> lambda instead.
        /// </remarks>
        public async Task<IResult<T>> TapAsync(Action<T> action)
            => (await resultTask).Tap(action);

        /// <summary>
        /// Awaits the result, then runs the asynchronous <paramref name="action"/> on the value of a successful
        /// result and returns the same result.
        /// </summary>
        /// <param name="action">An asynchronous side effect that uses the value.</param>
        /// <remarks>An exception thrown by <paramref name="action"/> or by the awaited task is not caught.</remarks>
        public async Task<IResult<T>> TapAsync(Func<T, Task> action)
            => await (await resultTask).TapAsync(action);

        /// <summary>
        /// Awaits the result, then behaves like <c>Ensure</c>: returns the result of <paramref name="onFailure"/>
        /// when the value of a successful result does not satisfy <paramref name="predicate"/>.
        /// </summary>
        /// <param name="predicate">The rule the value must satisfy.</param>
        /// <param name="onFailure">
        /// Creates the failure to return when the rule is not satisfied. It must return a failure, because its result is
        /// returned without being checked.
        /// </param>
        /// <remarks>An exception thrown by <paramref name="predicate"/>, <paramref name="onFailure"/> or the awaited task is not caught.</remarks>
        public async Task<IResult<T>> EnsureAsync(Func<T, bool> predicate, Func<T, IResult<T>> onFailure)
            => (await resultTask).Ensure(predicate, onFailure);

        /// <summary>
        /// Awaits the result, then returns the result of <paramref name="onFailure"/> when the value of a successful
        /// result does not satisfy the asynchronous <paramref name="predicate"/>.
        /// </summary>
        /// <param name="predicate">The asynchronous rule the value must satisfy.</param>
        /// <param name="onFailure">
        /// Creates the failure to return when the rule is not satisfied. It must return a failure, because its result is
        /// returned without being checked.
        /// </param>
        /// <remarks>An exception thrown by <paramref name="predicate"/>, <paramref name="onFailure"/> or the awaited task is not caught.</remarks>
        public async Task<IResult<T>> EnsureAsync(Func<T, Task<bool>> predicate, Func<T, IResult<T>> onFailure)
            => await (await resultTask).EnsureAsync(predicate, onFailure);

        /// <summary>
        /// Awaits the result, then behaves like <c>Then</c>: runs <paramref name="next"/> on the value of a
        /// successful result and returns its result.
        /// </summary>
        /// <param name="next">A step that returns a result without a value.</param>
        /// <remarks>An exception thrown by <paramref name="next"/> or by the awaited task is not caught.</remarks>
        public async Task<IResult> ThenAsync(Func<T, IResult> next)
            => (await resultTask).Then(next);

        /// <summary>
        /// Awaits the result, then runs the asynchronous <paramref name="next"/> on the value of a successful result
        /// and returns its result.
        /// </summary>
        /// <param name="next">An asynchronous step that returns a result without a value.</param>
        /// <remarks>An exception thrown by <paramref name="next"/> or by the awaited task is not caught.</remarks>
        public async Task<IResult> ThenAsync(Func<T, Task<IResult>> next)
            => await (await resultTask).ThenAsync(next);
    }
}
