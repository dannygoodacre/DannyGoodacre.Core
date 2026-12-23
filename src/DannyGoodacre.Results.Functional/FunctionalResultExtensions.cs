namespace DannyGoodacre.Results;

/// <summary>
/// Provides extension methods for chaining steps on <see cref="IResult{T}"/>.
/// </summary>
public static class FunctionalResultExtensions
{
    /// <typeparam name="T">The value type of the result.</typeparam>
    /// <param name="result">The result of the previous step.</param>
    extension<T>(IResult<T> result)
    {
        /// <summary>
        /// Runs <paramref name="map"/> on the value of a successful result and wraps what it returns in a
        /// <see cref="Success{T}"/>. A failure is converted with <see cref="ResultExtensions.MapFailure{TOut}"/> and <paramref name="map"/> does not run.
        /// </summary>
        /// <typeparam name="TOut">The type of the value <paramref name="map"/> returns.</typeparam>
        /// <param name="map">A step that cannot fail.</param>
        /// <returns>A <see cref="Success{T}"/> with the value <paramref name="map"/> returns, or the failure converted to the new value type.</returns>
        /// <remarks>An exception thrown by <paramref name="map"/> is not caught.</remarks>
        /// <exception cref="ArgumentNullException">The result or a delegate is <see langword="null"/>. Thrown when the method is called, before any delegate runs or task is awaited.</exception>
        public IResult<TOut> Map<TOut>(Func<T, TOut> map)
        {
            ArgumentNullException.ThrowIfNull(result);
            ArgumentNullException.ThrowIfNull(map);

            return result is ISuccessValue<T> { Value: var value }
                ? new Success<TOut>(map(value))
                : result.MapFailure<TOut>();
        }

        /// <summary>
        /// Runs <paramref name="bind"/> on the value of a successful result and returns its result. A failure is
        /// converted with <see cref="ResultExtensions.MapFailure{TOut}"/> and <paramref name="bind"/> does not run.
        /// </summary>
        /// <typeparam name="TOut">The value type of the result <paramref name="bind"/> returns.</typeparam>
        /// <param name="bind">A step that can fail.</param>
        /// <returns>The result of <paramref name="bind"/>, or the failure converted to the new value type.</returns>
        /// <remarks>An exception thrown by <paramref name="bind"/> is not caught.</remarks>
        /// <exception cref="ArgumentNullException">The result or a delegate is <see langword="null"/>. Thrown when the method is called, before any delegate runs or task is awaited.</exception>
        public IResult<TOut> Bind<TOut>(Func<T, IResult<TOut>> bind)
        {
            ArgumentNullException.ThrowIfNull(result);
            ArgumentNullException.ThrowIfNull(bind);

            return result is ISuccessValue<T> { Value: var value }
                ? bind(value)
                : result.MapFailure<TOut>();
        }

        /// <summary>
        /// Runs the asynchronous <paramref name="map"/> on the value of a successful result and wraps what it returns
        /// in a <see cref="Success{T}"/>. A failure is converted with <see cref="ResultExtensions.MapFailure{TOut}"/> and
        /// <paramref name="map"/> does not run.
        /// </summary>
        /// <typeparam name="TOut">The type of the value <paramref name="map"/> returns.</typeparam>
        /// <param name="map">An asynchronous step that cannot fail.</param>
        /// <returns>A task that produces a <see cref="Success{T}"/> with the value <paramref name="map"/> returns, or the failure converted to the new value type.</returns>
        /// <remarks>An exception thrown by <paramref name="map"/> is not caught.</remarks>
        /// <exception cref="ArgumentNullException">The result or a delegate is <see langword="null"/>. Thrown when the method is called, before any delegate runs or task is awaited.</exception>
        public Task<IResult<TOut>> MapAsync<TOut>(Func<T, Task<TOut>> map)
        {
            ArgumentNullException.ThrowIfNull(result);
            ArgumentNullException.ThrowIfNull(map);

            return MapAsyncCore(result, map);
        }

        /// <summary>
        /// Runs the asynchronous <paramref name="bind"/> on the value of a successful result and returns its result.
        /// A failure is converted with <see cref="ResultExtensions.MapFailure{TOut}"/> and <paramref name="bind"/> does not run.
        /// </summary>
        /// <typeparam name="TOut">The value type of the result <paramref name="bind"/> returns.</typeparam>
        /// <param name="bind">An asynchronous step that can fail.</param>
        /// <returns>A task that produces the result of <paramref name="bind"/>, or the failure converted to the new value type.</returns>
        /// <remarks>An exception thrown by <paramref name="bind"/> is not caught.</remarks>
        /// <exception cref="ArgumentNullException">The result or a delegate is <see langword="null"/>. Thrown when the method is called, before any delegate runs or task is awaited.</exception>
        public Task<IResult<TOut>> BindAsync<TOut>(Func<T, Task<IResult<TOut>>> bind)
        {
            ArgumentNullException.ThrowIfNull(result);
            ArgumentNullException.ThrowIfNull(bind);

            return BindAsyncCore(result, bind);
        }

