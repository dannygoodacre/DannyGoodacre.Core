using DannyGoodacre.Results;
using Xunit;
using Xunit.Sdk;

namespace DannyGoodacre.Testing;

/// <summary>
/// Fluent xUnit assertion extension methods for <see cref="ValidationState"/>.
/// </summary>
public static class ValidationStateAssertionExtensions
{
    extension(ValidationState validationState)
    {
        /// <summary>
        /// Asserts that the validation state contains no recorded errors.
        /// </summary>
        public void ShouldHaveNoErrors()
        {
            Assert.NotNull(validationState);

            Assert.False(
                validationState.HasErrors,
                $"Expected no validation errors, but found errors for properties: {string.Join(", ", validationState.Errors.Keys)}.");
        }

        /// <summary>
        /// Asserts that the specified property has an error with the given code, among any others.
        /// </summary>
        /// <param name="propertyName">The property name, compared case-insensitively.</param>
        /// <param name="expectedCode">The expected error code.</param>
        public void ShouldHaveErrorCode(string propertyName, string expectedCode)
        {
            IReadOnlyList<ValidationError> errors = GetErrors(validationState, propertyName);

            Assert.True(
                errors.Any(e => e.Code == expectedCode),
                $"Expected an error with code '{expectedCode}' for property '{propertyName}', but found codes: {FormatCodes(errors)}.");
        }

        /// <summary>
        /// Asserts that the specified property has an error equal to <paramref name="expected"/>, among any others.
        /// Arguments are compared by content.
        /// </summary>
        /// <param name="propertyName">The property name, compared case-insensitively.</param>
        /// <param name="expected">The expected error.</param>
        public void ShouldHaveError(string propertyName, ValidationError expected)
        {
            IReadOnlyList<ValidationError> errors = GetErrors(validationState, propertyName);

            Assert.True(
                errors.Contains(expected),
                $"Expected error {Format(expected)} for property '{propertyName}', but found: {Format(errors)}.");
        }

        /// <summary>
        /// Performs a deep content comparison between two <see cref="ValidationState"/> instances,
        /// accounting for property key case-insensitivity and collection contents.
        /// </summary>
        /// <param name="expected">The validation state to compare against.</param>
        public void ShouldMatch(ValidationState expected)
        {
            Assert.NotNull(expected);
            Assert.NotNull(validationState);

            if (ReferenceEquals(validationState, expected))
            {
                return;
            }

            string[] missing = [.. expected.Errors.Keys.Where(p => !validationState.Errors.ContainsKey(p))];
            string[] unexpected = [.. validationState.Errors.Keys.Where(p => !expected.Errors.ContainsKey(p))];

            if (missing.Length > 0 || unexpected.Length > 0)
            {
                throw FailException.ForFailure(
                    $"Expected the validation states to have the same properties. Missing: [{string.Join(", ", missing)}]. " +
                    $"Unexpected: [{string.Join(", ", unexpected.Select(p => $"{p} {Format(validationState.Errors[p])}"))}].");
            }

            foreach (var (property, expectedErrors) in expected.Errors)
            {
                IReadOnlyList<ValidationError> actualErrors = validationState.Errors[property];

                Assert.True(
                    expectedErrors.SequenceEqual(actualErrors),
                    $"Expected errors {Format(expectedErrors)} for property '{property}', but found: {Format(actualErrors)}.");
            }
        }
    }

    // These two are not in the extension block above: a params parameter there makes the compiler report CS8620
    // at every call site.
    /// <summary>
    /// Asserts that the specified property has exactly these error codes, in this order.
    /// </summary>
    /// <param name="validationState">The validation state to check.</param>
    /// <param name="propertyName">The property name, compared case-insensitively.</param>
    /// <param name="expectedCodes">The expected error codes, in order.</param>
    // ReSharper disable once MoveToExtensionBlock
    // ReSharper disable once ConvertToExtensionBlock
    public static void ShouldHaveErrorCodesFor(this ValidationState validationState, string propertyName, params string[] expectedCodes)
    {
        IReadOnlyList<ValidationError> errors = GetErrors(validationState, propertyName);

        Assert.True(
            errors.Select(e => e.Code).SequenceEqual(expectedCodes),
            $"Expected codes [{string.Join(", ", expectedCodes)}] for property '{propertyName}', but found codes: {FormatCodes(errors)}.");
    }

    /// <summary>
    /// Asserts that the specified property has exactly these errors, in this order.
    /// Arguments are compared by content.
    /// </summary>
    /// <param name="validationState">The validation state to check.</param>
    /// <param name="propertyName">The property name, compared case-insensitively.</param>
    /// <param name="expected">The expected errors, in order.</param>
    // ReSharper disable once MoveToExtensionBlock
    public static void ShouldHaveErrorsFor(this ValidationState validationState, string propertyName, params ValidationError[] expected)
    {
        IReadOnlyList<ValidationError> errors = GetErrors(validationState, propertyName);

        Assert.True(
            errors.SequenceEqual(expected),
            $"Expected errors {Format(expected)} for property '{propertyName}', but found: {Format(errors)}.");
    }

    private static IReadOnlyList<ValidationError> GetErrors(ValidationState validationState, string propertyName)
    {
        Assert.NotNull(validationState);

        Assert.True(
            validationState.Errors.TryGetValue(propertyName, out IReadOnlyList<ValidationError>? errors),
            $"Expected validation errors for property '{propertyName}', but no errors were recorded for it.");

        return errors;
    }

    private static string FormatCodes(IEnumerable<ValidationError> errors)
        => $"[{string.Join(", ", errors.Select(e => e.Code))}]";

    internal static string Format(IEnumerable<ValidationError> errors)
        => $"[{string.Join(", ", errors.Select(Format))}]";

    private static string Format(ValidationError error)
        => error.Arguments.Count == 0
            ? $"{error.Code} \"{error.Message}\""
            : $"{error.Code} \"{error.Message}\" ({string.Join(", ", error.Arguments.Select(a => $"{a.Key}={a.Value}"))})";
}
