# Changelog

All packages are released together at the same version.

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
