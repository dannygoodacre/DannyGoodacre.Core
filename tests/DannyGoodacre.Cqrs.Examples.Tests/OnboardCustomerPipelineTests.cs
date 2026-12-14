using DannyGoodacre.Cqrs.Examples.Customers;
using DannyGoodacre.Cqrs.Examples.Notifications;
using DannyGoodacre.Cqrs.Examples.Onboarding;
using DannyGoodacre.Cqrs.Examples.Persistence;
using DannyGoodacre.Cqrs.Examples.Tests.Infrastructure;
using DannyGoodacre.Cqrs.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace DannyGoodacre.Cqrs.Examples.Tests;

public sealed class OnboardCustomerPipelineTests
{
    private static async Task<(int Customers, int Subscriptions)> CountRowsAsync(CqrsTestHost host)
    {
        await using AsyncServiceScope scope = host.CreateScope();

        var dbContext = scope.ServiceProvider.GetRequiredService<ExamplesDbContext>();

        CancellationToken cancellationToken = TestContext.Current.CancellationToken;

        return (await dbContext.Customers.CountAsync(cancellationToken),
                await dbContext.Subscriptions.CountAsync(cancellationToken));
    }

    [Fact]
    public async Task HandleAsync_WhenAllStepsSucceed_CommitsOneTransactionAndThenSendsEmail()
    {
        // Arrange
        var databaseActivity = new DatabaseActivity();
        var emailSender = new Mock<IEmailSender>(MockBehavior.Strict);

        await using CqrsTestHost host = await ExamplesTestHost.CreateAsync(databaseActivity, emailSender.Object);

        var command = new OnboardCustomerCommand("Jane Doe", "jane@example.com", "PREMIUM");

        bool? transactionOpenWhenHookRan = null;

        emailSender
            .Setup(x => x.SendWelcomeEmailAsync("jane@example.com", "Jane Doe", It.IsAny<CancellationToken>()))
            .Callback(() => transactionOpenWhenHookRan = databaseActivity.HasOpenTransaction)
            .Returns(Task.CompletedTask);

        // Act
        IResult<Guid> result = await host.SendAsync(command, TestContext.Current.CancellationToken);

        // Assert
        Guid publicId = result.ShouldBeSuccess();

        Assert.Equal((1, 1), await CountRowsAsync(host));

        // The subscription links to the primary key that the database generated in step 1.
        await using (AsyncServiceScope scope = host.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<ExamplesDbContext>();

            Customer customer = await dbContext.Customers.SingleAsync(c => c.PublicId == publicId, TestContext.Current.CancellationToken);
            Subscription subscription = await dbContext.Subscriptions.SingleAsync(TestContext.Current.CancellationToken);

            Assert.Equal(customer.Id, subscription.CustomerId);
        }

        // The child state command saved inside the outer transaction. It did not start a second one.
        Assert.Equal(1, databaseActivity.TransactionsStarted);
        Assert.Equal(1, databaseActivity.TransactionsCommitted);

        // The hook ran one time, after the commit.
        emailSender.Verify(
            x => x.SendWelcomeEmailAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Once);

        Assert.False(transactionOpenWhenHookRan);

        CustomerDetails details = (await host.QueryAsync(new GetCustomerQuery(publicId), TestContext.Current.CancellationToken))
            .ShouldBeSuccess();

        Assert.Equal("PREMIUM", details.PlanCode);
    }

