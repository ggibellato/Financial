using Financial.Architecture.Tests.Infrastructure;
using FluentAssertions;

namespace Financial.Architecture.Tests;

[Trait("Category", "Unit")]
public class SharedInfrastructureDependencyRuleTests
{
    private static readonly IArchitectureQuery Query = new ArchUnitArchitectureQuery();

    private const string SharedInfrastructureAssembly = "Financial.Shared.Infrastructure";

    [Fact]
    public void SharedInfrastructure_Should_Not_Reference_CashFlow_Or_Investment_Assemblies()
    {
        var referencedAssemblyNames = Query.ReferencedAssemblies(SharedInfrastructureAssembly);

        referencedAssemblyNames.Should().NotContain(name =>
            name.Contains("CashFlow", StringComparison.Ordinal) ||
            name.Contains("Investment", StringComparison.Ordinal));
    }
}
