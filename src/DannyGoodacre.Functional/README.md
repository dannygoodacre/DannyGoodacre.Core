# DannyGoodacre.Functional

DannyGoodacre.Functional adds extension methods to the result types in [DannyGoodacre.Results](../DannyGoodacre.Results/README.md) that chain operations together. Each step runs only if the previous one succeeded, and a failure passes through to the end of the chain unchanged.

The reference doc is [OPERATIONS.md](docs/OPERATIONS.md), which covers every method and its overloads.

## Installation

```shell
dotnet add package DannyGoodacre.Functional
```

The methods are in the `DannyGoodacre.Results` namespace, so the `using` directive for the result types also brings them into scope.

## Operations

| Method | Runs on | Returns |
| --- | --- | --- |
| `Bind` | Success | The result of the next operation. |
| `Map` | Success | A `Success<T>` that holds the function's value. |
| `Ensure` | Success | A failure if the value does not pass a check. |
| `OrElse` | Failure | A fallback result. |
| `Tap` | Success | The original result, after running an action. |
| `TapFailure` | Failure | The original result, after running an action. |
| `Match` | Both | The value from the success or failure function, or nothing if both are actions. |
| `GetValueOrDefault` | Both | The value, or a default. |
| `Sequence` | A collection of results | Every value, or the first failure. |

`GetValueOrDefault` works only on `IResult<T>`, and `Sequence` works on a collection of either. The other methods work on both `IResult` and `IResult<T>`.

A failure keeps its type and data as it passes through a chain. When a step changes the value type, the failure is converted with `MapFailure`, so a `NotFound<Customer>` becomes a `NotFound<Order>`.

## Quick start

This example creates an order for a customer. It is the `Create` method from [RESULTS.md](../DannyGoodacre.Results/docs/RESULTS.md#convert-a-failure-to-a-different-value-type), extended with a credit check and written as a chain.

### 1. Chain the steps

```csharp
using DannyGoodacre.Results;

namespace Shop.Orders;

public sealed class OrderService(ICustomerLookup customerLookup, IOrderStore orderStore)
{
    public IResult<Order> Create(string customerEmail, decimal total)
        => customerLookup.FindActive(customerEmail)
            .Ensure(
                customer => customer.CreditLimit >= total,
                _ => new DomainError("The order exceeds the customer's credit limit."))
            .Map(customer => new Order(Guid.NewGuid(), customer.Id, total))
            .Tap(orderStore.Add);
}
```

If `FindActive` returns `NotFound<Customer>`, `Ensure`, `Map`, and `Tap` do not run, and `Create` returns `NotFound<Order>`.

### 2. Read the result

Use `Match` to turn either outcome into one value:

```csharp
string message = orderService.Create("jane@example.com", 120.00m).Match(
    order => $"Created order {order.Id}.",
    failure => failure switch
    {
        NotFound => "No customer has this email.",
        DomainError(var reason) => reason,
        _ => "The order could not be created."
    });
```

A `switch` expression over the result, as shown in [RESULTS.md](../DannyGoodacre.Results/docs/RESULTS.md#read-results), works as well.

## Recommended usage

- **Use `Map` for plain values and `Bind` for results.** `Map` wraps the function's value in a `Success<T>`, so a function that returns a result gives a nested `IResult<IResult<T>>`.
- **Return a failure from the `Ensure` error factory.** `Ensure` throws `InvalidOperationException` if the factory returns a success.
- **Put side effects in `Tap` and `TapFailure`.** Keeping them out of `Map` and `Bind` shows which steps only compute values.
- **Handle the outcome once, at the end of the chain.** Use `Match` or a `switch` expression there instead of checking `IsSuccess` between steps.
- **Expect exceptions to propagate.** The methods do not catch exceptions that the functions throw. Convert expected exceptions to results inside the function, as shown in [ERRORS.md](../DannyGoodacre.Results/docs/ERRORS.md).

## Use with DannyGoodacre.Cqrs

`DannyGoodacre.Cqrs` handlers return `Task<IResult>` or `Task<IResult<T>>`. The methods are synchronous, so await each asynchronous call and chain the synchronous steps on its result. The pipeline converts exceptions thrown inside a handler to `InternalError`; see [ARCHITECTURE.md](../DannyGoodacre.Cqrs/docs/ARCHITECTURE.md#exception-and-cancellation-handling).
