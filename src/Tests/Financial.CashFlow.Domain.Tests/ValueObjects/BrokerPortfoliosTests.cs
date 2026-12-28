using Financial.CashFlow.Domain.ValueObjects;
using FluentAssertions;

namespace Financial.CashFlow.Domain.Tests.ValueObjects;

[Trait("Category", "Unit")]
public class BrokerPortfoliosTests
{
    [Fact]
    public void Create_WithRepeatedPortfolios_KeepsEachOnceInOrder()
    {
        BrokerPortfolios.Create("XPI", ["FII", "Acoes", "FII"]).Portfolios.Should().Equal("FII", "Acoes");
    }

    [Fact]
    public void Create_WithoutPortfolios_IsRefused()
    {
        var act = () => BrokerPortfolios.Create("XPI", []);

        act.Should().Throw<ArgumentException>().WithMessage("Choose at least one portfolio.");
    }
}
