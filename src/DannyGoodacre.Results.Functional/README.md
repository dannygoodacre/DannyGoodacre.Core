# DannyGoodacre.Results.Functional

Extension methods that chain steps on [DannyGoodacre.Results](../DannyGoodacre.Results/README.md) results: `Map`, `Bind`, `Tap`, `Ensure`, `Then`, and their async forms. Each step runs only on the value of a successful result; a failure skips the rest of the chain.

## Installation

```shell
dotnet add package DannyGoodacre.Results.Functional
```

The methods are in the `DannyGoodacre.Results` namespace, so code that already uses the result types needs no new `using`.

## Chain steps

`Map` and `Bind` run a step on the value of a successful result. A failure skips the step and comes back as the same failure for the new value type, using [`MapFailure`](../DannyGoodacre.Results/docs/RESULTS.md#convert-a-failure-to-a-different-value-type).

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

A failed step skips the rest of the chain. The step lambdas capture the `CancellationToken`, so the methods take none. As with `Map` and `Bind`, an exception thrown by a step or by the awaited task is not caught. A `null` result, task, or step throws `ArgumentNullException` when the method is called, before a task is returned, even when the result is a failure.

The async methods do not resume on the caller's `SynchronizationContext`, so a step can run on a thread-pool thread. Do not touch UI elements or rely on the caller's context in a step. Data that flows with the execution context, such as `AsyncLocal` values, is unaffected.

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

