using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Domain.Rules;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Currencies;
using FluentAssertions;

namespace Financial.CashFlow.Domain.Tests.Rules;

[Trait("Category", "Unit")]
public class AssetSectionTotalsTests
{
    [Fact]
    public void Of_SumsTheTotalledSectionsAndLeavesLifeInsuranceOut()
    {
        var totals = AssetSectionTotals.Of(
        [
            Value("Chip", AssetSection.UnitedKingdom, Currency.GBP, 100.10m),
            Value("Cover", AssetSection.LifeInsurance, Currency.GBP, 328000m),
            Value("Overdraft", AssetSection.UnitedKingdom, Currency.GBP, -30m)
        ]);

        totals.Should().Equal(
            new AssetSectionTotal(AssetSection.Brazil, Currency.BRL, null),
            new AssetSectionTotal(AssetSection.UnitedKingdom, Currency.GBP, 70.10m));
    }

    [Fact]
    public void Of_ASectionWhoseOnlyValueIsZero_IsZero()
    {
        var totals = AssetSectionTotals.Of([Value("Sold flat", AssetSection.Brazil, Currency.BRL, 0m)]);

        totals.First().Total.Should().Be(0m);
    }

    private static AssetValue Value(string name, AssetSection section, Currency currency, decimal value) =>
        AssetValue.Create(AssetLine.Create(name, section, currency), value);
}
