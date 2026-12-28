using Financial.Investment.Domain.Entities;
using Financial.Investment.Domain.Rules;
using Financial.Shared.Abstractions.Currencies;
using Financial.TestUtilities;
using FluentAssertions;

namespace Financial.Investment.Domain.Tests.Rules;

[Trait("Category", "Unit")]
public class ValueOnDateCalculatorTests
{
    private static readonly DateOnly Date = new(2027, 1, 1);

    [Fact]
    public void Calculate_SumsTheAssetsAndKeepsTheOldestPriceDate()
    {
        var result = Calculate(
            PricedShare("First", 5m, new DateOnly(2026, 12, 24)),
            PricedShare("Oldest", 7m, new DateOnly(2026, 12, 17)),
            PricedShare("Last", 1m, new DateOnly(2026, 12, 20)));

        result.Should().BeEquivalentTo(new ValueOnDate(13m, new DateOnly(2026, 12, 17), []));
    }

    [Fact]
    public void Calculate_WithoutAssets_HasNoValue()
    {
        Calculate().Should().BeEquivalentTo(new ValueOnDate(null, null, []));
    }

    [Fact]
    [Trait("AC", "P78-F05-suggested-values-from-investment-brokers-03")]
    public void Calculate_NamesTheAssetsWithoutAPriceInTheCurrencyByTheDate()
    {
        var result = Calculate(
            PricedShare("Priced", 4m, Date),
            Share("Never priced"),
            PricedShare("Priced later", 9m, Date.AddDays(1)),
            PricedShare("In pounds", 9m, Date, "GBP"),
            PricedShare("In reais", 9m, Date, "BRL"));

        result.Value.Should().BeNull();
        result.AssetsWithoutPrice.Should().Equal("Never priced", "Priced later", "In pounds");
    }

    private static ValueOnDate Calculate(params Asset[] assets) => ValueOnDateCalculator.Calculate(assets, Currency.BRL, Date);

    private static Asset PricedShare(string name, decimal price, DateOnly pricedOn, string currency = "")
    {
        var asset = Share(name);
        asset.SetPrice(pricedOn, price, PriceSource.Manual, currency, null, TestClock.Default, pricedOn);
        return asset;
    }

    private static Asset Share(string name)
    {
        var asset = Asset.Create(name, "ISIN", "BVMF", name);
        asset.AddTransaction(Transaction.Create(new DateTime(2026, 9, 1), Transaction.TransactionType.Buy, 1m, 3m, 0m));
        return asset;
    }
}
