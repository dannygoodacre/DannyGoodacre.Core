using System.Reflection;

namespace DannyGoodacre.Cqrs.Tests;

public sealed class LoggerExtensionsTests
{
    [Fact]
    public void LoggerMessages_EveryCqrsLogEvent_HasExactlyOneMessageNamedAfterIt()
    {
        // Act
        var attributes = typeof(LoggerExtensions)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Select(x => x.GetCustomAttribute<LoggerMessageAttribute>())
            .OfType<LoggerMessageAttribute>()
            .ToList();

        // Assert
        Assert.Equal(Enum.GetValues<CqrsLogEvent>().Order(), attributes.Select(x => (CqrsLogEvent)x.EventId).Order());

        Assert.All(attributes, x => Assert.Equal(((CqrsLogEvent)x.EventId).ToString(), x.EventName));
    }
}
