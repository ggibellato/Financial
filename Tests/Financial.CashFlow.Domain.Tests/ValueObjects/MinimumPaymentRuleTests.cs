using System.Globalization;
using Financial.CashFlow.Domain.ValueObjects;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.CashFlow.Domain.Tests.ValueObjects;

[Trait("Category", "Unit")]
public class MinimumPaymentRuleTests
{
    private const string PercentageMessage = "Enter a percentage from 0.01 to 100 with up to 2 decimal places, or leave it empty.";
    private const string AmountMessage = "Enter an amount from 0.00 to 10,000.00 with up to 2 decimal places.";

    private static decimal Money(string value) => decimal.Parse(value, CultureInfo.InvariantCulture);

    [Theory]
    [InlineData("0", "5.00", PercentageMessage)]
    [InlineData("100.01", "5.00", PercentageMessage)]
    [InlineData("2.001", "5.00", PercentageMessage)]
    [InlineData(null, "-0.01", AmountMessage)]
    [InlineData(null, "10000.01", AmountMessage)]
    [InlineData(null, "5.001", AmountMessage)]
    public void Create_OutOfRange_Throws(string? percentage, string lowestAmount, string message)
    {
        var act = () => MinimumPaymentRule.Create(percentage is null ? null : Money(percentage), Money(lowestAmount));

        act.Should().Throw<ArgumentException>().WithMessage(message);
    }

    [Theory]
    [InlineData("0.01", "0.00")]
    [InlineData("100", "10000.00")]
    [InlineData(null, "5.00")]
    public void Create_WithinRange_KeepsBothValues(string? percentage, string lowestAmount)
    {
        var expectedPercentage = percentage is null ? (decimal?)null : Money(percentage);

        var rule = MinimumPaymentRule.Create(expectedPercentage, Money(lowestAmount));

        using (new AssertionScope())
        {
            rule.Percentage.Should().Be(expectedPercentage);
            rule.LowestAmount.Should().Be(Money(lowestAmount));
        }
    }

    [Theory]
    [Trait("AC", "P74-F03-part-payments-12")]
    [InlineData("500.00", "10.00")]
    [InlineData("211.14", "5.00")]
    [InlineData("3.20", "3.20")]
    [InlineData("0.00", "0.00")]
    [InlineData("-12.00", "0.00")]
    [InlineData("250.01", "5.01")]
    public void Estimate_TwoPercentAtLeastFivePounds(string statementBalance, string expected)
    {
        var rule = MinimumPaymentRule.Create(2m, 5m);

        rule.Estimate(Money(statementBalance)).Should().Be(Money(expected));
    }

    [Theory]
    [Trait("AC", "P74-F03-part-payments-13")]
    [InlineData("500.00", "5.00")]
    [InlineData("3.20", "3.20")]
    public void Estimate_WithoutPercentage_IsTheLowestAmountCappedAtTheBalance(string statementBalance, string expected)
    {
        var rule = MinimumPaymentRule.Create(null, 5m);

        rule.Estimate(Money(statementBalance)).Should().Be(Money(expected));
    }
}
