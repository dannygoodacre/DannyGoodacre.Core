using DannyGoodacre.Cqrs.Examples.Customers;
using DannyGoodacre.Cqrs.Examples.Notifications;
using DannyGoodacre.Cqrs.Examples.Onboarding;
using DannyGoodacre.Cqrs.Examples.Persistence;
using DannyGoodacre.Cqrs.Examples.Plans;
using DannyGoodacre.Cqrs.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace DannyGoodacre.Cqrs.Examples.Tests;

// The same pipeline with the repositories mocked and no database.
public sealed class OnboardCustomerFakeUnitTests
{
    private readonly FakeTransactionUnit _unit = new();

    private readonly Mock<ICustomerRepository> _customerRepository = new(MockBehavior.Strict);

    private readonly Mock<IPlanRepository> _planRepository = new(MockBehavior.Strict);

    private readonly Mock<ISubscriptionRepository> _subscriptionRepository = new(MockBehavior.Strict);

    private readonly Mock<IEmailSender> _emailSender = new(MockBehavior.Strict);

    public OnboardCustomerFakeUnitTests()
    {
        _customerRepository
            .Setup(x => x.EmailExistsAsync("jane@example.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        _customerRepository.Setup(x => x.Add(It.IsAny<Customer>()));
    }

    private CqrsTestHost CreateHost()
        => CqrsTestHost.Create(services => services
            .AddCqrsHandlers(typeof(OnboardCustomerCommand).Assembly)
            .AddFakeTransactionUnit()
            .AddSingleton(_unit)
            .AddSingleton(_customerRepository.Object)
            .AddSingleton(_planRepository.Object)
            .AddSingleton(_subscriptionRepository.Object)
            .AddSingleton(_emailSender.Object)
            .AddSingleton(TimeProvider.System));

    [Fact]
    public async Task HandleAsync_WhenAllStepsSucceed_SavesTwiceInOneTransactionAndThenSendsEmail()
    {
        // Arrange
        _planRepository
            .Setup(x => x.FindAsync("PREMIUM", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PlanDetails("PREMIUM", "Premium", 19.99m));

        _customerRepository
            .Setup(x => x.GetIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(42);

        _subscriptionRepository.Setup(x => x.Add(It.Is<Subscription>(s => s.CustomerId == 42 && s.PlanCode == "PREMIUM")));

        _emailSender
            .Setup(x => x.SendWelcomeEmailAsync("jane@example.com", "Jane Doe", It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        await using CqrsTestHost host = CreateHost();

        // Act
        IResult<Guid> result = await host.SendAsync(
            new OnboardCustomerCommand("Jane Doe", "jane@example.com", "PREMIUM"),
            TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBeSuccess();

        // The child command and the outer command each saved, inside one transaction.
        Assert.Equal(2, _unit.SaveChangesCount);
        Assert.Equal(1, _unit.TransactionsStarted);
        Assert.Equal(1, _unit.TransactionsCommitted);

        _emailSender.Verify(
            x => x.SendWelcomeEmailAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task HandleAsync_WhenPlanDoesNotExist_RollsBackAndDoesNotSendEmail()
    {
        // Arrange
        _planRepository
            .Setup(x => x.FindAsync("GOLD", It.IsAny<CancellationToken>()))
            .ReturnsAsync((PlanDetails?)null);

        await using CqrsTestHost host = CreateHost();

        // Act
        IResult<Guid> result = await host.SendAsync(
            new OnboardCustomerCommand("Jane Doe", "jane@example.com", "GOLD"),
            TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBeNotFound();

        // The child command saved before the plan lookup failed, and the transaction rolled back.
        Assert.Equal(1, _unit.SaveChangesCount);
        Assert.Equal(1, _unit.TransactionsRolledBack);
        Assert.Equal(0, _unit.TransactionsCommitted);

        _emailSender.Verify(
            x => x.SendWelcomeEmailAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }
}
