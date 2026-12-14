using DannyGoodacre.Cqrs.Examples.Customers;
using DannyGoodacre.Cqrs.Examples.Notifications;
using DannyGoodacre.Cqrs.Examples.Persistence;
using DannyGoodacre.Cqrs.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace DannyGoodacre.Cqrs.Examples.Tests;

// The same pipeline with the repositories mocked and no database.
public sealed class RegisterCustomerFakeUnitTests
{
    private readonly FakeTransactionUnit _unit = new();

    private readonly Mock<ICustomerRepository> _customerRepository = new(MockBehavior.Strict);

    // AddCqrsHandlers registers every handler and hook in the assembly, and the host validates that each one can be
    // created, so the dependencies of the other requests are registered too.
    private CqrsTestHost CreateHost()
        => CqrsTestHost.Create(services => services
            .AddCqrsHandlers(typeof(RegisterCustomerCommand).Assembly)
            .AddFakeTransactionUnit()
            .AddSingleton(_unit)
            .AddSingleton(_customerRepository.Object)
            .AddSingleton(new Mock<IPlanRepository>(MockBehavior.Strict).Object)
            .AddSingleton(new Mock<ISubscriptionRepository>(MockBehavior.Strict).Object)
            .AddSingleton(new Mock<IEmailSender>(MockBehavior.Strict).Object)
            .AddSingleton(TimeProvider.System));

    [Fact]
    public async Task HandleAsync_WhenCommandIsValid_AddsTheCustomerAndSavesOnce()
    {
        // Arrange
        _customerRepository
            .Setup(x => x.EmailExistsAsync("jane@example.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        Customer? added = null;

        _customerRepository
            .Setup(x => x.Add(It.IsAny<Customer>()))
            .Callback<Customer>(customer => added = customer);

        await using CqrsTestHost host = CreateHost();

        // Act
        IResult<Guid> result = await host.SendAsync(
            new RegisterCustomerCommand("Jane Doe", "Jane@Example.com"),
            TestContext.Current.CancellationToken);

        // Assert
        Guid publicId = result.ShouldBeSuccess();

        Assert.NotNull(added);
        Assert.Equal(publicId, added.PublicId);
        Assert.Equal("jane@example.com", added.Email);

        // A state command saves once and does not start a transaction.
        Assert.Equal(1, _unit.SaveChangesCount);
        Assert.Equal(0, _unit.TransactionsStarted);
    }

    [Fact]
    public async Task HandleAsync_WhenSaveThrows_ReturnsInternalErrorAndLogsIt()
    {
        // Arrange
        _customerRepository
            .Setup(x => x.EmailExistsAsync("jane@example.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        _customerRepository.Setup(x => x.Add(It.IsAny<Customer>()));

        _unit.SaveChangesException = new InvalidOperationException("Database unavailable.");

        await using CqrsTestHost host = CreateHost();

        // Act
        IResult<Guid> result = await host.SendAsync(
            new RegisterCustomerCommand("Jane Doe", "jane@example.com"),
            TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBeInternalError();

        host.LogCollector.ShouldHaveLogged(CqrsLogEvent.SaveChangesFaulted, LogLevel.Error);
    }
}
