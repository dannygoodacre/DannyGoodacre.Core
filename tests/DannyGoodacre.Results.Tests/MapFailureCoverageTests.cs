using System.Runtime.CompilerServices;

namespace DannyGoodacre.Results.Tests;

public sealed class MapFailureCoverageTests
{
    public static TheoryData<Type> FailureTypes => [.. typeof(IResult).Assembly.GetTypes().Where(IsNonGenericFailure)];

    [Fact]
    public void FailureTypes_FindsEveryOutcomeType()
    {
        // Guards the discovery below: if it finds nothing, the theory would pass with no cases.
        Assert.NotEmpty(FailureTypes);
    }

    [Theory]
    [MemberData(nameof(FailureTypes))]
    public void MapFailure_HandlesEveryNonGenericFailureType(Type failureType)
    {
        // Arrange
        // No constructor runs, so a new outcome type needs no sample instance here.
        var failure = (IResult)RuntimeHelpers.GetUninitializedObject(failureType);

        // Act
        IResult<int> mapped = failure.MapFailure<int>();

        // Assert
        Assert.Equal(failureType, mapped.GetType().BaseType);
    }

    private static bool IsNonGenericFailure(Type type)
        => type is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false }
           && typeof(IResult).IsAssignableFrom(type)
           && !typeof(ISuccessResult).IsAssignableFrom(type);
}
