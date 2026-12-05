# Operations

Reference for every extension method in DannyGoodacre.Functional. The [README](../README.md#operations) summarizes them; [RESULTS.md](../../DannyGoodacre.Results/docs/RESULTS.md) describes the result types they work on.

The examples use these types:

```csharp
public sealed record Customer(Guid Id, string Email, decimal CreditLimit);

public sealed record Order(Guid Id, Guid CustomerId, decimal Total);
```

## Bind

`Bind` runs the next operation if the result is a success. A failure is returned without running it.

| Receiver | Overload | Returns |
| --- | --- | --- |
| `IResult` | `Bind(Func<IResult>)` | `IResult` |
| `IResult` | `Bind<T>(Func<IResult<T>>)` | `IResult<T>` |
| `IResult<T>` | `Bind(Func<T, IResult>)` | `IResult` |
| `IResult<T>` | `Bind<TOut>(Func<T, IResult<TOut>>)` | `IResult<TOut>` |

The compiler chooses the overload from the return type of the function. If the function returns `IResult<T>`, a failure is converted to the new value type with `MapFailure`.

```csharp
IResult<Order> result = customerLookup.FindActive(customerEmail)
    .Bind(customer => orderFactory.Create(customer, total));
```

## Map

`Map` transforms the value if the result is a success, and wraps the new value in a `Success<T>`. A failure is converted to the new value type with `MapFailure`.

| Receiver | Overload | Returns |
| --- | --- | --- |
| `IResult` | `Map<T>(Func<T>)` | `IResult<T>` |
| `IResult<T>` | `Map<TOut>(Func<T, TOut>)` | `IResult<TOut>` |

```csharp
IResult<string> email = customerLookup.FindActive(customerEmail)
    .Map(customer => customer.Email);
```

Use `Bind` when the function returns a result. `Map` would wrap it in a second result.

## Ensure

`Ensure` turns a success into a failure if a condition does not hold. A failure, or a success that meets the condition, is returned unchanged.

| Receiver | Overload | Returns |
| --- | --- | --- |
| `IResult` | `Ensure(Func<bool> predicate, Func<IResult> errorFactory)` | `IResult` |
| `IResult<T>` | `Ensure(Func<bool> predicate, Func<IResult> errorFactory)` | `IResult<T>` |
| `IResult<T>` | `Ensure(Func<T, bool> predicate, Func<T, IResult> errorFactory)` | `IResult<T>` |

Use the `IResult<T>` overload whose functions receive the value when the condition depends on it. On `IResult<T>`, `errorFactory` can return a non-generic failure such as `new DomainError("...")`, which `Ensure` converts to the value type with `MapFailure`.

```csharp
IResult<Customer> result = customerLookup.FindActive(customerEmail)
    .Ensure(
        customer => customer.CreditLimit >= total,
        customer => new DomainError($"The credit limit of {customer.CreditLimit:C} is too low."));
```

`errorFactory` must return a failure. If it returns a success, `Ensure` throws `InvalidOperationException`.

## OrElse

`OrElse` runs a fallback if the result is a failure. A success is returned unchanged.

| Receiver | Overload | Returns |
| --- | --- | --- |
| `IResult` | `OrElse(Func<IResult>)` | `IResult` |
| `IResult` | `OrElse(Func<IResult, IResult>)` | `IResult` |
| `IResult<T>` | `OrElse(Func<IResult<T>>)` | `IResult<T>` |
| `IResult<T>` | `OrElse(Func<IResult<T>, IResult<T>>)` | `IResult<T>` |

The overloads whose function takes an argument receive the failure, so the fallback can depend on the kind of failure. Return the failure to keep it:

```csharp
IResult<Customer> result = customerLookup.FindActive(customerEmail)
    .OrElse(failure => failure is NotFound
        ? customerLookup.CreateGuest(customerEmail)
        : failure);
```

## Tap and TapFailure

`Tap` runs an action if the result is a success, and `TapFailure` runs one if it is a failure. Both return the original result, so the chain continues unchanged.

| Receiver | Overload | Returns |
| --- | --- | --- |
| `IResult` | `Tap(Action)` | `IResult` |
| `IResult` | `TapFailure(Action)` | `IResult` |
| `IResult` | `TapFailure(Action<IResult>)` | `IResult` |
| `IResult<T>` | `Tap(Action)` | `IResult<T>` |
| `IResult<T>` | `Tap(Action<T>)` | `IResult<T>` |
| `IResult<T>` | `TapFailure(Action)` | `IResult<T>` |
| `IResult<T>` | `TapFailure(Action<IResult>)` | `IResult<T>` |

The `Action<T>` overload receives the value, and the `Action<IResult>` overloads receive the failure.

```csharp
IResult<Order> result = orderService.Create(customerEmail, total)
    .Tap(order => Console.WriteLine($"Created order {order.Id}."))
    .TapFailure(failure => Console.WriteLine($"Order failed: {failure}"));
```

## Match

`Match` runs one of two functions, depending on whether the result is a success. The overloads that take functions return that function's value, and the overloads that take actions return nothing.

| Receiver | Overload | Returns |
| --- | --- | --- |
| `IResult` | `Match<T>(Func<T> onSuccess, Func<IResult, T> onFailure)` | `T` |
| `IResult` | `Match(Action onSuccess, Action<IResult> onFailure)` | `void` |
| `IResult<T>` | `Match<TOut>(Func<T, TOut> onSuccess, Func<IResult, TOut> onFailure)` | `TOut` |
| `IResult<T>` | `Match(Action<T> onSuccess, Action<IResult> onFailure)` | `void` |

`onFailure` receives the failure, so a `switch` expression inside it can handle each kind:

```csharp
string message = orderService.Create(customerEmail, total).Match(
    order => $"Created order {order.Id}.",
    failure => failure switch
    {
        NotFound => "No customer has this email.",
        DomainError(var reason) => reason,
        _ => "The order could not be created."
    });
```

Use the `Action` overloads to run a side effect for either outcome at the end of a chain:

```csharp
orderService.Create(customerEmail, total).Match(
    order => Console.WriteLine($"Created order {order.Id}."),
    failure => Console.WriteLine($"Order failed: {failure}"));
```

An expression lambda that calls a method with a return value, such as `value => set.Add(value)`, matches the `Func` overloads, so `Match` returns that value. Use a statement lambda, `value => { set.Add(value); }`, to run the `Action` overload.

## GetValueOrDefault

`GetValueOrDefault` returns the value of a success, or a default value for a failure.

| Receiver | Overload | Returns |
| --- | --- | --- |
| `IResult<T>` | `GetValueOrDefault()` | `T?` |
| `IResult<T>` | `GetValueOrDefault(T defaultValue)` | `T` |

Without an argument, a failure returns `default`, which is `null` for a reference type and, for example, `0` for an `int`. Pass `defaultValue` when `default` could also be a real value:

```csharp
decimal creditLimit = customerLookup.FindActive(customerEmail)
    .Map(customer => customer.CreditLimit)
    .GetValueOrDefault(0m);
```

## Sequence

`Sequence` combines a collection of results into one result. If every result is a success, it returns a success: a `Success` for `IResult`, or a `Success<IReadOnlyList<T>>` with the values in order for `IResult<T>`. Otherwise, it returns the first failure, converted with `MapFailure` for `IResult<T>`.

| Receiver | Overload | Returns |
| --- | --- | --- |
| `IEnumerable<IResult>` | `Sequence()` | `IResult` |
| `IEnumerable<IResult<T>>` | `Sequence()` | `IResult<IReadOnlyList<T>>` |

A collection of `IResult<T>` uses the generic overload, even though `IResult<T>` is also an `IResult`.

```csharp
IResult<IReadOnlyList<Customer>> result = customerEmails
    .Select(customerLookup.FindActive)
    .Sequence();
```

`Sequence` stops enumerating at the first failure, so the remaining lookups in this example do not run. An empty collection returns a success, which for `IResult<T>` holds an empty list.
