using Financial.Architecture.Tests.Infrastructure;
using FluentAssertions;

namespace Financial.Architecture.Tests;

[Trait("Category", "Unit")]
public class InvestmentDependencyRuleTests
{
    private static readonly IArchitectureQuery Query = new ArchUnitArchitectureQuery();

    private const string DomainAssembly = "Financial.Investment.Domain";
    private const string ApplicationAssembly = "Financial.Investment.Application";

    [Fact]
    public void Domain_Should_Not_Reference_Application()
    {
        Query.ReferencedAssemblies(DomainAssembly)
            .Should().NotContain("Financial.Investment.Application");
    }

    [Fact]
    public void Application_Should_Not_Reference_Infrastructure()
    {
        Query.ReferencedAssemblies(ApplicationAssembly)
            .Should().NotContain("Financial.Investment.Infrastructure");
    }

    [Fact]
    public void WebPageParser_Should_Not_Reference_Investment_Domain()
    {
        Query.ReferencedAssemblies("Financial.Integrations.WebPageParser")
            .Should().NotContain(
                "Financial.Investment.Domain",
                "Integrations/ projects carry no bounded-context types (CLAUDE.md); WebPageParser returns its own WebAssetQuote/WebDividendRecord and Financial.Investment.Infrastructure maps them into Domain value objects");
    }
}
