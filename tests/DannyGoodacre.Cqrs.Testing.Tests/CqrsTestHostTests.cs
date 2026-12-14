using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace DannyGoodacre.Cqrs.Testing.Tests;

public sealed class CqrsTestHostTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SendAsync_WhenVoidCommandSucceeds_ShouldReturnSuccess()
    {
        await using CqrsTestHost host = TestHost.Create();

        IResult result = await host.SendAsync(new VoidCommand("Jane"), Token);

        result.ShouldBeSuccess();
    }

    [Fact]
    public async Task SendAsync_WhenVoidCommandIsInvalid_ShouldReturnInvalid()
    {
        await using CqrsTestHost host = TestHost.Create();

        IResult result = await host.SendAsync(new VoidCommand(""), Token);

        result.ShouldBeInvalid().ShouldHaveErrorCode("Name", "Required");
    }

    [Fact]
    public async Task SendAsync_WhenVoidCommandHandlerThrows_ShouldReturnInternalError()
    {
        await using CqrsTestHost host = TestHost.Create();

        IResult result = await host.SendAsync(new VoidCommand("throw"), Token);

        result.ShouldBeInternalError().ShouldHaveException<InvalidOperationException>();
    }

    [Fact]
    public async Task SendAsync_WhenValueCommandSucceeds_ShouldBindToTheValueOverload()
    {
        await using CqrsTestHost host = TestHost.Create();

        var result = await host.SendAsync(new ValueCommand("Jane"), Token);

        Assert.IsType<IResult<int>>(result, exactMatch: false);
        Assert.Equal(4, result.ShouldBeSuccess());
    }

    [Fact]
    public async Task SendAsync_WhenValueCommandIsInvalid_ShouldReturnInvalid()
    {
        await using CqrsTestHost host = TestHost.Create();

        IResult<int> result = await host.SendAsync(new ValueCommand(""), Token);

        result.ShouldBeInvalid().ShouldHaveErrorCode("Name", "Required");
    }

    [Fact]
    public async Task SendAsync_WhenValueCommandHandlerThrows_ShouldReturnInternalError()
    {
        await using CqrsTestHost host = TestHost.Create();

        IResult<int> result = await host.SendAsync(new ValueCommand("throw"), Token);

        result.ShouldBeInternalError().ShouldHaveException<InvalidOperationException>();
    }

    [Fact]
    public async Task QueryAsync_WhenQuerySucceeds_ShouldReturnValue()
    {
        await using CqrsTestHost host = TestHost.Create();

        IResult<string> result = await host.QueryAsync(new EchoQuery("Jane"), Token);

        result.ShouldBeSuccess("Jane");
    }

    [Fact]
    public async Task QueryAsync_WhenQueryIsInvalid_ShouldReturnInvalid()
    {
        await using CqrsTestHost host = TestHost.Create();

        IResult<string> result = await host.QueryAsync(new EchoQuery(""), Token);

        result.ShouldBeInvalid().ShouldHaveErrorCode("Name", "Required");
    }

    [Fact]
    public async Task QueryAsync_WhenQueryHandlerThrows_ShouldReturnInternalError()
    {
        await using CqrsTestHost host = TestHost.Create();

        IResult<string> result = await host.QueryAsync(new EchoQuery("throw"), Token);

        result.ShouldBeInternalError().ShouldHaveException<InvalidOperationException>();
    }

    [Fact]
    public async Task SendAsync_WhenVoidCommandHasNoHandler_ShouldThrowNamingTheCommand()
    {
        await using CqrsTestHost host = TestHost.Create();

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => host.SendAsync(new UnhandledCommand(), Token));

        Assert.Contains(typeof(UnhandledCommand).FullName!, exception.Message);
    }

    [Fact]
    public async Task SendAsync_WhenValueCommandHasNoHandler_ShouldThrowNamingTheCommand()
    {
        await using CqrsTestHost host = TestHost.Create();

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => host.SendAsync(new UnhandledValueCommand(), Token));

        Assert.Contains(typeof(UnhandledValueCommand).FullName!, exception.Message);
    }

    [Fact]
    public async Task QueryAsync_WhenQueryHasNoHandler_ShouldThrowNamingTheQuery()
    {
        await using CqrsTestHost host = TestHost.Create();

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => host.QueryAsync(new UnhandledQuery(), Token));

        Assert.Contains(typeof(UnhandledQuery).FullName!, exception.Message);
    }

    [Fact]
    public async Task QueryAsync_ShouldRunEachCallInItsOwnScope()
    {
        await using CqrsTestHost host = TestHost.Create();

        ScopedProbe first = (await host.QueryAsync(new ProbeQuery(), Token)).ShouldBeSuccess();
        ScopedProbe second = (await host.QueryAsync(new ProbeQuery(), Token)).ShouldBeSuccess();

        Assert.NotSame(first, second);
    }

    [Fact]
    public async Task CreateScope_ShouldReturnANewScope()
    {
        await using CqrsTestHost host = TestHost.Create();

        await using AsyncServiceScope first = host.CreateScope();
        await using AsyncServiceScope second = host.CreateScope();

        Assert.NotSame(
            first.ServiceProvider.GetRequiredService<ScopedProbe>(),
            second.ServiceProvider.GetRequiredService<ScopedProbe>());
    }

    [Fact]
    public void Create_WhenAServiceHasAMissingDependency_ShouldThrow()
    {
        Assert.Throws<AggregateException>(() => CqrsTestHost.Create(services => services.AddCqrsHandlers(typeof(TestHost).Assembly)));
    }

    [Fact]
    public async Task LogCollector_ShouldCollectThePipelineLogs()
    {
        await using CqrsTestHost host = TestHost.Create();

        await host.SendAsync(new VoidCommand("Jane"), Token);

        host.LogCollector.ShouldHaveLogged(CqrsLogEvent.RequestSucceeded, LogLevel.Information);
    }

    [Fact]
    public async Task DisposeAsync_ShouldDisposeTheProvider()
    {
        CqrsTestHost host = TestHost.Create(services => services.AddSingleton<DisposableProbe>());

        DisposableProbe probe;

        await using (AsyncServiceScope scope = host.CreateScope())
        {
            probe = scope.ServiceProvider.GetRequiredService<DisposableProbe>();
        }

        await host.DisposeAsync();

        Assert.True(probe.IsDisposed);
        Assert.Throws<ObjectDisposedException>(() => host.CreateScope());
    }
}
