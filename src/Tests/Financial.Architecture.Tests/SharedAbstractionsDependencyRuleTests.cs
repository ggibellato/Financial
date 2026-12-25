using Financial.Architecture.Tests.Infrastructure;
using FluentAssertions;

namespace Financial.Architecture.Tests;

[Trait("Category", "Unit")]
public class SharedAbstractionsDependencyRuleTests
{
    private static readonly IArchitectureQuery Query = new ArchUnitArchitectureQuery();

    private const string SharedAbstractionsAssembly = "Financial.Shared.Abstractions";

    [Fact]
    public void SharedAbstractions_Should_Have_No_Financial_Project_Dependencies()
    {
        var referencedAssemblyNames = Query.ReferencedAssemblies(SharedAbstractionsAssembly);

        referencedAssemblyNames.Should().NotContain(name => name.StartsWith("Financial.", StringComparison.Ordinal));
    }
}
