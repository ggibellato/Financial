using System.Reflection;
using Financial.Architecture.Tests.Fixtures;
using Financial.Architecture.Tests.Infrastructure;
using FluentAssertions;

namespace Financial.Architecture.Tests;

[Trait("Category", "Integration")]
public class ControllerDependencyRuleTests
{
    private const string ControllersNamespace = "Financial.Api.Controllers.";

    private static readonly IArchitectureQuery Query = new ArchUnitArchitectureQuery();

    private static readonly string[] InfrastructureNamespaces =
    [
        "Financial.CashFlow.Infrastructure.",
        "Financial.Investment.Infrastructure.",
        "Financial.Shared.Infrastructure.",
    ];

    [Fact]
    public void Controllers_Should_Not_Depend_On_Infrastructure()
    {
        var dependents = Query.TypesDependingOn([Assembly.Load("Financial.Api")], IsInfrastructure);

        dependents.Where(type => type.StartsWith(ControllersNamespace, StringComparison.Ordinal))
            .Should().BeEmpty("controllers call Application services; only Program.cs and the DI setup compose Infrastructure (CLAUDE.md invariant 1)");
    }

    [Fact]
    public void InfrastructureQuery_FindsPlantedDependent()
    {
        var dependents = Query.TypesDependingOn([typeof(PlantedInfrastructureController).Assembly], IsInfrastructure);

        dependents.Should().Contain(typeof(PlantedInfrastructureController).FullName);
    }

    private static bool IsInfrastructure(string targetName) =>
        InfrastructureNamespaces.Any(prefix => targetName.StartsWith(prefix, StringComparison.Ordinal));
}
