using Financial.CashFlow.Domain.Rules;
using Financial.Shared.Abstractions.Currencies;
using FluentAssertions;

namespace Financial.CashFlow.Domain.Tests.Rules;

[Trait("Category", "Unit")]
public class InvestmentIncomeRuleTests
{
    private static readonly DateOnly StartMonth = new(2027, 1, 1);

    [Fact]
    public void Counts_GbpIncomeOnTheFirstDayOfTheStartMonth()
    {
        InvestmentIncomeRule.Counts(new DateOnly(2027, 1, 1), Currency.GBP, StartMonth).Should().BeTrue();
    }

    [Fact]
    public void DoesNotCount_IncomeOnTheLastDayBeforeTheStartMonth()
    {
        InvestmentIncomeRule.Counts(new DateOnly(2026, 12, 31), Currency.GBP, StartMonth).Should().BeFalse();
    }

    [Theory]
    [InlineData(Currency.BRL)]
    [InlineData(Currency.USD)]
    public void DoesNotCount_NonGbpIncome(Currency currency)
    {
        InvestmentIncomeRule.Counts(new DateOnly(2027, 1, 10), currency, StartMonth).Should().BeFalse();
    }

    [Fact]
    public void CountsNothing_WithoutAStartMonth()
    {
        InvestmentIncomeRule.Counts(new DateOnly(2027, 1, 10), Currency.GBP, null).Should().BeFalse();
    }

    [Fact]
    public void Counts_FromTheFirstDayOfAStartMonthGivenMidMonth()
    {
        InvestmentIncomeRule.Counts(new DateOnly(2027, 1, 1), Currency.GBP, new DateOnly(2027, 1, 15)).Should().BeTrue();
    }
}
