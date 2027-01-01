using Financial.Architecture.Tests.Infrastructure;
using FluentAssertions;

namespace Financial.Architecture.Tests;

/// <summary>
/// Mechanically enforces the isolation F06/F07/F09 (shared-domain-structure refactor) established:
/// CashFlow.Infrastructure, Investment.Infrastructure, and their Integrations/* projects reach
/// shared contracts only through Financial.Shared.Abstractions, never through
/// Financial.Shared.Infrastructure directly.
/// </summary>
[Trait("Category", "Unit")]
public class SharedInfrastructureIsolationRuleTests
{
    private static readonly IArchitectureQuery Query = new ArchUnitArchitectureQuery();

    public static TheoryData<string> IsolatedProjects => new()
    {
        "Financial.CashFlow.Infrastructure",
        "Financial.Investment.Infrastructure",
        "Financial.Integrations.GoogleCalendar",
        "Financial.Integrations.GoogleCore",
        "Financial.Integrations.GoogleDrive",
        "Financial.Integrations.GoogleSheets",
        "Financial.Integrations.GoogleSignIn",
        "Financial.Integrations.WebPageParser",
        "Financial.Investment.SpreadsheetImport",
    };

    [Theory]
    [MemberData(nameof(IsolatedProjects))]
    public void Project_Should_Not_Reference_Financial_Shared_Infrastructure(string assemblyName)
    {
        var referencedAssemblyNames = Query.ReferencedAssemblies(assemblyName);

        referencedAssemblyNames.Should().NotContain(
            "Financial.Shared.Infrastructure",
            "only the composition roots (Financial.Api) may reference the concrete shared implementation - everything else depends on Financial.Shared.Abstractions alone");
    }
}
