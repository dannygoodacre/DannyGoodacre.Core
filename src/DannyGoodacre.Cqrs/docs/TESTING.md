# Testing

How to test code that uses DannyGoodacre.Cqrs. Two packages help:

- [DannyGoodacre.Testing](../../DannyGoodacre.Testing/README.md) provides xUnit assertions for results, such as `Guid id = result.ShouldBeSuccess();` and `result.ShouldBeConflict("...")`.
- [DannyGoodacre.Cqrs.Testing](../../DannyGoodacre.Cqrs.Testing/README.md) provides `CqrsTestHost`, which sends requests through the real pipeline, `FakeTransactionUnit`, a database-free persistence unit, and `ShouldHaveLogged`, an xUnit assertion that the pipeline wrote a given [log event](ARCHITECTURE.md#log-events).

## Pipeline tests

To test a request through the full pipeline, use `CqrsTestHost` from [DannyGoodacre.Cqrs.Testing](../../DannyGoodacre.Cqrs.Testing/README.md#cqrstesthost). Register the application's services as the application does, including `AddCqrsHandlers` and the persistence units, and send each request; the host resolves the decorated pipeline from a new scope for each request, so the test covers validation, saving, transactions, and hooks together.

When the handler's data access is mocked, register [`FakeTransactionUnit`](../../DannyGoodacre.Cqrs.Testing/README.md#faketransactionunit) as the persistence unit. When the test is about database behaviour, such as constraints, queries, or what a rollback discards, register the real `DbContext` and `AddEntityFrameworkUnits` instead, for example with an in-memory SQLite database.

- A hook failure does not change the command result. A mocked hook dependency that should not be called needs an explicit `Times.Never` check; a strict mock alone does not fail the test.
- To check that a hook runs after the commit, record whether a transaction is open when the hook runs. The request's scope, and its `DbContext`, are not available to the test, so read it from a service that outlives the request. The example tests use an EF Core interceptor that counts transactions:

```csharp
emailSender
    .Setup(x => x.SendWelcomeEmailAsync("jane@example.com", "Jane Doe", It.IsAny<CancellationToken>()))
    .Callback(() => transactionOpenWhenHookRan = databaseActivity.HasOpenTransaction)
    .Returns(Task.CompletedTask);
```

The example project's tests, in [`tests/DannyGoodacre.Cqrs.Examples.Tests`](../../../tests/DannyGoodacre.Cqrs.Examples.Tests), are the reference for using DannyGoodacre.Cqrs.Testing. The pipeline tests build `CqrsTestHost` on an in-memory SQLite database with an EF Core interceptor that records SQL commands and transactions, and cover saving, validation short-circuits, conflicts, nested transactions, rollback, and hook timing. The fake unit tests send the same commands with the repositories mocked and `FakeTransactionUnit` in place of the database. [EXAMPLES.md](EXAMPLES.md#files) lists the files.

## Testing a handler without the pipeline

Constructing a handler directly bypasses every decorator: nothing validates, saves, or runs hooks. An orchestrator handler can be tested this way by giving it mocks of its child handler interfaces that return results.
