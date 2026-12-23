# Architecture

How the request pipeline is built, the order of its decorators, and the design principles behind it.

## Pipeline flow

Each handler is wrapped in decorators. Each decorator does one task and calls the next; the last one calls your handler.

### Command pipeline

```mermaid
flowchart LR
    Caller --> L[Logging decorator]
    L --> V[Validation decorator]
    V --> T[Transaction decorator]
    T --> S[State decorator]
    S --> H[Your handler]
```

| Step | Decorator | Applies to | Task |
| --- | --- | --- | --- |
| 1 | `CommandLoggingDecorator` | All commands | Logs the start and the outcome. Converts exceptions to `InternalError` and cancellations to `Canceled`. |
| 2 | `CommandValidationDecorator` | Commands with an `IValidator<T>` | Runs the validators. Returns `Invalid` if there are errors. |
| 3 | `TransactedStateCommandDecorator` | `ITransactedStateCommand` | Runs the handler and the save in a transaction, commits, then runs the post-commit hooks. |
| 4 | `StateCommandDecorator` | `IStateCommand` | Calls `SaveChangesAsync` after a successful handler, then runs the post-commit hooks, or defers them to the outermost commit if a pipeline transaction is open. |
| 5 | Handler | All commands | Runs the domain logic and returns an `IResult`. |

The state and transaction decorators wrap only state command handlers, so a plain `ICommand` passes through logging and validation only and needs no `IStateUnit` or `ITransactionUnit`. Each state command gets both persistence decorators; each one checks the command type at run time and simply calls the next step if it does not apply.

### Query pipeline

```mermaid
flowchart LR
    Caller --> L[Logging decorator]
    L --> V[Validation decorator]
    V --> H[Your handler]
```

| Step | Decorator | Task |
| --- | --- | --- |
| 1 | `QueryLoggingDecorator` | Logs the start and the outcome. Converts exceptions and cancellations to results. |
| 2 | `QueryValidationDecorator` | Runs the validators. Returns `Invalid<T>` if there are errors. |
| 3 | Handler | Reads the data and returns an `IResult<T>`. |

Queries have no persistence decorators, so a query cannot save data through the pipeline.

## How AddCqrsHandlers builds the pipeline

`AddCqrsHandlers` scans the assemblies, registers the validators, handlers, and post-commit hooks as scoped services, and then wraps each handler registration from the inside out:

| Order | Decorator | Position |
| --- | --- | --- |
| 1 | State | Innermost, next to the handler |
| 2 | Transaction | Around the state decorator |
| 3 | Validation | Around the transaction decorator |
| 4 | Logging | Outermost, next to the caller |

Each step replaces the registration with a factory that builds the new decorator around the previous service. The handler itself moves to a keyed registration under a private key, so the container creates and disposes it, includes it in `ValidateOnBuild` checks, and never returns it on its own. The decorator factories are compiled at startup with `ActivatorUtilities.CreateFactory`, so resolving a handler uses no reflection.

