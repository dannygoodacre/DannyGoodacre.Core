using System.Runtime.InteropServices.Marshalling;

namespace DannyGoodacre.Results;

/// <summary>
/// Provides functional composition extension methods for <see cref="IResult"/> and <see cref="IResult{T}"/>.
/// </summary>
public static partial class ResultFunctionalExtensions
{
    extension(IResult result)
    {
        /// <summary>
        /// Invokes <paramref name="function"/> if the result is successful; otherwise, returns the failure.
        /// </summary>
        /// <param name="function">The operation to run after a successful result.</param>
        /// <returns>The result of <paramref name="function"/> if the result is successful; otherwise, the original failure.</returns>
        public IResult Bind(Func<IResult> function)
            => result switch
            {
                ISuccessResult => function(),
                _ => result,
            };

        /// <summary>
        /// Invokes <paramref name="function"/> if the result is successful; otherwise, converts the failure to an <see cref="IResult{T}"/>.
        /// </summary>
        /// <typeparam name="T">The value type of the result that <paramref name="function"/> produces.</typeparam>
        /// <param name="function">The operation to run after a successful result.</param>
        /// <returns>The result of <paramref name="function"/> if the result is successful; otherwise, the original failure as an <see cref="IResult{T}"/>.</returns>
        public IResult<T> Bind<T>(Func<IResult<T>> function)
            => result switch
            {
                ISuccessResult => function(),
                _ => result.MapFailure<T>(),
            };
    }

    extension<T>(IResult<T> result)
    {
        /// <summary>
        /// Invokes <paramref name="function"/> with the value if the result is successful; otherwise, returns the failure.
        /// </summary>
        /// <param name="function">The operation to run with the value of a successful result.</param>
        /// <returns>The result of <paramref name="function"/> if the result is successful; otherwise, the original failure.</returns>
        public IResult Bind(Func<T, IResult> function)
            => result switch
            {
                Success<T> success => function(success.Value),
                _ => result,
            };

        /// <summary>
        /// Invokes <paramref name="function"/> with the value if the result is successful; otherwise, converts the failure to an <see cref="IResult{TOut}"/>.
        /// </summary>
        /// <typeparam name="TOut">The value type of the result that <paramref name="function"/> produces.</typeparam>
        /// <param name="function">The operation to run with the value of a successful result.</param>
        /// <returns>The result of <paramref name="function"/> if the result is successful; otherwise, the original failure as an <see cref="IResult{TOut}"/>.</returns>
        public IResult<TOut> Bind<TOut>(Func<T, IResult<TOut>> function)
            => result switch
            {
                Success<T> success => function(success.Value),
                _ => result.MapFailure<TOut>(),
            };

        public Task<IResult<TOut>> BindAsync<TOut>(
            Func<T, CancellationToken, Task<IResult<TOut>>> function,
            CancellationToken cancellationToken)
            => Task.FromResult(result).BindAsync(function, cancellationToken);
    }

    extension(Task<IResult> result)
    {
        public async Task<IResult> BindAsync(Func<CancellationToken, Task<IResult>> function, CancellationToken cancellationToken)
        {
            var res = await result.WaitAsync(cancellationToken).ConfigureAwait(false);

            cancellationToken.ThrowIfCancellationRequested();

            return res is Success
                ? await function(cancellationToken).ConfigureAwait(false)
                : res;
        }
    }

    extension<T>(Task<IResult<T>> result)
    {
        public async Task<IResult<TOut>> BindAsync<TOut>(
            Func<T, CancellationToken, Task<IResult<TOut>>> function,
            CancellationToken ct)
        {
            var res = await result.WaitAsync(ct).ConfigureAwait(false);

            ct.ThrowIfCancellationRequested();

            return res is Success<T>(var value)
                ? await function(value, ct).ConfigureAwait(false)
                : res.MapFailure<TOut>();
        }
    }
}
