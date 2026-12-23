using DannyGoodacre.Results;
using Xunit;
using Xunit.Sdk;

namespace DannyGoodacre.Testing;

/// <summary>
/// Provides fluent xUnit assertion extension methods for <see cref="IResult"/> and <see cref="IResult{T}"/>.
/// </summary>
public static class ResultAssertionExtensions
{
    extension(IResult result)
    {
        /// <summary>
        /// Asserts that the result represents a successful outcome (<see cref="ISuccessResult"/>).
        /// </summary>
        public void ShouldBeSuccess()
        {
            if (result is not { IsSuccess: true })
            {
                throw Mismatch("Success", result);
            }
        }

        /// <summary>
        /// Asserts that the result represents a <see cref="Canceled"/> or <see cref="Canceled{T}"/> outcome.
        /// </summary>
        public void ShouldBeCanceled()
        {
            Expect<Canceled>(result);
        }

        /// <summary>
        /// Asserts that the result represents a <see cref="Conflict"/> or <see cref="Conflict{T}"/> outcome
        /// and returns the error message.
        /// </summary>
        /// <returns>The conflict message.</returns>
        public string ShouldBeConflict()
        {
            var conflict = Expect<Conflict>(result);

            return conflict.Message;
        }

        /// <summary>
        /// Asserts that the result represents a <see cref="Conflict"/> or <see cref="Conflict{T}"/> outcome
        /// with the specified error message.
        /// </summary>
        /// <param name="expectedMessage">The expected conflict error message.</param>
        public void ShouldBeConflict(string expectedMessage)
        {
            string actualMessage = result.ShouldBeConflict();

            Assert.Equal(expectedMessage, actualMessage);
        }

        /// <summary>
        /// Asserts that the result represents a <see cref="DomainError"/> or <see cref="DomainError{T}"/>
        /// outcome and returns the error message.
        /// </summary>
        /// <returns>The domain error message.</returns>
        public string ShouldBeDomainError()
        {
            var domainError = Expect<DomainError>(result);

            return domainError.Message;
        }

        /// <summary>
        /// Asserts that the result represents a <see cref="DomainError"/> or <see cref="DomainError{T}"/>
        /// outcome with the specified error message.
        /// </summary>
        /// <param name="expectedMessage">The expected domain error message.</param>
        public void ShouldBeDomainError(string expectedMessage)
        {
            string actualMessage = result.ShouldBeDomainError();

            Assert.Equal(expectedMessage, actualMessage);
        }

        /// <summary>
        /// Asserts that the result represents an <see cref="InternalError"/> or <see cref="InternalError{T}"/>
        /// outcome and returns the underlying <see cref="Error"/> details.
        /// </summary>
        /// <returns>The internal error details.</returns>
        public Error ShouldBeInternalError()
        {
            var internalError = Expect<InternalError>(result);

            return internalError.Error;
        }

        /// <summary>
        /// Asserts that the result represents an <see cref="InternalError"/> or <see cref="InternalError{T}"/>
        /// outcome matching the specified error details.
        /// </summary>
        /// <param name="expectedError">The expected <see cref="Error"/> struct value.</param>
        public void ShouldBeInternalError(Error expectedError)
        {
            Error actualError = result.ShouldBeInternalError();

            actualError.ShouldMatch(expectedError);
        }

        /// <summary>
        /// Asserts that the result represents an <see cref="InternalError"/> or <see cref="InternalError{T}"/>
        /// outcome containing the same exception instance as <paramref name="expectedException"/>.
        /// </summary>
        /// <param name="expectedException">The expected exception instance.</param>
        public void ShouldBeInternalError(Exception expectedException)
        {
            Error actualError = result.ShouldBeInternalError();

            Assert.Same(expectedException, actualError.Exception);
        }

        /// <summary>
        /// Asserts that the result represents an <see cref="Invalid"/> outcome
        /// (or <see cref="Invalid{T}"/>) and returns the underlying <see cref="ValidationState"/>.
        /// </summary>
        /// <returns>The validation state containing validation errors.</returns>
        public ValidationState ShouldBeInvalid()
        {
            var invalid = Expect<Invalid>(result);

            return invalid.ValidationState;
        }

        /// <summary>
        /// Asserts that the result represents an <see cref="Invalid"/> outcome
        /// (or <see cref="Invalid{T}"/>) matching the specified expected validation state.
        /// </summary>
        /// <param name="expectedValidationState">The expected validation state to match against.</param>
        public void ShouldBeInvalid(ValidationState expectedValidationState)
        {
            ValidationState actualState = result.ShouldBeInvalid();

            actualState.ShouldMatch(expectedValidationState);
        }

        /// <summary>
        /// Asserts that the result represents a <see cref="NotFound"/> or <see cref="NotFound{T}"/> outcome.
        /// </summary>
        public void ShouldBeNotFound()
        {
            Expect<NotFound>(result);
        }
    }

    extension<T>(IResult<T> result)
    {
        /// <summary>
        /// Asserts that the result is a success carrying a <typeparamref name="T"/> value (<see cref="ISuccessValue{T}"/>),
        /// including a success of a derived type, and returns that value.
        /// </summary>
        /// <returns>The payload value contained within the successful result.</returns>
        public T ShouldBeSuccess()
        {
            // A Success<Dog> held as an IResult<Animal> is not a Success<Animal>, but it is an ISuccessValue<Animal>.
            return result is ISuccessValue<T> success ? success.Value : throw Mismatch("Success", result);
        }

        /// <summary>
        /// Asserts that the result is a success carrying a <typeparamref name="T"/> value (<see cref="ISuccessValue{T}"/>),
        /// including a success of a derived type, and that the value equals <paramref name="expectedValue"/>.
        /// </summary>
        /// <param name="expectedValue">The expected payload value.</param>
        public void ShouldBeSuccess(T expectedValue)
        {
            T actualValue = result.ShouldBeSuccess();

            Assert.Equal(expectedValue, actualValue);
        }
    }

    private static TOutcome Expect<TOutcome>(IResult? result)
        where TOutcome : IResult
        => result is TOutcome outcome ? outcome : throw Mismatch(typeof(TOutcome).Name, result);

    private static FailException Mismatch(string expected, IResult? actual)
        => FailException.ForFailure($"Expected {expected}, but got {Describe(actual)}");

    private static string Describe(IResult? result) => result switch
    {
        null => "null",
        Invalid { ValidationState.HasErrors: true } invalid
            => $"Invalid: {string.Join("; ", invalid.ValidationState.Errors.Select(kvp => $"{kvp.Key} {ValidationStateAssertionExtensions.Format(kvp.Value)}"))}",
        InternalError { Error: { Exception: { } exception } error } internalError
            when error.Code != exception.GetType().Name || error.Message != exception.Message
            => $"{internalError} ({exception.GetType().Name}: {exception.Message})",
        _ => $"{result}",
    };
}
