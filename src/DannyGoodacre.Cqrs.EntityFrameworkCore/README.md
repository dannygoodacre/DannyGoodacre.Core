# DannyGoodacre.Cqrs.EntityFrameworkCore

Entity Framework Core persistence for [DannyGoodacre.Cqrs](../DannyGoodacre.Cqrs/README.md). It provides `DbContextUnit<TDbContext>`, which implements the pipeline's `IStateUnit` and `ITransactionUnit` on one `DbContext`, so state commands save and run in transactions through EF Core.

## Installation

```shell
dotnet add package DannyGoodacre.Cqrs.EntityFrameworkCore
```

## Registration

Register your `DbContext` as usual, then call `AddEntityFrameworkUnits<TDbContext>()`:

```csharp
services.AddDbContext<AppDbContext>(options => options.UseSqlServer(
    connectionString,
    sql => sql.EnableRetryOnFailure()));

services.AddEntityFrameworkUnits<AppDbContext>();

services.AddCqrsHandlers(typeof(Program).Assembly);
```

`AddEntityFrameworkUnits<TDbContext>()` registers one scoped `DbContextUnit<TDbContext>` and resolves both `IStateUnit` and `ITransactionUnit` to it. Sharing one instance is what lets child state commands save inside the outer command's transaction. The units use whichever provider and execution strategy you configure on the `DbContext`.

The pipeline saves one `DbContext` per scope, so the units can be registered for only one `DbContext` type. Calling `AddEntityFrameworkUnits` for a second type throws `InvalidOperationException` and leaves the service collection unchanged. Calling it again with the same type does nothing.

Your application can still register and use other `DbContext` types. The pipeline does not save them or include them in its transaction, so either move the entities that your commands change into the `DbContext` that has the units, or call `SaveChangesAsync` on the other one yourself. A save you make yourself is not undone when the command's transaction rolls back.

## Behavior

- `SaveChangesAsync` calls `DbContext.SaveChangesAsync`.
- `HasActiveTransaction` is `true` when `DbContext.Database.CurrentTransaction` is not `null`. It does not see an ambient `System.Transactions.TransactionScope`, which is not supported.
- `ExecuteInTransactionAsync` gets the execution strategy from `DbContext.Database.CreateExecutionStrategy()` and, inside it, opens a transaction, runs the operation, and commits on success. With a retrying strategy, a transient fault replays the whole operation, including when the fault hits after the commit already succeeded, so write handlers that are safe to run twice. See [Execution strategy retries](../DannyGoodacre.Cqrs/docs/PERSISTENCE.md#execution-strategy-retries) and [Failures during commit](../DannyGoodacre.Cqrs/docs/PERSISTENCE.md#failures-during-commit).
- If a transaction is already open on the `DbContext`, `ExecuteInTransactionAsync` runs the operation inside it rather than starting a second one. See [Nested transactions](../DannyGoodacre.Cqrs/docs/PERSISTENCE.md#nested-transactions).
- With a retrying strategy, a transaction you open by hand must itself run inside `Database.CreateExecutionStrategy().ExecuteAsync`, or the units' `SaveChangesAsync` throws. You own the commit of such a transaction; see [Transactions you open yourself](../DannyGoodacre.Cqrs/docs/PERSISTENCE.md#transactions-you-open-yourself).

| Event | `DbContextUnit<TDbContext>` | Pipeline result |
| --- | --- | --- |
| Handler returns a failure | Rolls back and clears the change tracker. | The handler result |
| Handler or `SaveChangesAsync` throws | Does not commit, clears the change tracker, rethrows. | `InternalError` |
| The operation is canceled | Does not commit, clears the change tracker, rethrows. | `Canceled` |
| All steps succeed | Commits. | The handler result |

Clearing the change tracker detaches every entity that the `DbContext` tracks, not only those from the failed steps, so a later save in the scope cannot write the failed changes by accident. Entities loaded or saved earlier in the scope are detached too: load them again before you change them, or the changes are not saved.

The table describes the outermost call, when it starts the transaction. A call that finds a transaction already open runs inside it, and does not commit, roll back, or clear the change tracker. A transacted command succeeds or fails as a whole: if any child command fails, for any reason including validation, nothing is committed. The outermost command rolls back and returns `InternalError`, even if its handler carried on. A failed child query does not count. See [Nested transactions](../DannyGoodacre.Cqrs/docs/PERSISTENCE.md#nested-transactions).

For a data store other than EF Core, implement the two interfaces yourself, using [`DbContextUnit.cs`](DbContextUnit.cs) as the reference. See [Custom implementation](../DannyGoodacre.Cqrs/docs/PERSISTENCE.md#custom-implementation).