With `ValidateOnBuild`, the container checks the constructor dependencies of handlers, validators, and post-commit hooks, except those of [open generic validators](COMMANDS-AND-QUERIES.md#open-generic-validators). It cannot see into the decorator factories, so it does not check for `IStateUnit`, `ITransactionUnit`, or `ILogger<T>`. A missing one of these, or a missing dependency of an open generic validator, surfaces when an affected request's handler is resolved. Resolution throws to the caller instead of returning an `InternalError`, for example:

```text
System.InvalidOperationException: Unable to resolve service for type 'DannyGoodacre.Cqrs.IStateUnit' while attempting to activate 'DannyGoodacre.Cqrs.StateCommandDecorator`1[MyApp.PlaceOrder]'.
```

Each call to `AddCqrsHandlers` wraps only the handlers that it registers, so you can call it once per module. A handler, validator, or hook found by two calls, or in an assembly passed twice, is registered once. A handler you register yourself, outside `AddCqrsHandlers`, does not get the pipeline.

Handlers and hooks must be closed types. `AddCqrsHandlers` does not scan abstract types, so an abstract generic base class works through the closed classes derived from it. In the example project, `ListQueryHandler<TItem>` in [`Listing/ListQuery.cs`](../../DannyGoodacre.Cqrs.Examples/Listing/ListQuery.cs) is the base of `ListCustomersQueryHandler` and `ListPlansQueryHandler`, and `AuditHook<TCommand, TResult>` in [`Auditing/AuditHook.cs`](../../DannyGoodacre.Cqrs.Examples/Auditing/AuditHook.cs) is the base of one closed hook for each command. A non-abstract open generic handler or hook throws at startup, including one derived from such a base that is still open. Validators can be open generics; see [Open generic validators](COMMANDS-AND-QUERIES.md#open-generic-validators).

Each request has exactly one handler. A class inherits its base class's interfaces, so a class derived from a concrete handler is a second handler of the same request. `AddCqrsHandlers` throws at startup if a request type has more than one handler, of any handler interface or result type, in one call or across calls, and names each handler with its interface. A request can have several validators and hooks, but `AddCqrsHandlers` throws if one derives from a non-abstract validator or hook of the same interface, because the base would also run on its own. Make the base abstract to keep one class that does both, or remove the inheritance to run them as separate steps. [`DuplicateRegistrationTypes.cs`](../../../tests/DannyGoodacre.Cqrs.Examples.Tests/DuplicateRegistrationTypes.cs) in the example tests shows each case.

At startup, `AddCqrsHandlers` also throws `InvalidOperationException` if a type implements both `IQuery<T>` and a state command marker, if a non-abstract open generic type is a handler, a hook, or a validator that does not validate its own type parameter, if a request has more than one handler, if a validator or hook derives from a non-abstract one, if a post-commit hook targets a command that is not a state command, if a hook has no handler with a matching signature (see [Hook interfaces](POST-COMMIT-HOOKS.md#hook-interfaces)), if a closed validator is for an interface or abstract request type, or if a validator has no handler for its request (see [Validators](COMMANDS-AND-QUERIES.md#validators)). It runs every check before it changes the service collection, and one exception lists every problem it found.

### Why the order matters

- **Logging is outermost**, so it records every request, including those that fail validation, and catches every exception from the inner steps.
- **Validation is before persistence**, so invalid input never opens a transaction or touches the database. See [Validators](COMMANDS-AND-QUERIES.md#validators).
- **The transaction is outside the state decorator**, so saves from child commands happen inside the open transaction.
- **The state decorator is next to the handler**, so it saves only after the handler succeeds.

## Exception and cancellation handling

The pipeline never throws to the caller. The innermost decorator that catches an exception logs it and converts it to a result:

| Where it happens | Exception | Result | Log event |
| --- | --- | --- | --- |
| Before the handler starts | Caller's token already canceled | `Canceled` | `RequestCanceledPreExecution` (1003) |
| A validator, or the handler of a non-transacted request | `OperationCanceledException`, caller's token canceled | `Canceled` | `RequestCanceledMidExecution` (1005) |
| A validator, or the handler of a non-transacted request | Any other exception | `InternalError` | `RequestFaulted` (1006) |
| `SaveChangesAsync` of an `IStateCommand` | `OperationCanceledException`, caller's token canceled | `Canceled` | `SaveChangesCanceled` (2001) |
| `SaveChangesAsync` of an `IStateCommand` | Any other exception | `InternalError` | `SaveChangesFaulted` (2002) |
| Handler, save, or commit of an `ITransactedStateCommand` | `OperationCanceledException`, caller's token canceled | `Canceled` | `TransactionCanceled` (4001) |
| Handler, save, or commit of an `ITransactedStateCommand` | Any other exception | `InternalError` | `TransactionFaulted` (4002) |
| Post-commit hook | `OperationCanceledException` | Unchanged | `PostCommitHookCanceledMidExecution` (3001) |
| Post-commit hook | Any other exception | Unchanged | `PostCommitHookFaulted` (3002) |

An `OperationCanceledException` becomes `Canceled` only if the caller's token is canceled. Otherwise, for example after an `HttpClient` timeout, it is an unexpected fault and becomes `InternalError`.

## Log events

Every log entry uses an event ID from `CqrsLogEvent` and the request type as its category. Messages name the request by its type name, with the type arguments of a generic request written out, such as `'ListQuery<PlanDetails>' started`.

| ID | Event | Level | Meaning |
| --- | --- | --- | --- |
| 1001 | `RequestStarted` | Information | The request entered the pipeline. |
| 1002 | `RequestSucceeded` | Information | The request returned a success result. The message includes the elapsed time. |
| 1003 | `RequestCanceledPreExecution` | Warning | The token was canceled before the request started. |
| 1004 | `RequestFailed` | Warning | The request returned a failure result. The message includes the elapsed time and the result. |
| 1005 | `RequestCanceledMidExecution` | Warning | The request was canceled while running. The message includes the elapsed time. |
| 1006 | `RequestFaulted` | Error | The request threw an exception. The message includes the elapsed time. |
| 1007 | `RequestValidationFailed` | Warning | A validator reported errors. The message carries no errors; the 1004 entry that follows has them. |
| 2001 | `SaveChangesCanceled` | Warning | The save was canceled. |
| 2002 | `SaveChangesFaulted` | Error | The save threw an exception. |
| 3001 | `PostCommitHookCanceledMidExecution` | Warning | A hook threw `OperationCanceledException`. The message names the hook. |
| 3002 | `PostCommitHookFaulted` | Error | A hook threw an exception. The message names the hook. Monitor this event for lost side effects. |
| 3003 | `PostCommitHookInUnmanagedTransaction` | Warning | The pipeline runs hooks inside a transaction that the pipeline did not start. |
| 4001 | `TransactionCanceled` | Warning | The transaction was canceled. |
| 4002 | `TransactionFaulted` | Error | The transaction threw an exception. |

The elapsed time in 1002, 1004, 1005 and 1006 runs from the start of the logging decorator to the outcome. It covers validation, the handler, the save and transaction commit, and the post-commit hooks that run for that request. A child command's hooks are deferred to the outermost commit, so they count toward the outermost request, not the child. 1003 and 1007 carry no time.

Because the logging decorator is outermost, a failure from an inner decorator is logged twice: once by the inner decorator (for example 2002) and once as `RequestFailed` (1004).

## Scopes and service lifetimes

Every service the pipeline uses is scoped: handlers and their decorators, validators, post-commit hooks, `IStateUnit` and `ITransactionUnit` (which you register, normally with `AddEntityFrameworkUnits<TDbContext>()`), and the internal `PostCommitScope` that holds the deferred hooks of child commands and records whether a child command failed inside the transaction.

They must come from one service scope, so that they share one `DbContext`, one transaction, and one list of deferred hooks. EF Core already requires this, because a child command joins the outer transaction only if it uses the same `DbContext`, so the pipeline adds no new constraint. In practice:

| Expectation | What happens otherwise |
| --- | --- |
| Each unit of work, such as an HTTP request or a message, has its own service scope. | Handlers resolved from the root provider share one scope across all requests, so one request's hooks can follow another's transaction. EF Core also does not support the shared `DbContext`. |
| Child commands in one scope run one after another. | `PostCommitScope` is not thread-safe, and EF Core does not allow parallel work on one `DbContext`. |
| Interleaved operations, for example in a Blazor Server circuit, each have their own scope or `DbContext`. | One operation's hooks can wait for another operation's transaction. |
| Transactions start through `ITransactedStateCommand`. | Hooks can run before the real commit. See [Transactions the pipeline did not start](POST-COMMIT-HOOKS.md#transactions-the-pipeline-did-not-start). |

Sending a child command in a separate scope is not an error. Its `DbContext` is outside the outer transaction, so its save commits and its hooks run immediately, which matches the data.

## Design principles

1. **Handlers contain domain logic only.** The pipeline logs, validates, saves, and manages transactions.
2. **The marker interface sets the behavior.** The request type, not the handler, tells the pipeline what to do.
3. **Results, not exceptions.** Handlers return results for expected outcomes. Exceptions are for unexpected faults.
4. **Queries are read-only.** Enforced at startup.
5. **Side effects happen after the commit.** External calls go in [post-commit hooks](POST-COMMIT-HOOKS.md), which do not run if the save fails.
6. **One transaction per request.** Only the outermost `ITransactedStateCommand` opens a transaction; child commands join it.
