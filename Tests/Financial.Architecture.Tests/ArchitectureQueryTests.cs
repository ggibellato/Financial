using Financial.Architecture.Tests.Infrastructure;
using FluentAssertions;

namespace Financial.Architecture.Tests;

[Trait("Category", "Unit")]
public class ArchitectureQueryTests
{
    private static readonly IArchitectureQuery Query = new ArchUnitArchitectureQuery();

    [Fact]
    public void ReferencedAssemblies_Reads_The_Compiled_References_By_Simple_Name()
    {
        Query.ReferencedAssemblies("Financial.CashFlow.Application")
            .Should().Contain(["Financial.CashFlow.Domain", "Financial.Shared.Abstractions"])
            .And.NotContain("Financial.CashFlow.Application");
    }
}
