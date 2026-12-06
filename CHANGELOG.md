# Changelog

All packages are released together at the same version.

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
