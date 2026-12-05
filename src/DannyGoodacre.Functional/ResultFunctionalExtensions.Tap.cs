namespace DannyGoodacre.Results;

public static partial class ResultFunctionalExtensions
{
    extension(IResult result)
    {
        /// <summary>
        /// Invokes <paramref name="action"/> if the result is successful.
        /// </summary>
        /// <param name="action">The action to invoke after a successful result.</param>
        /// <returns>The original result.</returns>
        public IResult Tap(Action action)
        {
            if (result is ISuccessResult)
            {
                action();
            }

            return result;
        }

        /// <summary>
        /// Invokes <paramref name="action"/> if the result is a failure.
        /// </summary>
        /// <param name="action">The action to invoke after a failure.</param>
        /// <returns>The original result.</returns>
        public IResult TapFailure(Action action)
        {
            if (result is not ISuccessResult)
            {
                action();
            }

            return result;
        }

        /// <summary>
        /// Invokes <paramref name="action"/> with the failure if the result is a failure.
        /// </summary>
        /// <param name="action">The action to invoke with the failure.</param>
        /// <returns>The original result.</returns>
        public IResult TapFailure(Action<IResult> action)
        {
            if (result is not ISuccessResult)
            {
                action(result);
            }

            return result;
        }
    }

    extension<T>(IResult<T> result)
    {
        /// <summary>
        /// Invokes <paramref name="action"/> if the result is successful.
        /// </summary>
        /// <param name="action">The action to invoke after a successful result.</param>
        /// <returns>The original result.</returns>
        public IResult<T> Tap(Action action)
        {
            if (result is Success<T>)
            {
                action();
            }

            return result;
        }

        /// <summary>
        /// Invokes <paramref name="func"/> with the value if the result is successful.
        /// </summary>
        /// <param name="func">The action to invoke with the value of a successful result.</param>
        /// <returns>The original result.</returns>
        public IResult<T> Tap(Action<T> func)
        {
            if (result is Success<T> success)
            {
                func(success.Value);
            }

            return result;
        }

        /// <summary>
        /// Invokes <paramref name="action"/> if the result is a failure.
        /// </summary>
        /// <param name="action">The action to invoke after a failure.</param>
        /// <returns>The original result.</returns>
        public IResult<T> TapFailure(Action action)
        {
            if (result is not Success<T>)
            {
                action();
            }

            return result;
        }

        /// <summary>
        /// Invokes <paramref name="action"/> with the failure if the result is a failure.
        /// </summary>
        /// <param name="action">The action to invoke with the failure.</param>
        /// <returns>The original result.</returns>
        public IResult<T> TapFailure(Action<IResult> action)
        {
            if (result is not Success<T>)
            {
                action(result);
            }

            return result;
        }
    }
}
