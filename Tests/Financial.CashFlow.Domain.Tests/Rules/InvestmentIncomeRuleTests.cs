using Financial.CashFlow.Domain.Rules;
using Financial.Shared.Abstractions.Currencies;
using FluentAssertions;

namespace Financial.CashFlow.Domain.Tests.Rules;

[Trait("Category", "Unit")]
public class InvestmentIncomeRuleTests
{
    [Fact]
    public void Counts_GbpIncome()
    {
        InvestmentIncomeRule.Counts(Currency.GBP).Should().BeTrue();
    }

    [Theory]
    [InlineData(Currency.BRL)]
    [InlineData(Currency.USD)]
    public void DoesNotCount_NonGbpIncome(Currency currency)
    {
        InvestmentIncomeRule.Counts(currency).Should().BeFalse();
    }
}
