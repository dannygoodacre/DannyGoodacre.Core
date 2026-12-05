namespace DannyGoodacre.Results;

public static partial class ResultFunctionalExtensions
{
    extension(IResult result)
    {
        /// <summary>
        /// Invokes <paramref name="onSuccess"/> or <paramref name="onFailure"/>, depending on whether the result is successful.
        /// </summary>
        /// <typeparam name="T">The type of the value that both functions return.</typeparam>
        /// <param name="onSuccess">The function to invoke if the result is successful.</param>
        /// <param name="onFailure">The function to invoke with the failure if the result is a failure.</param>
        /// <returns>The value returned by the invoked function.</returns>
        public T Match<T>(Func<T> onSuccess, Func<IResult, T> onFailure)
            => result switch
            {
                ISuccessResult => onSuccess(),
                _ => onFailure(result),
            };

        /// <summary>
        /// Invokes <paramref name="onSuccess"/> or <paramref name="onFailure"/>, depending on whether the result is successful.
        /// </summary>
        /// <param name="onSuccess">The action to invoke if the result is successful.</param>
        /// <param name="onFailure">The action to invoke with the failure if the result is a failure.</param>
        public void Match(Action onSuccess, Action<IResult> onFailure)
        {
            if (result is ISuccessResult)
            {
                onSuccess();
            }
            else
            {
                onFailure(result);
            }
        }
    }

    extension<T>(IResult<T> result)
    {
        /// <summary>
        /// Invokes <paramref name="onSuccess"/> with the value or <paramref name="onFailure"/> with the failure, depending on whether the result is successful.
        /// </summary>
        /// <typeparam name="TOut">The type of the value that both functions return.</typeparam>
        /// <param name="onSuccess">The function to invoke with the value if the result is successful.</param>
        /// <param name="onFailure">The function to invoke with the failure if the result is a failure.</param>
        /// <returns>The value returned by the invoked function.</returns>
        public TOut Match<TOut>(Func<T, TOut> onSuccess, Func<IResult, TOut> onFailure)
            => result switch
            {
                Success<T> success => onSuccess(success.Value),
                _ => onFailure(result),
            };

        /// <summary>
        /// Invokes <paramref name="onSuccess"/> with the value or <paramref name="onFailure"/> with the failure, depending on whether the result is successful.
        /// </summary>
        /// <param name="onSuccess">The action to invoke with the value if the result is successful.</param>
        /// <param name="onFailure">The action to invoke with the failure if the result is a failure.</param>
        public void Match(Action<T> onSuccess, Action<IResult> onFailure)
        {
            if (result is Success<T> success)
            {
                onSuccess(success.Value);
            }
            else
            {
                onFailure(result);
            }
        }

        /// <summary>
        /// Gets the value of a successful result, or the default value of <typeparamref name="T"/> if the result is a failure.
        /// </summary>
        /// <returns>The value if the result is successful; otherwise, <see langword="default"/>.</returns>
        public T? GetValueOrDefault()
            => result switch
            {
                Success<T> success => success.Value,
                _ => default,
            };

        /// <summary>
        /// Gets the value of a successful result, or <paramref name="defaultValue"/> if the result is a failure.
        /// </summary>
        /// <param name="defaultValue">The value to return if the result is a failure.</param>
        /// <returns>The value if the result is successful; otherwise, <paramref name="defaultValue"/>.</returns>
        public T GetValueOrDefault(T defaultValue)
            => result switch
            {
                Success<T> success => success.Value,
                _ => defaultValue,
            };
    }
}
