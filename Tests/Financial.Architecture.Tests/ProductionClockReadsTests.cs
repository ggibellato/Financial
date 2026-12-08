using Financial.Architecture.Tests.Fixtures;
using Financial.Architecture.Tests.Infrastructure;
using Financial.Shared.Infrastructure.Persistence;
using FluentAssertions;

namespace Financial.Architecture.Tests;

[Trait("Category", "Integration")]
public class ProductionClockReadsTests
{
    private const string SystemClockRead = "System.TimeProvider::get_System(";

    private static readonly IArchitectureQuery Query = new ArchUnitArchitectureQuery();

    private static readonly string[] WallClockReads =
    [
        "System.DateTime::get_Now(",
        "System.DateTime::get_Today(",
        "System.DateTime::get_UtcNow(",
        "System.DateTimeOffset::get_Now(",
        "System.DateTimeOffset::get_UtcNow(",
    ];

    [Fact]
    public void Production_Code_Reads_Time_Only_Through_An_Injected_TimeProvider()
    {
        var readers = Query.TypesDependingOn(ProductionAssemblies.Backend, ReadsTheWallClock);

        readers.Should().BeEmpty(
            "production time must come from an injected TimeProvider so tests can pin it (docs/rules/implementation.md §Tests)");
    }

    [Fact]
    public void Only_The_Composition_Roots_Use_The_System_Clock()
    {
        var readers = Query.TypesDependingOn(ProductionAssemblies.Backend, ReadsTheSystemClock);

        using var _ = new FluentAssertions.Execution.AssertionScope();
        readers.Should().Contain(typeof(DebouncedJsonStorage).FullName);
        readers.Where(type => !IsCompositionRoot(type)).Should().BeEmpty(
            "services take a TimeProvider; only the DI setup registers TimeProvider.System");
    }

    [Fact]
    public void ClockQuery_FindsPlantedReads()
    {
        var assembly = typeof(PlantedWallClockReader).Assembly;

        using var _ = new FluentAssertions.Execution.AssertionScope();
        Query.TypesDependingOn([assembly], ReadsTheWallClock).Should().Contain(typeof(PlantedWallClockReader).FullName);
        Query.TypesDependingOn([assembly], ReadsTheSystemClock).Should().Contain(typeof(PlantedSystemClockReader).FullName);
    }

    private static bool ReadsTheWallClock(string targetName) =>
        WallClockReads.Any(read => targetName.Contains(read, StringComparison.Ordinal));

    private static bool ReadsTheSystemClock(string targetName) => targetName.Contains(SystemClockRead, StringComparison.Ordinal);

    private static bool IsCompositionRoot(string typeName) =>
        typeName.Contains(".DependencyInjection.", StringComparison.Ordinal) || typeName == typeof(DebouncedJsonStorage).FullName;
}
