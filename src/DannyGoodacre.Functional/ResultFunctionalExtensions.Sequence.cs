namespace DannyGoodacre.Results;

public static partial class ResultFunctionalExtensions
{
    extension<T>(IEnumerable<IResult<T>> results)
    {
        /// <summary>
        /// Combines the results into one result that holds every value, or returns the first failure.
        /// </summary>
        /// <returns>A <see cref="Success{T}"/> holding the values in order if every result is successful; otherwise, the first failure as an <see cref="IResult{T}"/>.</returns>
        /// <remarks>Enumeration stops at the first failure.</remarks>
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

    extension(IEnumerable<IResult> results)
    {
        /// <summary>
        /// Combines the results into one successful result, or returns the first failure.
        /// </summary>
        /// <returns>A <see cref="Success"/> if every result is successful; otherwise, the first failure.</returns>
        /// <remarks>Enumeration stops at the first failure.</remarks>
        public IResult Sequence()
        {
            foreach (var result in results)
            {
                if (result is not ISuccessResult)
                {
                    return result;
                }
            }

            return new Success();
        }
    }
}
