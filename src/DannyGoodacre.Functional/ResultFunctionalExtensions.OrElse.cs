namespace DannyGoodacre.Results;

public static partial class ResultFunctionalExtensions
{
    extension(IResult result)
    {
        /// <summary>
        /// Invokes <paramref name="function"/> if the result is a failure; otherwise, returns the result.
        /// </summary>
        /// <param name="function">The fallback operation to run after a failure.</param>
        /// <returns>The original result if it is successful; otherwise, the result of <paramref name="function"/>.</returns>
        public IResult OrElse(Func<IResult> function)
            => result switch
            {
                ISuccessResult => result,
                _ => function(),
            };

        /// <summary>
        /// Invokes <paramref name="function"/> with the failure if the result is a failure; otherwise, returns the result.
        /// </summary>
        /// <param name="function">The fallback operation to run with the failure.</param>
        /// <returns>The original result if it is successful; otherwise, the result of <paramref name="function"/>.</returns>
        public IResult OrElse(Func<IResult, IResult> function)
            => result switch
            {
                ISuccessResult => result,
                _ => function(result),
            };
    }

    extension<T>(IResult<T> result)
    {
        /// <summary>
        /// Invokes <paramref name="function"/> if the result is a failure; otherwise, returns the result.
        /// </summary>
        /// <param name="function">The fallback operation to run after a failure.</param>
        /// <returns>The original result if it is successful; otherwise, the result of <paramref name="function"/>.</returns>
        public IResult<T> OrElse(Func<IResult<T>> function)
            => result switch
            {
                Success<T> => result,
                _ => function(),
            };

        /// <summary>
        /// Invokes <paramref name="function"/> with the failure if the result is a failure; otherwise, returns the result.
        /// </summary>
        /// <param name="function">The fallback operation to run with the failure.</param>
        /// <returns>The original result if it is successful; otherwise, the result of <paramref name="function"/>.</returns>
        public IResult<T> OrElse(Func<IResult<T>, IResult<T>> function)
            => result switch
            {
                Success<T> => result,
                _ => function(result),
            };
    }
}
