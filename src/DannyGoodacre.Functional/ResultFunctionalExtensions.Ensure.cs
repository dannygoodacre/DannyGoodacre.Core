namespace DannyGoodacre.Results;

public static partial class ResultFunctionalExtensions
{
    extension(IResult result)
    {
        /// <summary>
        /// Converts a successful result to a failure if <paramref name="predicate"/> returns <see langword="false"/>.
        /// </summary>
        /// <param name="predicate">The condition that must hold for the result to stay successful.</param>
        /// <param name="errorFactory">The function that creates the failure if <paramref name="predicate"/> returns <see langword="false"/>.</param>
        /// <returns>The failure from <paramref name="errorFactory"/> if the result is successful and <paramref name="predicate"/> returns <see langword="false"/>; otherwise, the original result.</returns>
        /// <exception cref="InvalidOperationException"><paramref name="errorFactory"/> returned a successful result.</exception>
        public IResult Ensure(Func<bool> predicate, Func<IResult> errorFactory)
            => result switch
            {
                ISuccessResult when !predicate() => errorFactory() switch
                {
                    ISuccessResult => throw new InvalidOperationException("Cannot use a successful result as a failure."),
                    var failure => failure,
                },
                _ => result,
            };
    }

    extension<T>(IResult<T> result)
    {
        /// <summary>
        /// Converts a successful result to a failure if <paramref name="predicate"/> returns <see langword="false"/>.
        /// </summary>
        /// <param name="predicate">The condition that must hold for the result to stay successful.</param>
        /// <param name="errorFactory">The function that creates the failure if <paramref name="predicate"/> returns <see langword="false"/>.</param>
        /// <returns>The failure from <paramref name="errorFactory"/> as an <see cref="IResult{T}"/> if the result is successful and <paramref name="predicate"/> returns <see langword="false"/>; otherwise, the original result.</returns>
        /// <exception cref="InvalidOperationException"><paramref name="errorFactory"/> returned a successful result.</exception>
        public IResult<T> Ensure(Func<bool> predicate, Func<IResult> errorFactory)
            => result switch
            {
                Success<T> when !predicate() => errorFactory().MapFailure<T>(),
                _ => result,
            };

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
