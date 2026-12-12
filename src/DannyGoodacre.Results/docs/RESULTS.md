# Results

Reference for creating and reading results and converting failures. The [README](../README.md#outcome-types) lists the outcome types; [ERRORS.md](ERRORS.md) and [VALIDATION.md](VALIDATION.md) describe the `Error` and `ValidationState` types that failures carry.

## Interfaces

| Interface | Purpose |
| --- | --- |
| `IResult` | The base contract for all results. Has `IsSuccess` and `IsFailure`. |
| `IResult<out T>` | A result that carries a `T` on success. Derives from `IResult`, and is covariant: an `IResult<string>` is also an `IResult<object>`. |
| `ISuccessResult` | A marker implemented by `Success` and `Success<T>`. |

All outcome types are records. Each generic failure type derives from its non-generic type, so `NotFound<T>` is also a `NotFound`. `Success<T>` does not derive from `Success`; both implement `ISuccessResult`.

The outcome types are a closed set. Do not implement `IResult`, `IResult<T>`, or `ISuccessResult` on your own types: `MapFailure` throws `ArgumentOutOfRangeException` for a type it does not know, and `IsSuccess` treats any type that does not implement `ISuccessResult` as a failure.

### IsSuccess and IsFailure

`IsSuccess` is `true` when the result implements `ISuccessResult`; `IsFailure` is its opposite.

Both are default interface members, so C# only exposes them through a variable of an interface type. A constructor such as `new DomainError("...")` produces the concrete type, so declare the variable as `IResult` or `IResult<T>` rather than `var`:

```csharp
IResult result = new DomainError("The basket is empty.");

bool failed = result.IsFailure;
```

Method return values are already typed as `IResult` or `IResult<T>`, so they need no extra step.

## Create results

Create a result with its record constructor, for example `new NotFound<Customer>()` or `new Conflict<Guid>("...")`. In a method that returns `IResult<T>`, use the generic types, because a non-generic failure is not an `IResult<T>`.

```csharp
public IResult<Customer> FindActive(string email)
{
    Customer? customer = store.FindByEmail(email);

    if (customer is null)
    {
        return new NotFound<Customer>();
    }

    if (!customer.IsActive)
    {
        return new DomainError<Customer>("The customer account is closed.");
    }

    return new Success<Customer>(customer);
}
```

The static `Result` and `Result<T>` classes provide equivalent factory methods, such as `Result<Customer>.NotFound()`, which return `IResult` or `IResult<T>`.

## Read results

Use `IsSuccess` or `IsFailure` when you need neither the value nor the failure details, and a positional pattern on `Success<T>` to get the value:

```csharp
IResult<Customer> result = lookup.FindActive("jane@example.com");

if (result.IsFailure)
{
    return;
}

if (result is Success<Customer>(var customer))
{
    Console.WriteLine(customer.Email);
}
```

`Success<T>` matches only the exact value type. An `IResult<Dog>` can be assigned to an `IResult<Animal>`, but its success is still a `Success<Dog>`, so `is Success<Animal>` is false. Use `Map` or `Bind` to read the value of such a result; both run on it.

Use a `switch` expression to handle every outcome. Non-generic patterns such as `NotFound` also match the generic types, so one pattern works for every `T`:

```csharp
string message = result switch
{
    Success<Customer>(var customer) => $"Found {customer.Email}.",
    Invalid(var validationState) => validationState.ToString(),
    NotFound => "No customer has this email.",
    Conflict(var conflictMessage) => conflictMessage,
    DomainError(var reason) => reason,
    Canceled => "The search was canceled.",
    InternalError(var error) => $"Unexpected fault: {error.Code}",
    _ => "Unknown result."
};
```

## Convert a failure to a different value type

A method that returns `IResult<TOut>` cannot return an `IResult<TIn>` failure directly. `MapFailure<TOut>()` creates the same kind of failure for the new value type and keeps its data:

```csharp
public IResult<Order> Create(string customerEmail, decimal total)
{
    IResult<Customer> customerResult = customerLookup.FindActive(customerEmail);

    if (customerResult is not Success<Customer>(var customer))
    {
        return customerResult.MapFailure<Order>();
    }

    return new Success<Order>(new Order(Guid.NewGuid(), customer.Id, total));
}
```

Call `MapFailure` only after you confirm that the result is a failure; it throws for a success. A method that returns non-generic `IResult` does not need it, because `IResult<T>` is also an `IResult`.

## Chain steps

`Map` and `Bind` run a step on the value of a successful result. A failure skips the step and comes back as the same failure for the new value type, using `MapFailure`.

- `Map` takes a step that returns a plain value and wraps it in a `Success`.
- `Bind` takes a step that returns an `IResult<TOut>`, so the step can fail.

```csharp
public IResult<PlayerJoined> Join(string name)
    => PlayerName.Create(name)
        .Bind(playerName => FindSeat(playerName))
        .Map(seat => new PlayerJoined(seat));
```

Use `Bind` when the step returns a result. A step that returns a result passed to `Map` gives an `IResult<IResult<TOut>>`. An exception thrown by a step is not caught.

### Async steps

`MapAsync` and `BindAsync` do the same when a `Task` is involved. They return a `Task<IResult<TOut>>`, so one `await` at the start covers the whole chain. If the chain has a `Task` anywhere, use the `Async` pair; the compiler picks the overload from the source and the lambda.

| Source | Step | Methods |
| --- | --- | --- |
| `IResult<T>` | synchronous | `Map`, `Bind` |
| `IResult<T>` | returns a `Task` | `MapAsync`, `BindAsync` |
| `Task<IResult<T>>` | synchronous | `MapAsync`, `BindAsync` |
| `Task<IResult<T>>` | returns a `Task` | `MapAsync`, `BindAsync` |

Only `Task` is supported, not `ValueTask`. A step can be an `async` lambda, a lambda that returns a `Task`, or a method group.

```csharp
public async Task<IResult<Guid>> PayAsync(Guid orderId, CancellationToken cancellationToken)
    => await orders.GetAsync(orderId, cancellationToken)
        .BindAsync(order => payments.ChargeAsync(order.Total, cancellationToken))
        .MapAsync(async receipt =>
        {
            await emails.SendReceiptAsync(receipt, cancellationToken);
            return receipt.Id;
        });
```

A failed step skips the rest of the chain. The step lambdas capture the `CancellationToken`, so the methods take none. As with `Map` and `Bind`, an exception thrown by a step or by the awaited task is not caught.

### Lambdas that need a return type

The compiler cannot always infer `TOut` from the records a `Bind` or `BindAsync` lambda returns, and reports `CS0411`. Give the lambda an explicit return type when it:

- is `async` and returns a constructed record, such as `new Success<string>("x")`
- returns more than one type of record, such as a `NotFound<string>` or a `Success<string>`

```csharp
IResult<string> bound = result.Bind(IResult<string> (v) => v > 1
    ? new NotFound<string>()
    : new Success<string>("x"));

IResult<string> boundAsync = await result.BindAsync(async Task<IResult<string>> (v) =>
{
    await Task.Yield();

    if (v > 1)
    {
        return new NotFound<string>();
    }

    return new Success<string>("x");
});
```

### Side effects and rules

`Tap` runs a side effect on the value of a successful result and returns the same result, so the chain continues.

`Ensure` checks a rule on the value of a successful result. If the rule is not satisfied, it returns the failure that `onFailure` creates; otherwise it returns the same result. `onFailure` must return a failure, because `Ensure` returns its result without checking it. A failure passes through both unchanged and skips the step.

```csharp
public IResult<Seat> TakeSeat(Guid seatId)
    => FindSeat(seatId)
        .Ensure(seat => !seat.IsTaken, seat => new DomainError<Seat>($"Seat {seat.Number} is taken"))
        .Tap(seat => seat.Take());
```

Both have the same async forms as `Map` and `Bind`: `TapAsync` takes a step that returns a `Task`, and `EnsureAsync` takes a rule that returns a `Task<bool>`, in the same combinations of source and step.

`TapAsync` and `EnsureAsync` await a step that returns a `Task`, including an `async` lambda. Two similar calls compile but do not await the step, so the chain continues before it finishes and you cannot catch its exceptions:

- **An `async` lambda passed to `Tap`.** The compiler gives no warning. Always use `TapAsync` for an async side effect.
- **A `ValueTask` step passed to `TapAsync` on a `Task<IResult<T>>`.** Await it inside an `async` lambda:

```csharp
await source.TapAsync(async value => await SaveValueTaskAsync(value));
```

### Steps with no value

`Then` runs a step that returns a non-generic `IResult`, such as saving changes. Use `Bind` when the next step returns a value you keep using, and `Then` when it only has to succeed. A failure comes back unchanged and skips the step. After `Then` there is no value to chain on.

```csharp
public Task<IResult> CreateAsync(string name, int numberOfDecks, CancellationToken cancellationToken)
    => TableAggregate.Create(name, numberOfDecks)
        .ThenAsync(table => repository.SaveAsync(table, cancellationToken));
```

`ThenAsync` has the same source and step combinations as `MapAsync` and `BindAsync`. A step that returns a `Task<IResult<TOut>>` does not convert to a `Task<IResult>`, because `Task<T>` is not covariant. Await it inside an `async` lambda instead: `async table => await repository.FindAsync(table, cancellationToken)`.

## Equality

Results use record value equality.

- `new Success<int>(5)` equals `new Success<int>(5)`.
- `Success<T>` compares `Value` with `T`'s own equality, so a `T` without value equality, such as `List<int>`, compares by reference.
- `new NotFound()` does not equal `new NotFound<int>()`, because the types differ.
- `Invalid` compares its `ValidationState` by content, so two `Invalid` results with the same errors are equal.
