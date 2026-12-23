# Changelog

All packages are released together at the same version.

## [1.0.0-alpha.9](https://github.com/dannygoodacre/DannyGoodacre.Core/compare/v1.0.0-alpha.8...v1.0.0-alpha.9) (2026-12-23)


### ⚠ BREAKING CHANGES

* **cqrs:** `IValidator<TRequest>` is invariant (the `in` modifier is removed). Replace a validator of an interface or abstract request with an open generic validator, `V<TRequest> : IValidator<TRequest> where TRequest : IBase`, and register a handler for every validated request.
* **cqrs:** rename `CqrsLogEvent.PostCommitFaulted` to `PostCommitHookFaulted`. Log `EventId.Name` values and the 1007, 3001, 3002 and 3003 message texts changed.
* **cqrs:** a transacted command whose handler carries on after any child command fails (a failure result, a validation failure, an exception or a cancellation, including a plain `ICommand` child) now rolls back entirely and returns `InternalError`, where it previously committed, including the failed child's changes. Return the child's failure (for example with `MapFailure`), or run a step you need to recover from outside the transaction.
* **results:** `Conflict`, `DomainError`, `Conflict<T>` and `DomainError<T>` created with an empty or whitespace message now have the default message, which changes their `Message`, `ToString()` and equality. Pass a non-blank message to keep your own text.

### Bug Fixes