    [Fact]
    public async Task HandleAsync_WhenPlanDoesNotExist_RollsBackTheSavedCustomer()
    {
        // Arrange
        var databaseActivity = new DatabaseActivity();
        var emailSender = new Mock<IEmailSender>(MockBehavior.Strict);

        await using CqrsTestHost host = await ExamplesTestHost.CreateAsync(databaseActivity, emailSender.Object);

        var command = new OnboardCustomerCommand("John Doe", "john@example.com", "GOLD");

        // Act
        IResult<Guid> result = await host.SendAsync(command, TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBeNotFound();

        // Step 1 wrote the customer to the database inside the transaction...
        Assert.Contains(databaseActivity.Commands, sql => sql.Contains("INSERT INTO \"Customers\""));

        // ...and the rollback removed it.
        Assert.Equal(1, databaseActivity.TransactionsRolledBack);
        Assert.Equal(0, databaseActivity.TransactionsCommitted);
        Assert.Equal((0, 0), await CountRowsAsync(host));

        emailSender.Verify(
            x => x.SendWelcomeEmailAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task HandleAsync_WhenEmailIsInUse_ReturnsConflictFromTheChildCommand()
    {
        // Arrange
        var emailSender = new Mock<IEmailSender>(MockBehavior.Strict);

        await using CqrsTestHost host = await ExamplesTestHost.CreateAsync(emailSender: emailSender.Object);

        await host.SendAsync(new RegisterCustomerCommand("Jane Doe", "jane@example.com"), TestContext.Current.CancellationToken);

        var command = new OnboardCustomerCommand("Jane Smith", "jane@example.com", "BASIC");

        // Act
        IResult<Guid> result = await host.SendAsync(command, TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBeConflict("A customer with this email address already exists.");

        Assert.Equal((1, 0), await CountRowsAsync(host));

        emailSender.Verify(
            x => x.SendWelcomeEmailAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task HandleAsync_WhenValidationFails_ShortCircuitsBeforeTheTransaction()
    {
        // Arrange
        var databaseActivity = new DatabaseActivity();
        var emailSender = new Mock<IEmailSender>(MockBehavior.Strict);

        await using CqrsTestHost host = await ExamplesTestHost.CreateAsync(databaseActivity, emailSender.Object);

        var command = new OnboardCustomerCommand("", "not-an-email", "");

        // Act
        IResult<Guid> result = await host.SendAsync(command, TestContext.Current.CancellationToken);

        // Assert
        ValidationState validationState = result.ShouldBeInvalid();

        Assert.Equal(3, validationState.Errors.Count);
        validationState.ShouldHaveErrorCode(nameof(OnboardCustomerCommand.Name), "Required");
        validationState.ShouldHaveErrorCode(nameof(OnboardCustomerCommand.Email), "InvalidFormat");
        validationState.ShouldHaveErrorCode(nameof(OnboardCustomerCommand.PlanCode), "Required");

        host.LogCollector.ShouldHaveLogged(CqrsLogEvent.RequestValidationFailed, LogLevel.Warning);

        Assert.Equal(0, databaseActivity.TransactionsStarted);
        Assert.Empty(databaseActivity.Commands);

        emailSender.Verify(
            x => x.SendWelcomeEmailAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Theory]
    [InlineData("PREMIUM", true)]
    [InlineData("GOLD", false)]
    public async Task HandleAsync_WhenChildCommandHasHook_RunsItOnlyAfterTheOuterCommit(string planCode, bool expectHook)
    {
        // Arrange
        var databaseActivity = new DatabaseActivity();
        var emailSender = new Mock<IEmailSender>(MockBehavior.Strict);
        var childHookMock = new Mock<IPostCommitHook<RegisterCustomerCommand, Guid>>(MockBehavior.Strict);

        await using CqrsTestHost host = await ExamplesTestHost.CreateAsync(
            databaseActivity,
            emailSender.Object,
            services => services.AddSingleton(childHookMock.Object));

        bool? transactionOpenWhenChildHookRan = null;

        childHookMock
            .Setup(x => x.AfterCommitAsync(It.IsAny<RegisterCustomerCommand>(), It.IsAny<IResult<Guid>>(), It.IsAny<CancellationToken>()))
            .Callback(() => transactionOpenWhenChildHookRan = databaseActivity.HasOpenTransaction)
            .Returns(Task.CompletedTask);

        emailSender
            .Setup(x => x.SendWelcomeEmailAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        // Act
        IResult<Guid> result = await host.SendAsync(
            new OnboardCustomerCommand("Jane Doe", "jane@example.com", planCode),
            TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(expectHook, result.IsSuccess);

        if (expectHook)
        {
            // The child hook waited for the outer transaction to commit.
            childHookMock.Verify(
                x => x.AfterCommitAsync(It.IsAny<RegisterCustomerCommand>(), It.IsAny<IResult<Guid>>(), It.IsAny<CancellationToken>()),
                Times.Once);

            Assert.False(transactionOpenWhenChildHookRan);
        }
        else
        {
            // The transaction rolled back the child's saved customer, so the child hook did not run.
            childHookMock.Verify(
                x => x.AfterCommitAsync(It.IsAny<RegisterCustomerCommand>(), It.IsAny<IResult<Guid>>(), It.IsAny<CancellationToken>()),
                Times.Never);
        }
    }
}