        /// <summary>
        /// Runs <paramref name="action"/> on the value of a successful result and returns the same result.
        /// A failure is returned unchanged and <paramref name="action"/> does not run.
        /// </summary>
        /// <param name="action">A side effect that uses the value.</param>
        /// <returns>The same result.</returns>
        /// <remarks>
        /// An exception thrown by <paramref name="action"/> is not caught. Do not pass an <c>async</c> lambda: it is not
        /// awaited. Use <c>TapAsync</c> instead.
        /// </remarks>
        /// <exception cref="ArgumentNullException">The result or a delegate is <see langword="null"/>. Thrown when the method is called, before any delegate runs or task is awaited.</exception>
        public IResult<T> Tap(Action<T> action)
        {
            ArgumentNullException.ThrowIfNull(result);
            ArgumentNullException.ThrowIfNull(action);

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
        /// <returns>The result of <paramref name="onFailure"/> if the value does not satisfy <paramref name="predicate"/>; otherwise the same result.</returns>
        /// <remarks>An exception thrown by <paramref name="predicate"/> or <paramref name="onFailure"/> is not caught.</remarks>
        /// <exception cref="ArgumentNullException">The result or a delegate is <see langword="null"/>. Thrown when the method is called, before any delegate runs or task is awaited.</exception>
        public IResult<T> Ensure(Func<T, bool> predicate, Func<T, IResult<T>> onFailure)
        {
            ArgumentNullException.ThrowIfNull(result);
            ArgumentNullException.ThrowIfNull(predicate);
            ArgumentNullException.ThrowIfNull(onFailure);

            return result is ISuccessValue<T> { Value: var value } && !predicate(value)
                ? onFailure(value)
                : result;
        }

        /// <summary>
        /// Runs the asynchronous <paramref name="action"/> on the value of a successful result and returns the same result.
        /// A failure is returned unchanged and <paramref name="action"/> does not run.
        /// </summary>
        /// <param name="action">An asynchronous side effect that uses the value.</param>
        /// <returns>A task that produces the same result.</returns>
        /// <remarks>An exception thrown by <paramref name="action"/> is not caught.</remarks>
        /// <exception cref="ArgumentNullException">The result or a delegate is <see langword="null"/>. Thrown when the method is called, before any delegate runs or task is awaited.</exception>
        public Task<IResult<T>> TapAsync(Func<T, Task> action)
        {
            ArgumentNullException.ThrowIfNull(result);
            ArgumentNullException.ThrowIfNull(action);

            return TapAsyncCore(result, action);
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
        /// <returns>A task that produces the result of <paramref name="onFailure"/> if the value does not satisfy <paramref name="predicate"/>; otherwise the same result.</returns>
        /// <remarks>An exception thrown by <paramref name="predicate"/> or <paramref name="onFailure"/> is not caught.</remarks>
        /// <exception cref="ArgumentNullException">The result or a delegate is <see langword="null"/>. Thrown when the method is called, before any delegate runs or task is awaited.</exception>
        public Task<IResult<T>> EnsureAsync(Func<T, Task<bool>> predicate, Func<T, IResult<T>> onFailure)
        {
            ArgumentNullException.ThrowIfNull(result);
            ArgumentNullException.ThrowIfNull(predicate);
            ArgumentNullException.ThrowIfNull(onFailure);

            return EnsureAsyncCore(result, predicate, onFailure);
        }

        /// <summary>
        /// Runs <paramref name="next"/> on the value of a successful result and returns its result. A failure is
        /// returned unchanged and <paramref name="next"/> does not run.
        /// </summary>
        /// <param name="next">A step that returns a result without a value, such as saving changes.</param>
        /// <returns>The result of <paramref name="next"/>, or the same failure.</returns>
        /// <remarks>An exception thrown by <paramref name="next"/> is not caught.</remarks>
        /// <exception cref="ArgumentNullException">The result or a delegate is <see langword="null"/>. Thrown when the method is called, before any delegate runs or task is awaited.</exception>
        public IResult Then(Func<T, IResult> next)
        {
            ArgumentNullException.ThrowIfNull(result);
            ArgumentNullException.ThrowIfNull(next);

            return result is ISuccessValue<T> { Value: var value }
                ? next(value)
                : result;
        }

        /// <summary>
        /// Runs the asynchronous <paramref name="next"/> on the value of a successful result and returns its result.
        /// A failure is returned unchanged and <paramref name="next"/> does not run.
        /// </summary>
        /// <param name="next">An asynchronous step that returns a result without a value.</param>
        /// <returns>A task that produces the result of <paramref name="next"/>, or the same failure.</returns>
        /// <remarks>An exception thrown by <paramref name="next"/> is not caught.</remarks>
        /// <exception cref="ArgumentNullException">The result or a delegate is <see langword="null"/>. Thrown when the method is called, before any delegate runs or task is awaited.</exception>
        public Task<IResult> ThenAsync(Func<T, Task<IResult>> next)
        {
            ArgumentNullException.ThrowIfNull(result);
            ArgumentNullException.ThrowIfNull(next);

            return ThenAsyncCore(result, next);
        }
    }

    /// <typeparam name="T">The value type of the result.</typeparam>
    /// <param name="resultTask">The task that produces the result of the previous step.</param>
    extension<T>(Task<IResult<T>> resultTask)
    {
        /// <summary>
        /// Awaits the result, then behaves like <c>Map</c>: runs <paramref name="map"/> on the value of a
        /// successful result, and converts a failure with <see cref="ResultExtensions.MapFailure{TOut}"/>.
        /// </summary>
        /// <typeparam name="TOut">The type of the value <paramref name="map"/> returns.</typeparam>
        /// <param name="map">A step that cannot fail.</param>
        /// <returns>A task that produces a <see cref="Success{T}"/> with the value <paramref name="map"/> returns, or the failure converted to the new value type.</returns>
        /// <remarks>An exception thrown by <paramref name="map"/> or by the awaited task is not caught.</remarks>
        /// <exception cref="ArgumentNullException">The result or a delegate is <see langword="null"/>. Thrown when the method is called, before any delegate runs or task is awaited.</exception>
        public Task<IResult<TOut>> MapAsync<TOut>(Func<T, TOut> map)
        {
            ArgumentNullException.ThrowIfNull(resultTask);
            ArgumentNullException.ThrowIfNull(map);

            return AwaitThen(resultTask, result => result.Map(map));
        }

        /// <summary>
        /// Awaits the result, then behaves like <c>Bind</c>: runs <paramref name="bind"/> on the value of a
        /// successful result, and converts a failure with <see cref="ResultExtensions.MapFailure{TOut}"/>.
        /// </summary>
        /// <typeparam name="TOut">The value type of the result <paramref name="bind"/> returns.</typeparam>
        /// <param name="bind">A step that can fail.</param>
        /// <returns>A task that produces the result of <paramref name="bind"/>, or the failure converted to the new value type.</returns>
        /// <remarks>An exception thrown by <paramref name="bind"/> or by the awaited task is not caught.</remarks>
        /// <exception cref="ArgumentNullException">The result or a delegate is <see langword="null"/>. Thrown when the method is called, before any delegate runs or task is awaited.</exception>
        public Task<IResult<TOut>> BindAsync<TOut>(Func<T, IResult<TOut>> bind)
        {
            ArgumentNullException.ThrowIfNull(resultTask);
            ArgumentNullException.ThrowIfNull(bind);

            return AwaitThen(resultTask, result => result.Bind(bind));
        }

        /// <summary>
        /// Awaits the result, then runs the asynchronous <paramref name="map"/> on the value of a successful result
        /// and wraps what it returns in a <see cref="Success{T}"/>. A failure is converted with
        /// <see cref="ResultExtensions.MapFailure{TOut}"/>.
        /// </summary>
        /// <typeparam name="TOut">The type of the value <paramref name="map"/> returns.</typeparam>
        /// <param name="map">An asynchronous step that cannot fail.</param>
        /// <returns>A task that produces a <see cref="Success{T}"/> with the value <paramref name="map"/> returns, or the failure converted to the new value type.</returns>
        /// <remarks>An exception thrown by <paramref name="map"/> or by the awaited task is not caught.</remarks>
        /// <exception cref="ArgumentNullException">The result or a delegate is <see langword="null"/>. Thrown when the method is called, before any delegate runs or task is awaited.</exception>
        public Task<IResult<TOut>> MapAsync<TOut>(Func<T, Task<TOut>> map)
        {
            ArgumentNullException.ThrowIfNull(resultTask);
            ArgumentNullException.ThrowIfNull(map);

            return AwaitThenAsync(resultTask, result => result.MapAsync(map));
        }

        /// <summary>
        /// Awaits the result, then runs the asynchronous <paramref name="bind"/> on the value of a successful result
        /// and returns its result. A failure is converted with <see cref="ResultExtensions.MapFailure{TOut}"/>.
        /// </summary>
        /// <typeparam name="TOut">The value type of the result <paramref name="bind"/> returns.</typeparam>
        /// <param name="bind">An asynchronous step that can fail.</param>
        /// <returns>A task that produces the result of <paramref name="bind"/>, or the failure converted to the new value type.</returns>
        /// <remarks>An exception thrown by <paramref name="bind"/> or by the awaited task is not caught.</remarks>
        /// <exception cref="ArgumentNullException">The result or a delegate is <see langword="null"/>. Thrown when the method is called, before any delegate runs or task is awaited.</exception>
        public Task<IResult<TOut>> BindAsync<TOut>(Func<T, Task<IResult<TOut>>> bind)
        {
            ArgumentNullException.ThrowIfNull(resultTask);
            ArgumentNullException.ThrowIfNull(bind);

            return AwaitThenAsync(resultTask, result => result.BindAsync(bind));
        }

        /// <summary>
        /// Awaits the result, then behaves like <c>Tap</c>: runs <paramref name="action"/> on the value of a
        /// successful result and returns the same result.
        /// </summary>
        /// <param name="action">A side effect that uses the value.</param>
        /// <returns>A task that produces the same result.</returns>
        /// <remarks>
        /// An exception thrown by <paramref name="action"/> or by the awaited task is not caught. A lambda that returns a
        /// <see cref="ValueTask"/> uses this overload and is not awaited; await it inside an <c>async</c> lambda instead.
        /// </remarks>
        /// <exception cref="ArgumentNullException">The result or a delegate is <see langword="null"/>. Thrown when the method is called, before any delegate runs or task is awaited.</exception>
        public Task<IResult<T>> TapAsync(Action<T> action)
        {
            ArgumentNullException.ThrowIfNull(resultTask);
            ArgumentNullException.ThrowIfNull(action);

            return AwaitThen(resultTask, result => result.Tap(action));
        }

        /// <summary>
        /// Awaits the result, then runs the asynchronous <paramref name="action"/> on the value of a successful
        /// result and returns the same result.
        /// </summary>
        /// <param name="action">An asynchronous side effect that uses the value.</param>
        /// <returns>A task that produces the same result.</returns>
        /// <remarks>An exception thrown by <paramref name="action"/> or by the awaited task is not caught.</remarks>
        /// <exception cref="ArgumentNullException">The result or a delegate is <see langword="null"/>. Thrown when the method is called, before any delegate runs or task is awaited.</exception>
        public Task<IResult<T>> TapAsync(Func<T, Task> action)
        {
            ArgumentNullException.ThrowIfNull(resultTask);
            ArgumentNullException.ThrowIfNull(action);

            return AwaitThenAsync(resultTask, result => result.TapAsync(action));
        }

        /// <summary>
        /// Awaits the result, then behaves like <c>Ensure</c>: returns the result of <paramref name="onFailure"/>
        /// when the value of a successful result does not satisfy <paramref name="predicate"/>.
        /// </summary>
        /// <param name="predicate">The rule the value must satisfy.</param>
        /// <param name="onFailure">
        /// Creates the failure to return when the rule is not satisfied. It must return a failure, because its result is
        /// returned without being checked.
        /// </param>
        /// <returns>A task that produces the result of <paramref name="onFailure"/> if the value does not satisfy <paramref name="predicate"/>; otherwise the same result.</returns>
        /// <remarks>An exception thrown by <paramref name="predicate"/>, <paramref name="onFailure"/> or the awaited task is not caught.</remarks>
        /// <exception cref="ArgumentNullException">The result or a delegate is <see langword="null"/>. Thrown when the method is called, before any delegate runs or task is awaited.</exception>
        public Task<IResult<T>> EnsureAsync(Func<T, bool> predicate, Func<T, IResult<T>> onFailure)
        {
            ArgumentNullException.ThrowIfNull(resultTask);
            ArgumentNullException.ThrowIfNull(predicate);
            ArgumentNullException.ThrowIfNull(onFailure);

            return AwaitThen(resultTask, result => result.Ensure(predicate, onFailure));
        }

        /// <summary>
        /// Awaits the result, then returns the result of <paramref name="onFailure"/> when the value of a successful
        /// result does not satisfy the asynchronous <paramref name="predicate"/>.
        /// </summary>
        /// <param name="predicate">The asynchronous rule the value must satisfy.</param>
        /// <param name="onFailure">
        /// Creates the failure to return when the rule is not satisfied. It must return a failure, because its result is
        /// returned without being checked.
        /// </param>
        /// <returns>A task that produces the result of <paramref name="onFailure"/> if the value does not satisfy <paramref name="predicate"/>; otherwise the same result.</returns>
        /// <remarks>An exception thrown by <paramref name="predicate"/>, <paramref name="onFailure"/> or the awaited task is not caught.</remarks>
        /// <exception cref="ArgumentNullException">The result or a delegate is <see langword="null"/>. Thrown when the method is called, before any delegate runs or task is awaited.</exception>
        public Task<IResult<T>> EnsureAsync(Func<T, Task<bool>> predicate, Func<T, IResult<T>> onFailure)
        {
            ArgumentNullException.ThrowIfNull(resultTask);
            ArgumentNullException.ThrowIfNull(predicate);
            ArgumentNullException.ThrowIfNull(onFailure);

            return AwaitThenAsync(resultTask, result => result.EnsureAsync(predicate, onFailure));
        }

        /// <summary>
        /// Awaits the result, then behaves like <c>Then</c>: runs <paramref name="next"/> on the value of a
        /// successful result and returns its result.
        /// </summary>
        /// <param name="next">A step that returns a result without a value.</param>
        /// <returns>A task that produces the result of <paramref name="next"/>, or the same failure.</returns>
        /// <remarks>An exception thrown by <paramref name="next"/> or by the awaited task is not caught.</remarks>
        /// <exception cref="ArgumentNullException">The result or a delegate is <see langword="null"/>. Thrown when the method is called, before any delegate runs or task is awaited.</exception>
        public Task<IResult> ThenAsync(Func<T, IResult> next)
        {
            ArgumentNullException.ThrowIfNull(resultTask);
            ArgumentNullException.ThrowIfNull(next);

            return AwaitThen(resultTask, result => result.Then(next));
        }

        /// <summary>
        /// Awaits the result, then runs the asynchronous <paramref name="next"/> on the value of a successful result
        /// and returns its result.
        /// </summary>
        /// <param name="next">An asynchronous step that returns a result without a value.</param>
        /// <returns>A task that produces the result of <paramref name="next"/>, or the same failure.</returns>
        /// <remarks>An exception thrown by <paramref name="next"/> or by the awaited task is not caught.</remarks>
        /// <exception cref="ArgumentNullException">The result or a delegate is <see langword="null"/>. Thrown when the method is called, before any delegate runs or task is awaited.</exception>
        public Task<IResult> ThenAsync(Func<T, Task<IResult>> next)
        {
            ArgumentNullException.ThrowIfNull(resultTask);
            ArgumentNullException.ThrowIfNull(next);

            return AwaitThenAsync(resultTask, result => result.ThenAsync(next));
        }
    }

    private static async Task<IResult<TOut>> MapAsyncCore<T, TOut>(IResult<T> result, Func<T, Task<TOut>> map)
        => result is ISuccessValue<T> { Value: var value }
            ? new Success<TOut>(await map(value).ConfigureAwait(false))
            : result.MapFailure<TOut>();

    private static async Task<IResult<TOut>> BindAsyncCore<T, TOut>(IResult<T> result, Func<T, Task<IResult<TOut>>> bind)
        => result is ISuccessValue<T> { Value: var value }
            ? await bind(value).ConfigureAwait(false)
            : result.MapFailure<TOut>();

    private static async Task<IResult<T>> TapAsyncCore<T>(IResult<T> result, Func<T, Task> action)
    {
        if (result is ISuccessValue<T> { Value: var value })
        {
            await action(value).ConfigureAwait(false);
        }

        return result;
    }

    private static async Task<IResult<T>> EnsureAsyncCore<T>(
        IResult<T> result,
        Func<T, Task<bool>> predicate,
        Func<T, IResult<T>> onFailure)
        => result is ISuccessValue<T> { Value: var value } && !await predicate(value).ConfigureAwait(false)
            ? onFailure(value)
            : result;

    private static async Task<IResult> ThenAsyncCore<T>(IResult<T> result, Func<T, Task<IResult>> next)
        => result is ISuccessValue<T> { Value: var value }
            ? await next(value).ConfigureAwait(false)
            : result;

    private static async Task<TOut> AwaitThen<T, TOut>(Task<IResult<T>> resultTask, Func<IResult<T>, TOut> next)
        => next(await resultTask.ConfigureAwait(false));

    private static async Task<TOut> AwaitThenAsync<T, TOut>(Task<IResult<T>> resultTask, Func<IResult<T>, Task<TOut>> next)
        => await next(await resultTask.ConfigureAwait(false)).ConfigureAwait(false);
}
