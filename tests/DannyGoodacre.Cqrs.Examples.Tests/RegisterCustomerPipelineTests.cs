using DannyGoodacre.Cqrs.Examples.Customers;
using DannyGoodacre.Cqrs.Examples.Persistence;
using DannyGoodacre.Cqrs.Examples.Tests.Infrastructure;
using DannyGoodacre.Cqrs.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DannyGoodacre.Cqrs.Examples.Tests;

public sealed class RegisterCustomerPipelineTests
{
    [Fact]
    public async Task HandleAsync_WhenCommandIsValid_SavesCustomer()
    {
        // Arrange
        await using CqrsTestHost host = await ExamplesTestHost.CreateAsync();

        var command = new RegisterCustomerCommand("Jane Doe", "Jane@Example.com");

        // Act
        IResult<Guid> result = await host.SendAsync(command, TestContext.Current.CancellationToken);

        // Assert
        Guid publicId = result.ShouldBeSuccess();

        await using AsyncServiceScope scope = host.CreateScope();

        Customer saved = await scope.ServiceProvider
            .GetRequiredService<ExamplesDbContext>()
            .Customers
            .SingleAsync(c => c.PublicId == publicId, TestContext.Current.CancellationToken);

        // The database generated the primary key during the save.
        Assert.True(saved.Id > 0);
        Assert.Equal("Jane Doe", saved.Name);
        Assert.Equal("jane@example.com", saved.Email);
    }

    [Fact]
    public async Task HandleAsync_WhenEmailIsInUse_ReturnsConflictAndDoesNotSave()
    {
        // Arrange
        await using CqrsTestHost host = await ExamplesTestHost.CreateAsync();

        (await host.SendAsync(new RegisterCustomerCommand("Jane Doe", "jane@example.com"), TestContext.Current.CancellationToken)).ShouldBeSuccess();

        // Act
        IResult<Guid> result = await host.SendAsync(new RegisterCustomerCommand("Jane Smith", "JANE@example.com"), TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBeConflict("A customer with this email address already exists.");

        await using AsyncServiceScope scope = host.CreateScope();

        int customerCount = await scope.ServiceProvider
            .GetRequiredService<ExamplesDbContext>()
            .Customers
            .CountAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, customerCount);
    }

    [Fact]
    public async Task HandleAsync_WhenValidationFails_ShortCircuitsBeforeTheDatabase()
    {
        // Arrange
        var databaseActivity = new DatabaseActivity();

        await using CqrsTestHost host = await ExamplesTestHost.CreateAsync(databaseActivity);

        var command = new RegisterCustomerCommand("", "not-an-email");

        // Act
        IResult<Guid> result = await host.SendAsync(command, TestContext.Current.CancellationToken);

        // Assert
        ValidationState validationState = result.ShouldBeInvalid();

        Assert.Equal(2, validationState.Errors.Count);
        validationState.ShouldHaveErrorCode(nameof(RegisterCustomerCommand.Name), "Required");
        validationState.ShouldHaveErrorCode(nameof(RegisterCustomerCommand.Email), "InvalidFormat");

        // The handler did not run, and the pipeline did not call SaveChangesAsync.
        Assert.Empty(databaseActivity.Commands);
    }
}
