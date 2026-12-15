namespace DannyGoodacre.Cqrs.Tests;

public sealed class TestContextMockBehaviorTests
{
    public sealed class Command : ICommand<string>;

    public sealed class VoidCommand : ICommand;

    public sealed class Query : IQuery<string>;

    private static readonly Type[] ArgumentCandidates = [typeof(Command), typeof(VoidCommand), typeof(Query), typeof(string)];

    [Theory]
    [InlineData(MockBehavior.Loose)]
    [InlineData(MockBehavior.Strict)]
    public void Constructor_UsesTheGivenMockBehaviorForEveryMock(MockBehavior mockBehavior)
    {
        // Arrange
        Type[] contextTypes = FindContextTypes();

        // Act
        object[] contexts = [.. contextTypes.Select(t => Activator.CreateInstance(CloseOverTestRequests(t), mockBehavior)!)];

        // Assert
        Assert.NotEmpty(contexts);
        Assert.All(contexts.SelectMany(MocksOf), mock => Assert.Equal(mockBehavior, mock.Behavior));
    }

    [Fact]
    public void FindContextTypes_FindsTheDecoratorAndLoggingContexts()
    {
        // Act
        string[] names = [.. FindContextTypes().Select(t => t.Name)];

        // Assert
        Assert.Contains(names, n => n.StartsWith("StateCommandTestContext"));
        Assert.Contains(names, n => n.StartsWith("QueryLoggingTestContext"));
        Assert.Contains(names, n => n.StartsWith("CommandLoggingTestContext"));
    }

    // Concrete classes deriving from TestContext<>, including the private nested ones in the logging tests.
    private static Type[] FindContextTypes()
        => [.. typeof(TestContextMockBehaviorTests).Assembly
            .GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && InheritsFromTestContext(t))];

    private static bool InheritsFromTestContext(Type type)
    {
        for (Type? t = type.BaseType; t is not null; t = t.BaseType)
        {
            if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(TestContext<>))
            {
                return true;
            }
        }

        return false;
    }

    // Generic constraints are not inspected; the first combination of requests and result the runtime accepts is used.
    private static Type CloseOverTestRequests(Type type)
    {
        if (!type.IsGenericTypeDefinition)
        {
            return type;
        }

        int arity = type.GetGenericArguments().Length;

        IEnumerable<Type[]> combinations = Enumerable.Range(0, (int)Math.Pow(ArgumentCandidates.Length, arity))
            .Select(i => Enumerable.Range(0, arity)
                .Select(p => ArgumentCandidates[i / (int)Math.Pow(ArgumentCandidates.Length, p) % ArgumentCandidates.Length])
                .ToArray());

        foreach (Type[] arguments in combinations)
        {
            try
            {
                return type.MakeGenericType(arguments);
            }
            catch (ArgumentException)
            {
            }
        }

        throw new InvalidOperationException($"No test request closes {type.Name}.");
    }

    // Finds every public Mock property, so a mock added to a context later is checked too.
    private static IEnumerable<Mock> MocksOf(object context)
        => context.GetType()
            .GetProperties()
            .Where(p => typeof(Mock).IsAssignableFrom(p.PropertyType))
            .Select(p => (Mock)p.GetValue(context)!);
}
