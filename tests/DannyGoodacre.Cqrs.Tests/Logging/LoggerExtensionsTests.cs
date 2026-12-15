using System.Reflection;

namespace DannyGoodacre.Cqrs.Tests;

public sealed class LoggerExtensionsTests
{
    [Fact]
    public void LoggerMessages_EveryEventName_MatchesItsCqrsLogEventMember()
    {
        var attributes = typeof(LoggerExtensions)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Select(x => x.GetCustomAttribute<LoggerMessageAttribute>())
            .OfType<LoggerMessageAttribute>()
            .ToList();

        Assert.Equal(Enum.GetValues<CqrsLogEvent>().Length, attributes.Count);

        foreach (var attribute in attributes)
        {
            Assert.Equal(((CqrsLogEvent)attribute.EventId).ToString(), attribute.EventName);
        }
    }
}
