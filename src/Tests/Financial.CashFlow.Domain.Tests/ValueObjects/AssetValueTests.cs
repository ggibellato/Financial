using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Currencies;
using FluentAssertions;

namespace Financial.CashFlow.Domain.Tests.ValueObjects;

[Trait("Category", "Unit")]
public class AssetValueTests
{
    private readonly AssetLine _chip = AssetLine.Create("Chip", AssetSection.UnitedKingdom, Currency.GBP);

    [Theory]
    [InlineData("0")]
    [InlineData("-1250.5")]
    [InlineData("65143.03")]
    [InlineData("10.500")]
    public void Create_WithAtMostTwoDecimalPlaces_KeepsTheLineAndValue(string text)
    {
        var amount = decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

        var value = AssetValue.Create(_chip, amount);

        value.Line.Should().BeSameAs(_chip);
        value.Value.Should().Be(amount);
    }

    [Theory]
    [InlineData(0.001)]
    [InlineData(-10.555)]
    public void Create_WithMoreDecimalPlaces_Throws(double amount)
    {
        var act = () => AssetValue.Create(_chip, (decimal)amount);

        act.Should().Throw<ArgumentException>().WithMessage("Enter an amount with at most 2 decimal places.");
    }
}
