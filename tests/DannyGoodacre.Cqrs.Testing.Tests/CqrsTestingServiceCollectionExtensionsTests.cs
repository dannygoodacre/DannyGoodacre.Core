using Microsoft.Extensions.DependencyInjection;

namespace DannyGoodacre.Cqrs.Testing.Tests;

public sealed class CqrsTestingServiceCollectionExtensionsTests
{
    [Fact]
    public async Task AddFakeTransactionUnit_ShouldResolveOneInstancePerScope()
    {
        await using ServiceProvider provider = new ServiceCollection().AddFakeTransactionUnit().BuildServiceProvider(validateScopes: true);

        await using AsyncServiceScope first = provider.CreateAsyncScope();
        await using AsyncServiceScope second = provider.CreateAsyncScope();

        var unit = first.ServiceProvider.GetRequiredService<FakeTransactionUnit>();

        Assert.Same(unit, first.ServiceProvider.GetRequiredService<IStateUnit>());
        Assert.Same(unit, first.ServiceProvider.GetRequiredService<ITransactionUnit>());
        Assert.NotSame(unit, second.ServiceProvider.GetRequiredService<ITransactionUnit>());
    }
}
