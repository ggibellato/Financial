using System.Globalization;
using Financial.CashFlow.Domain.ValueObjects;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.CashFlow.Domain.Tests.ValueObjects;

[Trait("Category", "Unit")]
public class ZeroPercentOfferRuleTests
{
    [Theory]
    [InlineData("-0.01", 4, "Enter an amount from 0.00 to 100,000.00 with up to 2 decimal places.")]
    [InlineData("100000.01", 4, "Enter an amount from 0.00 to 100,000.00 with up to 2 decimal places.")]
    [InlineData("99.001", 4, "Enter an amount from 0.00 to 100,000.00 with up to 2 decimal places.")]
    [InlineData("99.00", 0, "Enter a number of months from 1 to 120.")]
    [InlineData("99.00", 121, "Enter a number of months from 1 to 120.")]
    public void Create_OutOfRange_Throws(string minimumPurchase, int lengthMonths, string message)
    {
        var act = () => ZeroPercentOfferRule.Create(decimal.Parse(minimumPurchase, CultureInfo.InvariantCulture), lengthMonths);

        act.Should().Throw<ArgumentException>().WithMessage(message);
    }

    [Theory]
    [InlineData("0.00", 1)]
    [InlineData("99.00", 4)]
    [InlineData("100000.00", 120)]
    public void Create_WithinRange_KeepsBothValues(string minimumPurchase, int lengthMonths)
    {
        var minimum = decimal.Parse(minimumPurchase, CultureInfo.InvariantCulture);

        var rule = ZeroPercentOfferRule.Create(minimum, lengthMonths);

        using (new AssertionScope())
        {
            rule.MinimumPurchase.Should().Be(minimum);
            rule.LengthMonths.Should().Be(lengthMonths);
        }
    }

    [Theory]
    [InlineData(2026, 10, 4, 4, 2027, 2, 4)]
    [InlineData(2026, 10, 4, 6, 2027, 4, 4)]
    [InlineData(2026, 10, 31, 4, 2027, 2, 28)]
    public void DefaultEndDate_AddsTheLength(int year, int month, int day, int lengthMonths, int endYear, int endMonth, int endDay)
    {
        var rule = ZeroPercentOfferRule.Create(99m, lengthMonths);

        rule.DefaultEndDate(new DateOnly(year, month, day)).Should().Be(new DateOnly(endYear, endMonth, endDay));
    }

    [Theory]
    [InlineData("98.99", false)]
    [InlineData("99.00", true)]
    public void Allows_AtTheMinimum(string value, bool allowed)
    {
        var rule = ZeroPercentOfferRule.Create(99m, 4);

        rule.Allows(decimal.Parse(value, CultureInfo.InvariantCulture)).Should().Be(allowed);
    }
}
