using Microsoft.Extensions.Logging.Testing;

namespace DannyGoodacre.Cqrs.Tests.TestContexts;

internal class TestContext<TCategory> where TCategory : class
{
    public FakeLogCollector LogCollector { get; } = new();

    public FakeLogger<TCategory> Logger { get; }

    public TestContext()
    {
        Logger = new FakeLogger<TCategory>(LogCollector);
    }
}
