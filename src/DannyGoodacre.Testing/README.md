# DannyGoodacre.Testing

xUnit assertion helpers for the [DannyGoodacre.Results](../DannyGoodacre.Results/README.md) types: results, `ValidationState`, and `Error`. Each assertion checks the type and returns the contents, so a test needs no casts.

```csharp
Guid customerId = result.ShouldBeSuccess();

result.ShouldBeConflict("A customer with this email address already exists.");

ValidationState validationState = result.ShouldBeInvalid();
validationState.ShouldHaveErrorCode("Email", "Required");
```

## Installation

```shell
dotnet add package DannyGoodacre.Testing
```

The assertions use xUnit v3 (`xunit.v3.assert`) and support every stable xUnit v3 release, from 1.0.0 onwards. All methods are in the `DannyGoodacre.Testing` namespace.

## Result assertions

These extend `IResult` and `IResult<T>`. Each fails the test if the result is a different type, and the failure message shows the result it got, including any validation errors or exception. Each matches both the generic and non-generic forms, so `ShouldBeNotFound()` passes for `NotFound` and `NotFound<T>`.

| Method | Passes when | Returns |
| --- | --- | --- |
| `ShouldBeSuccess()` / `ShouldBeSuccess(expected)` | The result is a success, with this value if given. | The value, for `IResult<T>` with no argument |
| `ShouldBeInvalid()` / `ShouldBeInvalid(expected)` | The result is `Invalid`, with matching errors if a state is given. | The `ValidationState`, with no argument |
| `ShouldBeNotFound()` | The result is `NotFound`. | Nothing |
| `ShouldBeConflict()` / `ShouldBeConflict(message)` | The result is `Conflict`, with this message if given. | The message, with no argument |
| `ShouldBeDomainError()` / `ShouldBeDomainError(message)` | The result is `DomainError`, with this message if given. | The message, with no argument |
| `ShouldBeInternalError()` / `ShouldBeInternalError(error)` / `ShouldBeInternalError(exception)` | The result is `InternalError`, equal to this `Error` or carrying this exception if given. | The `Error`, with no argument |
| `ShouldBeCanceled()` | The result is `Canceled`. | Nothing |

On an `IResult`, `ShouldBeSuccess()` only checks `IsSuccess`. On an `IResult<T>`, it returns the value, including when the result is a success of a derived type, such as a `Success<Dog>` held as an `IResult<Animal>`.

## ValidationState assertions

| Method | Passes when |
| --- | --- |
| `ShouldHaveNoErrors()` | The state has no errors. |
| `ShouldHaveErrorCode(property, code)` | The property has an error with this code, among any others. |
| `ShouldHaveError(property, ValidationError expected)` | The property has this exact error, among any others. `Arguments` compare by content. |
| `ShouldHaveErrorCodesFor(property, params string[] codes)` | The property has exactly these codes, in this order. |
| `ShouldHaveErrorsFor(property, params ValidationError[] expected)` | The property has exactly these errors, in this order. |
| `ShouldMatch(expected)` | Both states have the same properties and equal `ValidationError`s for each, in order. Property names are compared case-insensitively. |

Assert on the code, which is the contract, rather than the English message. A failure names the property; `ShouldMatch` names every property that is missing or unexpected. The code-only assertions list the codes that were found, and the others show the code, message, and arguments of the expected and found errors.

## Error assertions

| Method | Passes when | Returns |
| --- | --- | --- |
| `ShouldHaveMessage(message)` | `Message` equals the value. | Nothing |
| `ShouldHaveCode(code)` | `Code` equals the value. | Nothing |
| `ShouldHaveException<TException>()` | `Exception` is a `TException` or a subtype. | The exception |
| `ShouldMatch(message, code = "General")` / `ShouldMatch(expected)` | The message and code match, and for an `Error` argument, the same exception instance. | Nothing |

```csharp
Error error = result.ShouldBeInternalError();

error.ShouldHaveCode("PAYMENT_GATEWAY_UNAVAILABLE");
error.ShouldHaveException<HttpRequestException>();
```
