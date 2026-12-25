using Financial.Architecture.Tests.Infrastructure;
using FluentAssertions;

namespace Financial.Architecture.Tests;

[Trait("Category", "Unit")]
public class CashFlowDependencyRuleTests
{
    private static readonly IArchitectureQuery Query = new ArchUnitArchitectureQuery();

    private const string DomainAssembly = "Financial.CashFlow.Domain";
    private const string ApplicationAssembly = "Financial.CashFlow.Application";

    [Fact]
    public void Domain_Should_Not_Reference_Application()
    {
        Query.ReferencedAssemblies(DomainAssembly)
            .Should().NotContain("Financial.CashFlow.Application");
    }

    [Fact]
    public void Application_Should_Not_Reference_Infrastructure()
    {
        Query.ReferencedAssemblies(ApplicationAssembly)
            .Should().NotContain("Financial.CashFlow.Infrastructure");
    }

    [Fact]
    public void Application_Should_Not_Reference_GoogleCalendar_Integration()
    {
        // ICalendarProvider is Application-owned and provider-agnostic, so Google SDK types never
        // cross into Application; only Infrastructure's GoogleCalendarProviderAdapter may depend
        // on Integrations/GoogleCalendar.
        Query.ReferencedAssemblies(ApplicationAssembly)
            .Should().NotContain("Financial.Integrations.GoogleCalendar");
    }
}
