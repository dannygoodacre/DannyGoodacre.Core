using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Xunit.Sdk;

namespace DannyGoodacre.Cqrs.Testing.Tests;

public sealed class FakeLogCollectorExtensionsTests
{
    private readonly FakeLogCollector _collector = new();

    [Fact]
    public void ShouldHaveLogged_WhenEntryExists_ShouldReturnIt()
    {
        new FakeLogger(_collector).Log(LogLevel.Warning, new EventId((int)CqrsLogEvent.RequestFailed), "Failed");

        FakeLogRecord record = _collector.ShouldHaveLogged(CqrsLogEvent.RequestFailed, LogLevel.Warning);

        Assert.Equal("Failed", record.Message);
    }

    [Fact]
    public void ShouldHaveLogged_WhenEntryIsMissing_ShouldFail()
    {
        new FakeLogger(_collector).Log(LogLevel.Information, new EventId((int)CqrsLogEvent.RequestFailed), "Failed");

        Assert.Throws<TrueException>(() => _collector.ShouldHaveLogged(CqrsLogEvent.RequestFailed, LogLevel.Warning));
    }

    [Fact]
    public void ShouldHaveLogged_WhenEntryIsMissing_ListsTheEventIdsLogged()
    {
        new FakeLogger(_collector).Log(LogLevel.Warning, new EventId(42), "Other");

        var exception = Assert.Throws<TrueException>(() => _collector.ShouldHaveLogged(CqrsLogEvent.RequestFailed, LogLevel.Warning));

        Assert.Contains("[42 Warning] Other", exception.Message);
    }
}
