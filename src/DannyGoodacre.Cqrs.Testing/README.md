# DannyGoodacre.Cqrs.Testing

xUnit assertions for the log events that [DannyGoodacre.Cqrs](../DannyGoodacre.Cqrs/README.md) writes.

To test your own handlers through the full pipeline, see [Pipeline tests](../DannyGoodacre.Cqrs/docs/TESTING.md#pipeline-tests).

## Installation

```shell
dotnet add package DannyGoodacre.Cqrs.Testing
```

The package is built on xUnit v3 and the `FakeLogger` from `Microsoft.Extensions.Diagnostics.Testing`. It includes [DannyGoodacre.Testing](../DannyGoodacre.Testing/README.md), so the result assertions are available too. All types are in the `DannyGoodacre.Cqrs.Testing` namespace.

## Log assertions

`FakeLogCollector.ShouldHaveLogged(CqrsLogEvent, LogLevel)` asserts that the pipeline wrote a [log event](../DannyGoodacre.Cqrs/docs/ARCHITECTURE.md#log-events), and returns the record for further checks. An overload takes the event ID as an `int`.

```csharp
collector.ShouldHaveLogged(CqrsLogEvent.SaveChangesFaulted, LogLevel.Error);
```
