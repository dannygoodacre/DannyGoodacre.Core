# Persistence

How the pipeline connects to a database: the `IStateUnit` and `ITransactionUnit` contracts, the EF Core implementation `DbContextUnit<TDbContext>`, and EF Core execution strategy retries.

## Contracts

The persistence decorators know nothing about EF Core. They depend on two interfaces.

### IStateUnit

```csharp
public interface IStateUnit
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    bool HasActiveTransaction => false;
}
```

`SaveChangesAsync` writes all pending changes in the scope and returns the number of entries written. The state decorator calls it after a successful `IStateCommand` handler.

`HasActiveTransaction` reports whether a transaction is open on the unit. The pipeline reads it only when post-commit hooks are about to run, to detect a transaction it did not start (event 3003; see [Transactions the pipeline did not start](POST-COMMIT-HOOKS.md#transactions-the-pipeline-did-not-start)). The default returns `false`, so existing implementations still compile; implement it to turn on the detection.

### ITransactionUnit

```csharp
public interface ITransactionUnit : IStateUnit
{
    Task<TResultWrapper> ExecuteInTransactionAsync<TResultWrapper>(
        Func<CancellationToken, Task<TResultWrapper>> operation,
        CancellationToken cancellationToken = default)
        where TResultWrapper : IResult;
}
```

`ExecuteInTransactionAsync` runs `operation` in one transaction. An implementation must:

| Outcome of `operation` | Required action |
| --- | --- |
| Returns a result where `IsSuccess` is `true` | Commit, then return the result. |
| Returns a result where `IsFailure` is `true` | Roll back, then return the result. |
| Throws an exception | Roll back, then rethrow. |

The transaction decorator calls it for each `ITransactedStateCommand`, and inside the operation calls the handler and then `SaveChangesAsync`. The operation is a delegate rather than a value so that the unit can run it again after a transient fault; see [Execution strategy retries](#execution-strategy-retries).

## Registration

For EF Core, [DannyGoodacre.Cqrs.EntityFrameworkCore](../../DannyGoodacre.Cqrs.EntityFrameworkCore/README.md) provides `DbContextUnit<TDbContext>`, which implements both contracts on one `DbContext`. `AddEntityFrameworkUnits<TDbContext>()` registers one scoped instance as both `IStateUnit` and `ITransactionUnit`, and throws if the units are already registered for another `DbContext` type; see [Registration](../../DannyGoodacre.Cqrs.EntityFrameworkCore/README.md#registration). Its README describes how it commits, rolls back, and retries. For any other data store, see [Custom implementation](#custom-implementation).

> **Warning:** If you register the units yourself, register one instance for both interfaces. Child state commands must save on the same `DbContext` that holds the transaction.

> **Note:** The pipeline resolves both interfaces for every state command handler, so register them in any application that sends state commands. Queries and plain `ICommand`s do not need them.

## Nested transactions

An EF Core connection can have only one active transaction. Child commands inside an `ITransactedStateCommand` never start a second one:

1. The outermost `ITransactedStateCommand` calls `ExecuteInTransactionAsync`. No transaction is open, so the unit opens one.
2. A child `IStateCommand` only calls `SaveChangesAsync`; the state decorator never opens a transaction. `IStateUnit` and `ITransactionUnit` resolve to the same scoped `DbContextUnit<TDbContext>`, so the save runs on the `DbContext` that holds the outer transaction. EF Core writes inside it without committing. The database applies its constraints, and later steps can read the rows.
3. A child `ITransactedStateCommand` calls `ExecuteInTransactionAsync`. The unit sees the open transaction and runs the operation inside it.
4. Only the outermost call commits. If a later step fails, the rollback also removes the rows from earlier child saves.

A transacted command succeeds or fails as a whole: if any child command fails, for any reason including validation, nothing is committed. That covers a failure result, an exception, a cancellation, and a plain `ICommand` child, even if the parent handles the failure and carries on: the outermost command rolls back and returns `InternalError`. A failed child query does not count. Return the child's failure instead, for example with `MapFailure`, or the caller gets that generic error rather than the child's. To choose between steps, check first, for example with a query. To carry on after a step that may fail, run that step outside the transaction.

Outside a transaction, a failed child `IStateCommand` is not rolled back. The state decorator skips its save, but the changes its handler made stay tracked in the shared `DbContext` until the service scope ends. The scope is usually the whole HTTP request or message, not just the command, so any later save in it writes them: the parent's own save, another child's, or that of the next command sent in the same scope. To follow the intended use of these packages and of CQRS, avoid all three: return a failure as soon as you receive it, send one top-level command per scope, and make a workflow whose steps must succeed or fail together an `ITransactedStateCommand`.

The example tests in [`OnboardCustomerPipelineTests.cs`](../../../tests/DannyGoodacre.Cqrs.Examples.Tests/OnboardCustomerPipelineTests.cs) prove this on SQLite. In `HandleAsync_WhenAllStepsSucceed_CommitsOneTransactionAndThenSendsEmail`, onboarding calls `SaveChangesAsync` twice, but only one transaction starts and commits. In `HandleAsync_WhenPlanDoesNotExist_RollsBackTheSavedCustomer`, the child command sends `INSERT INTO "Customers"`, and after the rollback the table is empty.

### Transactions you open yourself

If the application opens a transaction with `Database.BeginTransactionAsync`, the unit sees it and runs the operations of `ITransactedStateCommand`s inside it, as in step 3 above. With a retrying strategy, open it inside `Database.CreateExecutionStrategy().ExecuteAsync`, or the unit's `SaveChangesAsync` throws and the pipeline returns `InternalError`.

The application owns the commit of such a transaction. The pipeline does not roll it back for you, and it does not clear the change tracker, so a failed command's changes are still tracked and your own save and commit write them. Check every result, and roll back when one fails. Only transactions on the `DbContext` are detected; an ambient `System.Transactions.TransactionScope` is not supported.

## Execution strategy retries

With `EnableRetryOnFailure`, EF Core uses a retrying execution strategy that repeats an operation after a transient fault. Such a strategy does not allow a transaction that you open directly. `BeginTransactionAsync` outside the strategy succeeds, but the first operation run in that transaction, for example `SaveChangesAsync`, throws `InvalidOperationException`. The whole transaction must run inside `IExecutionStrategy.ExecuteAsync`.

That is why `ITransactionUnit` receives the work as a delegate. The unit gets the strategy from `DbContext.Database.CreateExecutionStrategy()` and, inside `strategy.ExecuteAsync`, opens the transaction, runs the operation, and commits. After a transient fault it clears the change tracker, and the strategy runs the whole operation again, including the handler and every child command.

### State commands and retries

A standalone `IStateCommand` does not use `ITransactionUnit` or an execution strategy. A retrying strategy retries its `SaveChangesAsync` call, but the pipeline does not run the handler again, so the handler's decisions are not remade on fresh data. When a handler has to run again on retry, use an `ITransactedStateCommand`. A child state command runs inside the outer execution strategy, so the outer retry replays it. A custom `IStateUnit` gets no retries from the pipeline; it has to retry inside `SaveChangesAsync` itself.

### Handlers that can run more than once

Because the strategy replays the whole operation, the handler of an `ITransactedStateCommand`, and every child it calls, can run more than once for one request. Anything that must happen exactly once belongs in a post-commit hook, which runs once, after the commit.

### Failures during commit

If the commit reaches the database but the client then sees a transient error, for example the connection drops before the acknowledgment, the strategy cannot tell that the transaction committed. The unit passes no `verifySucceeded` delegate, so the strategy treats the commit as failed and runs the whole operation again on data that is already committed. A plain insert writes its row twice. A handler that rejects duplicates, such as the example onboarding command, finds its own earlier work and returns `Conflict`, so the caller sees a failure for a request that succeeded, and the post-commit hooks never run. These failures are rare, but retries do not give exactly-once behavior.

To be safe against this, either:

- make the handler idempotent, for example by choosing the key on the client and checking for the row before writing it, so a replay finds its own earlier work and returns the same success; or
- implement `ITransactionUnit` yourself and pass a `verifySucceeded` delegate to `strategy.ExecuteAsync` that checks whether the transaction committed, as in [Transaction commit failure and the idempotency issue](https://learn.microsoft.com/en-us/ef/core/miscellaneous/connection-resiliency#transaction-commit-failure-and-the-idempotency-issue).

[`DbContextUnitTests.cs`](../../../tests/DannyGoodacre.Cqrs.EntityFrameworkCore.Tests/DbContextUnitTests.cs) shows both replays: a fault before the commit leaves one row, and a fault after the commit leaves two.

### Custom implementation

To use a different data store, or change the EF Core behavior, implement `ITransactionUnit` yourself (it extends `IStateUnit`, so one class covers both), using [`DbContextUnit.cs`](../../DannyGoodacre.Cqrs.EntityFrameworkCore/DbContextUnit.cs) as the reference. Your implementation must:

1. Run the operation inside an already open transaction rather than start a second one.
2. Otherwise start a transaction, inside the store's execution strategy if it has one.
3. Commit on a success result and roll back on a failure result.
4. On an exception, not commit, clear tracked changes, and rethrow.
5. Implement `HasActiveTransaction`, so the pipeline can detect transactions it did not start.
6. Be registered as one scoped instance for both `IStateUnit` and `ITransactionUnit`, as `AddEntityFrameworkUnits<TDbContext>()` does.
