namespace DannyGoodacre.Results;

public static partial class ResultFunctionalExtensions
{
    extension(IResult result)
    {
        /// <summary>
        /// Creates a successful result from the value of <paramref name="function"/> if the result is successful; otherwise, converts the failure to an <see cref="IResult{T}"/>.
        /// </summary>
        /// <typeparam name="T">The type of the value that <paramref name="function"/> produces.</typeparam>
        /// <param name="function">The function that produces the value of the new result.</param>
        /// <returns>A <see cref="Success{T}"/> holding the value of <paramref name="function"/> if the result is successful; otherwise, the original failure as an <see cref="IResult{T}"/>.</returns>
        public IResult<T> Map<T>(Func<T> function)
            => result switch
            {
                ISuccessResult => new Success<T>(function()),
                _ => result.MapFailure<T>(),
            };
    }

    extension<T>(IResult<T> result)
    {
        /// <summary>
        /// Transforms the value with <paramref name="function"/> if the result is successful; otherwise, converts the failure to an <see cref="IResult{TOut}"/>.
        /// </summary>
        /// <typeparam name="TOut">The type of the value that <paramref name="function"/> produces.</typeparam>
        /// <param name="function">The function that transforms the value of a successful result.</param>
        /// <returns>A <see cref="Success{T}"/> holding the transformed value if the result is successful; otherwise, the original failure as an <see cref="IResult{TOut}"/>.</returns>
        public IResult<TOut> Map<TOut>(Func<T, TOut> function)
            => result switch
            {
                Success<T> success => new Success<TOut>(function(success.Value)),
                _ => result.MapFailure<TOut>(),
            };
    }
}