* **cqrs-efcore:** do not cancel the rollback of a failed result ([#123](https://github.com/dannygoodacre/DannyGoodacre.Core/issues/123)) ([7885619](https://github.com/dannygoodacre/DannyGoodacre.Core/commit/7885619b9d609393b099804fa731a83e40ea1758))
* **cqrs:** align log event names with CqrsLogEvent and name the failing hook ([#116](https://github.com/dannygoodacre/DannyGoodacre.Core/issues/116)) ([d3772be](https://github.com/dannygoodacre/DannyGoodacre.Core/commit/d3772be3da4ab399fd5add273db173f2422e012c))
* **cqrs:** fail the whole transaction when a child command fails ([#112](https://github.com/dannygoodacre/DannyGoodacre.Core/issues/112)) ([8fa1e93](https://github.com/dannygoodacre/DannyGoodacre.Core/commit/8fa1e93f7c1cc64306c1a8ff0b98f8deadadf35a))
* **cqrs:** reject validators that would never run ([#121](https://github.com/dannygoodacre/DannyGoodacre.Core/issues/121)) ([993a75d](https://github.com/dannygoodacre/DannyGoodacre.Core/commit/993a75d53114b35f6fc3c3fdbee5dcca1459156b))
* **results:** make ValidationState.Errors a snapshot that never changes once returned ([#115](https://github.com/dannygoodacre/DannyGoodacre.Core/issues/115)) ([474ac53](https://github.com/dannygoodacre/DannyGoodacre.Core/commit/474ac53e9da1f50ea20cc9e6c46cf2f69a193da4))
* **results:** throw ArgumentNullException for null arguments and normalise blank failure messages ([#110](https://github.com/dannygoodacre/DannyGoodacre.Core/issues/110)) ([3a72e13](https://github.com/dannygoodacre/DannyGoodacre.Core/commit/3a72e13c68a399ad772410950a45212bfb6c367f))
* **testing:** lower the xunit.v3.assert dependency floor to 1.0.0 ([#111](https://github.com/dannygoodacre/DannyGoodacre.Core/issues/111)) ([4b1a878](https://github.com/dannygoodacre/DannyGoodacre.Core/commit/4b1a8783f0920b743549893ab759612843b5a574))
* **testing:** make assertion failure messages describe what went wrong ([#109](https://github.com/dannygoodacre/DannyGoodacre.Core/issues/109)) ([ad6abe8](https://github.com/dannygoodacre/DannyGoodacre.Core/commit/ad6abe8b35b58a2ea8194b2689afb9040e0e4f6e))
* use ConfigureAwait(false) in library code ([#122](https://github.com/dannygoodacre/DannyGoodacre.Core/issues/122)) ([69ce5d3](https://github.com/dannygoodacre/DannyGoodacre.Core/commit/69ce5d3bb042838de55511e06268cbd9c959c0f8))

## [1.0.0-alpha.8](https://github.com/dannygoodacre/DannyGoodacre.Core/compare/v1.0.0-alpha.7...v1.0.0-alpha.8) (2026-12-14)


### ⚠ BREAKING CHANGES

* **results:** give every outcome type a consistent one-line ToString ([#107](https://github.com/dannygoodacre/DannyGoodacre.Core/issues/107))
* **cqrs:** value-returning commands must declare their result type.
    - A command handled by `ICommandHandler<TCommand, TResult>` or hooked by
    `IPostCommitHook<TCommand, TResult>` must implement `ICommand<TResult>`,
    `IStateCommand<TResult>` or `ITransactedStateCommand<TResult>` in place
    of `ICommand`, `IStateCommand` or `ITransactedStateCommand`, e.g.
    `record RegisterCustomerCommand(...) : IStateCommand<Guid>`.
    - `IQuery<TResult>` is no longer covariant.
    - The handler and post-commit hook interfaces are no longer
    contravariant. The pipeline always resolved them by exact type, so only
    code that assigns a base-type handler or hook to a derived-type variable
    is affected.
    - A request with more than one handler of any shape now fails at
    startup, and the startup error message is grouped by request type.
* **cqrs-testing:** remove the decorator test contexts from the package ([#100](https://github.com/dannygoodacre/DannyGoodacre.Core/issues/100))
* **results:** round-trip ValidationError and ValidationState through JSON ([#101](https://github.com/dannygoodacre/DannyGoodacre.Core/issues/101))
* **cqrs-efcore:** rename DbContextTransaction to DbContextUnit and move registration to DannyGoodacre.Cqrs ([#99](https://github.com/dannygoodacre/DannyGoodacre.Core/issues/99))

### Features

* **cqrs-testing:** add CqrsTestHost and FakeTransactionUnit for testing handlers through the pipeline ([#104](https://github.com/dannygoodacre/DannyGoodacre.Core/issues/104)) ([91a8bb5](https://github.com/dannygoodacre/DannyGoodacre.Core/commit/91a8bb516587fe76914f81ac0c0227e2d82c955a))
* **cqrs:** enforce one handler per request type ([#103](https://github.com/dannygoodacre/DannyGoodacre.Core/issues/103)) ([d99c120](https://github.com/dannygoodacre/DannyGoodacre.Core/commit/d99c120c99fb1f506969c1a255157a7741596e03))


### Bug Fixes

* **results:** give every outcome type a consistent one-line ToString ([#107](https://github.com/dannygoodacre/DannyGoodacre.Core/issues/107)) ([f3d0591](https://github.com/dannygoodacre/DannyGoodacre.Core/commit/f3d05915ad195691992e61b0c3b3ff68409b637e))
* **results:** round-trip ValidationError and ValidationState through JSON ([#101](https://github.com/dannygoodacre/DannyGoodacre.Core/issues/101)) ([7ec4f68](https://github.com/dannygoodacre/DannyGoodacre.Core/commit/7ec4f681ad5c8414e58cb9ad89196a0f49de06f0))


### Code Refactoring

* **cqrs-efcore:** rename DbContextTransaction to DbContextUnit and move registration to DannyGoodacre.Cqrs ([#99](https://github.com/dannygoodacre/DannyGoodacre.Core/issues/99)) ([02ae875](https://github.com/dannygoodacre/DannyGoodacre.Core/commit/02ae87587633fc1ceda46af8f3e20a4bcb48c9e3))
* **cqrs-testing:** remove the decorator test contexts from the package ([#100](https://github.com/dannygoodacre/DannyGoodacre.Core/issues/100)) ([775fd68](https://github.com/dannygoodacre/DannyGoodacre.Core/commit/775fd680326dfbfb4c2932d5eef3f0c95b102089))

## [1.0.0-alpha.7](https://github.com/dannygoodacre/DannyGoodacre.Core/compare/v1.0.0-alpha.6...v1.0.0-alpha.7) (2026-12-13)


### ⚠ BREAKING CHANGES

* **results:** `Map`, `Bind`, `Tap`, `Ensure`, `Then` and their async forms are no longer in `DannyGoodacre.Results`. Add a reference to `DannyGoodacre.Results.Functional` to keep using them.

### Features

* **results:** add TryGetValue ([#96](https://github.com/dannygoodacre/DannyGoodacre.Core/issues/96)) ([fb60b3b](https://github.com/dannygoodacre/DannyGoodacre.Core/commit/fb60b3b30b8493831a5d12181459349ad3214b6f))
* **results:** move chaining extensions to DannyGoodacre.Results.Functional ([#95](https://github.com/dannygoodacre/DannyGoodacre.Core/issues/95)) ([21c8bda](https://github.com/dannygoodacre/DannyGoodacre.Core/commit/21c8bda01d78fb432ffa77b1dae19558c853deee))

## [1.0.0-alpha.6](https://github.com/dannygoodacre/DannyGoodacre.Core/compare/v1.0.0-alpha.5...v1.0.0-alpha.6) (2026-12-13)


### Bug Fixes

* **results:** show extension member docs in IDEs ([#93](https://github.com/dannygoodacre/DannyGoodacre.Core/issues/93)) ([076c9eb](https://github.com/dannygoodacre/DannyGoodacre.Core/commit/076c9eba87d17d96606dea9482b149e87ae49714))

## [1.0.0-alpha.5](https://github.com/dannygoodacre/DannyGoodacre.Core/compare/v1.0.0-alpha.4...v1.0.0-alpha.5) (2026-12-12)


### Features

* **results:** add Map, Bind and async variants ([#87](https://github.com/dannygoodacre/DannyGoodacre.Core/issues/87)) ([c72b376](https://github.com/dannygoodacre/DannyGoodacre.Core/commit/c72b376ed0e17978b70a7af1126f7e7aba202c1a))
* **results:** add Tap and Ensure ([#89](https://github.com/dannygoodacre/DannyGoodacre.Core/issues/89)) ([2ee9997](https://github.com/dannygoodacre/DannyGoodacre.Core/commit/2ee9997e2f6cab2bc48c5cb73a9d90b8666dfcaa))
* **results:** add Then ([#90](https://github.com/dannygoodacre/DannyGoodacre.Core/issues/90)) ([2ed9c13](https://github.com/dannygoodacre/DannyGoodacre.Core/commit/2ed9c13fa042cf7647569ab65c38fb96780b31e9))


### Bug Fixes

* **testing:** accept an upcast success in ShouldBeSuccess ([#92](https://github.com/dannygoodacre/DannyGoodacre.Core/issues/92)) ([7be99ee](https://github.com/dannygoodacre/DannyGoodacre.Core/commit/7be99ee806fede0371e6ac6f26bec68aca5444a8))

## [1.0.0-alpha.4](https://github.com/dannygoodacre/DannyGoodacre.Core/compare/v1.0.0-alpha.3...v1.0.0-alpha.4) (2026-12-06)


### ⚠ BREAKING CHANGES

* **results:** `Error(string)` and `Error(string, string)` are removed. Source that calls them still compiles against `Error(string, string, Exception?)`, but assemblies compiled against an earlier version must be rebuilt.

### Features

* **results:** mark as Native AOT-compatible ([#78](https://github.com/dannygoodacre/DannyGoodacre.Core/issues/78)) ([b8f3eef](https://github.com/dannygoodacre/DannyGoodacre.Core/commit/b8f3eef0f14edaebf91962e2a2e2e55445ef7125))


### Bug Fixes

* **results:** compare ValidationState by content ([#80](https://github.com/dannygoodacre/DannyGoodacre.Core/issues/80)) ([48a437d](https://github.com/dannygoodacre/DannyGoodacre.Core/commit/48a437d4bdc4f8f2b99ea7128c194e667d4a7bea))


### Code Refactoring

* **results:** remove redundant Error constructors ([#83](https://github.com/dannygoodacre/DannyGoodacre.Core/issues/83)) ([725ed62](https://github.com/dannygoodacre/DannyGoodacre.Core/commit/725ed6250d54f35fdd7f5fe28fbd9c54765840b3))

## [1.0.0-alpha.3](https://github.com/dannygoodacre/DannyGoodacre.Core/compare/v1.0.0-alpha.2...v1.0.0-alpha.3) (2026-11-22)


### ⚠ BREAKING CHANGES

* **results:** Add structured validation errors with required codes ([#69](https://github.com/dannygoodacre/DannyGoodacre.Core/issues/69)). ValidationState.Errors now holds ValidationError instead of string. AddError(string, string) and AddErrorIf(bool, string, string) are removed, and every error needs a code. The ValidationState assertions in DannyGoodacre.Testing are renamed and compare codes, so message-based calls no longer compile.

## [1.0.0-alpha.2](https://github.com/dannygoodacre/DannyGoodacre.Core/compare/v1.0.0-alpha.1...v1.0.0-alpha.2) (2026-11-17)


### ⚠ BREAKING CHANGES

* **cqrs:** Log elapsed time on request completion ([#66](https://github.com/dannygoodacre/DannyGoodacre.Core/issues/66)). The message text of log events 1002, 1004, 1005 and 1006 has changed to include the elapsed time, for example "'X' failed after 8.6ms: {Result}". Anything that matches on the old text must be updated; match on the event ID instead.

### Features

* **results:** Add ValidationState.AddErrorIf ([#64](https://github.com/dannygoodacre/DannyGoodacre.Core/issues/64))

## [1.0.0-alpha.1](https://github.com/dannygoodacre/DannyGoodacre.Core/compare/v0.15.0...v1.0.0-alpha.1) (2026-11-16)

First release of the 1.0 line.

Upgrading from 0.x: `DannyGoodacre.Primitives` is now `DannyGoodacre.Results`, and `DannyGoodacre.Identity` has been replaced by `DannyGoodacre.InviteOnly`, found in its [own repository](https://github.com/dannygoodacre/DannyGoodacre.InviteOnly).

Changes before 1.0.0-alpha.1 are not listed here. See the [commit history](https://github.com/dannygoodacre/DannyGoodacre.Core/commits/main).
