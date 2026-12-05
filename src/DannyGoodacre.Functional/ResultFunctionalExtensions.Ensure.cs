namespace DannyGoodacre.Results;

public static partial class ResultFunctionalExtensions
{
    extension<T>(IResult<T> result)
    {
        /// <summary>
        /// Converts a successful result to a failure if its value does not satisfy <paramref name="predicate"/>.
        /// </summary>
        /// <param name="predicate">The condition that the value of a successful result must satisfy.</param>
        /// <param name="errorFactory">The function that creates the failure from a value that does not satisfy <paramref name="predicate"/>.</param>
        /// <returns>The failure from <paramref name="errorFactory"/> as an <see cref="IResult{T}"/> if the value does not satisfy <paramref name="predicate"/>; otherwise, the original result.</returns>
        /// <exception cref="InvalidOperationException"><paramref name="errorFactory"/> returned a successful result.</exception>
        public IResult<T> Ensure(Func<T, bool> predicate, Func<T, IResult> errorFactory)
            => result switch
            {
                Success<T> success when !predicate(success.Value) => errorFactory(success.Value).MapFailure<T>(),
                _ => result,
            };
    }
}
