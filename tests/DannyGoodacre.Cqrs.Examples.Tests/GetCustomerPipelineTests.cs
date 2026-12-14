using DannyGoodacre.Cqrs.Examples.Customers;
using DannyGoodacre.Cqrs.Examples.Persistence;
using DannyGoodacre.Cqrs.Examples.Tests.Infrastructure;
using DannyGoodacre.Cqrs.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace DannyGoodacre.Cqrs.Examples.Tests;

public sealed class GetCustomerPipelineTests
{
    [Fact]
    public async Task HandleAsync_WhenCustomerExists_ReturnsDetailsWithPlan()
    {
        // Arrange
        await using CqrsTestHost host = await ExamplesTestHost.CreateAsync();

        var customer = new Customer { PublicId = Guid.NewGuid(), Name = "Jane Doe", Email = "jane@example.com" };

        await using (AsyncServiceScope scope = host.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<ExamplesDbContext>();

            // Save the customer first, so the database generates customer.Id for the subscription.
            dbContext.Customers.Add(customer);
            await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

            dbContext.Subscriptions.Add(new Subscription
            {
                PublicId = Guid.NewGuid(),
                CustomerId = customer.Id,
                PlanCode = "BASIC",
                StartedOn = new DateOnly(2026, 1, 1)
            });

            await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        // Act
        IResult<CustomerDetails> result = await host.QueryAsync(new GetCustomerQuery(customer.PublicId), TestContext.Current.CancellationToken);

        // Assert
        CustomerDetails details = result.ShouldBeSuccess();

        Assert.Equal(new CustomerDetails(customer.PublicId, "Jane Doe", "jane@example.com", "BASIC"), details);
    }

    [Fact]
    public async Task HandleAsync_WhenCustomerDoesNotExist_ReturnsNotFound()
    {
        // Arrange
        await using CqrsTestHost host = await ExamplesTestHost.CreateAsync();

        // Act
        IResult<CustomerDetails> result = await host.QueryAsync(new GetCustomerQuery(Guid.NewGuid()), TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBeNotFound();
    }

    [Fact]
    public async Task HandleAsync_WhenPublicIdIsEmpty_ShortCircuitsBeforeTheDatabase()
    {
        // Arrange
        var databaseActivity = new DatabaseActivity();

        await using CqrsTestHost host = await ExamplesTestHost.CreateAsync(databaseActivity);

        // Act
        IResult<CustomerDetails> result = await host.QueryAsync(new GetCustomerQuery(Guid.Empty), TestContext.Current.CancellationToken);

        // Assert
        ValidationState validationState = result.ShouldBeInvalid();

        validationState.ShouldHaveErrorCode(nameof(GetCustomerQuery.PublicId), "Required");
        Assert.Empty(databaseActivity.Commands);
    }
}
