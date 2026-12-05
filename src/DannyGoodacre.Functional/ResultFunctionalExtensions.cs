namespace DannyGoodacre.Results;

public static class ResultFunctionalExtensions
{
    extension(IResult result)
    {
        public IResult Bind(Func<IResult> function)
            => result is ISuccessResult
                ? function()
                : result;

        /// <summary>
        /// Chain a subsequent operation that produces an <see cref="IResult{T}"/>.
        /// </summary>
        /// <param name="function"></param>
        /// <typeparam name="T"></typeparam>
        /// <returns></returns>
        public IResult<T> Bind<T>(Func<IResult<T>> function)
            => result is ISuccessResult
                ? function()
                : result.MapFailure<T>();

        public IResult<T> Map<T>(Func<T> function)
            => result is ISuccessResult
                ? new Success<T>(function())
                : result.MapFailure<T>();

        public T Match<T>(Func<T> onSuccess, Func<IResult, T> onFailure)
            => result is ISuccessResult
                ? onSuccess()
                : onFailure(result);

        public IResult OrElse(Func<IResult> function)
            => result is ISuccessResult
                ? result
                : function();

        public IResult OrElse(Func<IResult, IResult> function)
            => result is ISuccessResult
                ? result
                : function(result);

        public IResult Tap(Action action)
        {
            if (result is ISuccessResult)
            {
                action();
            }

            return result;
        }

        public IResult TapFailure(Action action)
        {
            if (result is not ISuccessResult)
            {
                action();
            }

            return result;
        }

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
        public IResult Bind(Func<T, IResult> function)
            => result is Success<T> success
                ? function(success.Value)
                : result;

        /// <summary>
        /// Chain a subsequent operation that accepts the unwrapped payload and produces a new <see cref="IResult{T}"/>.
        /// If the result is unsuccessful, short-circuit and return the result.
        /// </summary>
        /// <param name="function">A transformation delegate</param>
        /// <typeparam name="TOut">The payload type</typeparam>
        /// <returns>A <see cref="IResult{T}"/> instance</returns>
        public IResult<TOut> Bind<TOut>(Func<T, IResult<TOut>> function)
            => result is Success<T> success
                ? function(success.Value)
                : result.MapFailure<TOut>();

        public IResult<T> Ensure(Func<T, bool> predicate, Func<T, IResult> errorFactory)
            => result is Success<T> success && !predicate(success.Value)
                ? errorFactory(success.Value).MapFailure<T>()
                : result;

        public T? GetValueOrDefault()
            => result is Success<T> success
                ? success.Value
                : default;

        public T GetValueOrDefault(T defaultValue)
            => result is Success<T> success
                ? success.Value
                : defaultValue;

        public IResult<TOut> Map<TOut>(Func<T, TOut> function)
            => result is Success<T> success
                ? new Success<TOut>(function(success.Value))
                : result.MapFailure<TOut>();

        public TOut Match<TOut>(Func<T, TOut> onSuccess, Func<IResult, TOut> onFailure)
            => result is Success<T> success
                ? onSuccess(success.Value)
                : onFailure(result);

        public IResult<T> OrElse(Func<IResult<T>> function)
            => result as Success<T> ?? function();

        public IResult<T> OrElse(Func<IResult, IResult<T>> function)
            => result as Success<T> ?? function(result);

        public IResult<T> Tap(Action action)
        {
            if (result is Success<T>)
            {
                action();
            }

            return result;
        }

        public IResult<T> Tap(Action<T> func)
        {
            if (result is Success<T> success)
            {
                func(success.Value);
            }

            return result;
        }

        public IResult<T> TapFailure(Action action)
        {
            if (result is not Success<T>)
            {
                action();
            }

            return result;
        }

        public IResult<T> TapFailure(Action<IResult> action)
        {
            if (result is not Success<T>)
            {
                action(result);
            }

            return result;
        }
    }

    extension<T>(IEnumerable<IResult<T>> results)
    {
        /// <summary>
        /// Combine the results into one holding every value, or return the first failure.
        /// </summary>
        public IResult<IReadOnlyList<T>> Sequence()
        {
            List<T> values = [];

            foreach (var result in results)
            {
                if (result is not Success<T> success)
                {
                    return result.MapFailure<IReadOnlyList<T>>();
                }

                values.Add(success.Value);
            }

            return new Success<IReadOnlyList<T>>(values);
        }
    }
}
