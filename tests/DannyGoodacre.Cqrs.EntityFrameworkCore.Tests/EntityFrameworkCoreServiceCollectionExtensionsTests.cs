using DannyGoodacre.Cqrs.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DannyGoodacre.Cqrs.EntityFrameworkCore.Tests;

public sealed class TestDbContext(DbContextOptions<TestDbContext> options) : DbContext(options);

public sealed class OtherTestDbContext(DbContextOptions<OtherTestDbContext> options) : DbContext(options);

public sealed class EntityFrameworkCoreServiceCollectionExtensionsTests
{
    [Fact]
    public void AddEntityFrameworkUnits_RegistersUnitsAndPreservesScopedLifetime()
    {
        // Arrange
        var services = new ServiceCollection();

        services.AddDbContext<TestDbContext>(options => options.UseInMemoryDatabase("TestDb"));

        // Act
        services.AddEntityFrameworkUnits<TestDbContext>();

        using var provider = services.BuildServiceProvider();

        // Assert 1: Concrete implementation
        var concreteUnit = provider.GetService<DbContextUnit<TestDbContext>>();
        Assert.NotNull(concreteUnit);

        // Assert 2: Interfaces resolvable
        var stateUnit = provider.GetService<IStateUnit>();
        Assert.NotNull(stateUnit);

        var transactionUnit = provider.GetService<ITransactionUnit>();
        Assert.NotNull(transactionUnit);

        // Assert 3: Same scope returns identical instances
        using (var scope1 = provider.CreateScope())
        {
            var stateUnit1 = scope1.ServiceProvider.GetRequiredService<IStateUnit>();
            var stateUnit2 = scope1.ServiceProvider.GetRequiredService<IStateUnit>();

            Assert.Same(stateUnit1, stateUnit2);

            var transactionUnit1 = scope1.ServiceProvider.GetRequiredService<ITransactionUnit>();
            var transactionUnit2 = scope1.ServiceProvider.GetRequiredService<ITransactionUnit>();

            Assert.Same(transactionUnit1, transactionUnit2);

            Assert.Same(stateUnit1, transactionUnit1);
        }

        // Assert 4: Different scopes return distinct instances
        using var scope2 = provider.CreateScope();
        using var scope3 = provider.CreateScope();

        var scope2StateUnit = scope2.ServiceProvider.GetRequiredService<IStateUnit>();
        var scope3StateUnit = scope3.ServiceProvider.GetRequiredService<IStateUnit>();

        Assert.NotSame(scope2StateUnit, scope3StateUnit);
    }

    [Fact]
    public void AddEntityFrameworkUnits_WhenCalledForASecondDbContextType_ThrowsAndLeavesRegistrationsUnchanged()
    {
        // Arrange
        var services = new ServiceCollection();

        services.AddEntityFrameworkUnits<TestDbContext>();

        ServiceDescriptor[] before = [.. services];

        // Act
        var exception = Assert.Throws<InvalidOperationException>(
            () => services.AddEntityFrameworkUnits<OtherTestDbContext>());

        // Assert
        Assert.Contains($"cannot register {nameof(OtherTestDbContext)}", exception.Message);
        Assert.Contains($"already registered for {nameof(TestDbContext)}", exception.Message);
        Assert.Equal(before, services);
    }

    [Fact]
    public void AddEntityFrameworkUnits_WhenCalledTwiceForTheSameDbContextType_RegistersEachServiceOnce()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services
            .AddEntityFrameworkUnits<TestDbContext>()
            .AddEntityFrameworkUnits<TestDbContext>();

        // Assert
        Assert.Single(services, d => d.ServiceType == typeof(DbContextUnit<TestDbContext>));
        Assert.Single(services, d => d.ServiceType == typeof(IStateUnit));
        Assert.Single(services, d => d.ServiceType == typeof(ITransactionUnit));
    }

    [Fact]
    public void AddEntityFrameworkUnits_WhenAReplacementUnitIsRegisteredLater_ResolvesTheReplacement()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services
            .AddEntityFrameworkUnits<TestDbContext>()
            .AddFakeTransactionUnit();

        // Assert
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        Assert.IsType<FakeTransactionUnit>(scope.ServiceProvider.GetRequiredService<IStateUnit>());
        Assert.IsType<FakeTransactionUnit>(scope.ServiceProvider.GetRequiredService<ITransactionUnit>());
    }

    [Fact]
    public void AddEntityFrameworkUnits_WhenOnlyCustomAndKeyedUnitsAreRegistered_RegistersTheUnits()
    {
        // Arrange
        var services = new ServiceCollection();

        services.AddFakeTransactionUnit();
        services.AddKeyedScoped<DbContextUnit<OtherTestDbContext>>("other");

        // Act
        services.AddEntityFrameworkUnits<TestDbContext>();

        // Assert
        Assert.Single(services, d => d.ServiceType == typeof(DbContextUnit<TestDbContext>));
    }
}
