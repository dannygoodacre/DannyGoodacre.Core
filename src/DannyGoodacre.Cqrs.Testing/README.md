# DannyGoodacre.Cqrs.Testing

Tools for testing your own handlers, validators, and post-commit hooks through the real [DannyGoodacre.Cqrs](../DannyGoodacre.Cqrs/README.md) pipeline: a test host, a database-free transaction unit, and xUnit assertions for the pipeline's log events.

In this example, `PlaceOrder` is an `ITransactedStateCommand<Guid>`. Its handler uses an `IOrderRepository`, and a post-commit hook sends a confirmation through an `IEmailSender`; both are mocked with Moq.

```csharp
[Fact]
public async Task PlaceOrder_SavesInOneTransactionAndSendsTheConfirmation()
{
    var unit = new FakeTransactionUnit();
    var emailSender = new Mock<IEmailSender>();

    await using CqrsTestHost host = CqrsTestHost.Create(services => services
        .AddCqrsHandlers(typeof(PlaceOrderHandler).Assembly)
        .AddFakeTransactionUnit()
        .AddSingleton(unit)
        .AddSingleton(Mock.Of<IOrderRepository>())
        .AddSingleton(emailSender.Object));

    IResult<Guid> result = await host.SendAsync(new PlaceOrder("jane@example.com"));

    result.ShouldBeSuccess();
    Assert.Equal(1, unit.TransactionsCommitted);
    emailSender.Verify(x => x.SendConfirmationAsync("jane@example.com", It.IsAny<CancellationToken>()), Times.Once);
}

[Fact]
public async Task PlaceOrder_WhenSavingFails_ReturnsInternalErrorAndLogsIt()
{
    var unit = new FakeTransactionUnit { SaveChangesException = new InvalidOperationException("Database unavailable.") };

    await using CqrsTestHost host = CqrsTestHost.Create(services => services
        .AddCqrsHandlers(typeof(PlaceOrderHandler).Assembly)
        .AddFakeTransactionUnit()
        .AddSingleton(unit)
        .AddSingleton(Mock.Of<IOrderRepository>())
        .AddSingleton(Mock.Of<IEmailSender>()));

    IResult<Guid> result = await host.SendAsync(new PlaceOrder("jane@example.com"));

    result.ShouldBeInternalError();
    host.LogCollector.ShouldHaveLogged(CqrsLogEvent.TransactionFaulted, LogLevel.Error);
}
```

## Installation

```shell
dotnet add package DannyGoodacre.Cqrs.Testing
```

The package uses xUnit v3 and the `FakeLogger` from `Microsoft.Extensions.Diagnostics.Testing`. It includes [DannyGoodacre.Testing](../DannyGoodacre.Testing/README.md), so the result assertions are available too. It does not depend on a mocking library or on EF Core, so you keep your own. The types are in the `DannyGoodacre.Cqrs.Testing` namespace, and `AddFakeTransactionUnit` is in `DannyGoodacre.Cqrs`.

## CqrsTestHost

`CqrsTestHost.Create(configureServices)` adds fake logging, runs `configureServices`, where you call `AddCqrsHandlers`, register persistence, and swap in fakes, and then builds the provider with `ValidateScopes` and `ValidateOnBuild`. A handler, validator, or hook whose constructor dependency is not registered therefore fails `Create`, not the first request. [Open generic validators](../DannyGoodacre.Cqrs/docs/COMMANDS-AND-QUERIES.md#open-generic-validators) and persistence units are not checked: if a unit or a validator's dependency is missing, the first `SendAsync` or `QueryAsync` that needs it throws an `InvalidOperationException`.

| Member | Does |
| --- | --- |
| `SendAsync(ICommand)` | Sends a command without a return value and returns `IResult`. |
| `SendAsync<TResult>(ICommand<TResult>)` | Sends a command with a return value and returns `IResult<TResult>`. The type argument is inferred. |
| `QueryAsync<TResult>(IQuery<TResult>)` | Sends a query and returns `IResult<TResult>`. |
| `CreateScope()` | Creates a scope for arranging or inspecting state outside a request. |
| `LogCollector` | The `FakeLogCollector` of every log record written. |

Each `SendAsync` and `QueryAsync` call resolves the handler for the request's runtime type from a new scope, which is disposed after the call, so every request gets its own scoped services as it does in an application. The handler is the decorated pipeline, so the call covers validation, saving, transactions, hooks, and logging. A request with no registered handler throws an `InvalidOperationException` that names the request type.

Dispose the host with `await using` to dispose the provider and its services.

## FakeTransactionUnit

A database-free `ITransactionUnit` for handlers whose data access is mocked. `AddFakeTransactionUnit()` registers it as one scoped instance behind `IStateUnit` and `ITransactionUnit`.

- `ExecuteInTransactionAsync` runs the operation and counts a commit when the result is a success, or a rollback when it is a failure or the operation throws; the exception is rethrown. A nested call joins the open transaction, as `DbContextUnit` does.
- `SaveChangesCount`, `TransactionsStarted`, `TransactionsCommitted`, and `TransactionsRolledBack` count what happened.
- Set `SaveChangesException` to make `SaveChangesAsync` throw it, to test the `InternalError` path.
- Set `HasActiveTransaction` to `true` to simulate a transaction that the pipeline did not start.

Each request runs in its own scope, so to read the counters of the unit a request used, register your own instance as a singleton after `AddFakeTransactionUnit()`, as the example does. `IStateUnit` and `ITransactionUnit` then resolve to it in every scope.

## Log assertions

`FakeLogCollector.ShouldHaveLogged(CqrsLogEvent, LogLevel)` asserts that the pipeline wrote a [log event](../DannyGoodacre.Cqrs/docs/ARCHITECTURE.md#log-events), and returns the record for further checks. An overload takes the event ID as an `int`.

```csharp
host.LogCollector.ShouldHaveLogged(CqrsLogEvent.SaveChangesFaulted, LogLevel.Error);
```
