using System.Reflection;
using System.Text.RegularExpressions;
using Financial.Architecture.Tests.Fixtures;
using Financial.Architecture.Tests.Infrastructure;
using Financial.CashFlow.Infrastructure.Repositories;
using Financial.Investment.Infrastructure.Repositories;
using FluentAssertions;

namespace Financial.Architecture.Tests;

[Trait("Category", "Integration")]
public partial class RepositoryPlacementRuleTests
{
    private static readonly IArchitectureQuery Query = new ArchUnitArchitectureQuery();

    private static readonly Assembly[] ProductionAndToolAssemblies =
    [
        .. ProductionAssemblies.Backend,
        Assembly.Load("Financial.Investment.SpreadsheetImport"),
        Assembly.Load("Financial.CashFlow.Infrastructure.Tools.CashFlowSpreadsheetImport"),
    ];

    [GeneratedRegex(@"(^|\.)I\w+Repository$")]
    private static partial Regex RepositoryInterfaceName();

    [Fact]
    public void Repository_Implementations_Should_Live_In_Infrastructure()
    {
        var implementations = Query.TypesImplementing(ProductionAndToolAssemblies, IsRepositoryInterface);

        using var _ = new FluentAssertions.Execution.AssertionScope();
        implementations.Select(implementation => implementation.TypeName).Should().Contain(
            [typeof(CashFlowJsonRepository).FullName!, typeof(InvestmentJsonRepository).FullName!]);
        implementations.Where(implementation => !implementation.AssemblyName.Contains(".Infrastructure", StringComparison.Ordinal))
            .Should().BeEmpty("a repository interface belongs to Domain or Application and only Infrastructure implements it (CLAUDE.md invariant 2)");
    }

    [Fact]
    public void RepositoryQuery_FindsPlantedImplementation()
    {
        var implementations = Query.TypesImplementing([typeof(PlantedRepository).Assembly], IsRepositoryInterface);

        implementations.Should().ContainSingle()
            .Which.Should().Be(new ImplementingType(typeof(PlantedRepository).FullName!, "Financial.Architecture.Tests"));
    }

    private static bool IsRepositoryInterface(string interfaceName) => RepositoryInterfaceName().IsMatch(interfaceName);
}
