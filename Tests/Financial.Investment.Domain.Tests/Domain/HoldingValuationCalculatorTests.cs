using Financial.Investment.Domain.Entities;
using Financial.Investment.Domain.Rules;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;
using static Financial.TestUtilities.TestBalanceFlows;

namespace Financial.Investment.Domain.Tests;

[Trait("Category", "Unit")]
public class HoldingValuationCalculatorTests
{
    private static readonly DateOnly ValuationDate = new(2026, 9, 10);

    [Fact]
    public void Calculate_NoPrice_MarketValueAndUnrealisedGainAndPriceAsOfDateAreAllNull()
    {
        var result = HoldingValuationCalculator.Calculate(Holding(10m, 5m), ValuationDate);

        result.MarketValue.Should().BeNull();
        result.UnrealisedGain.Should().BeNull();
        result.PriceAsOfDate.Should().BeNull();
    }

    [Fact]
    public void Calculate_WithPrice_MarketValueAndUnrealisedGainAndPriceAsOfDateAreAllPopulated()
    {
        var result = HoldingValuationCalculator.Calculate(Holding(10m, 5m, price: (ValuationDate, 8m)), ValuationDate);

        result.MarketValue.Should().Be(80m);
        result.UnrealisedGain.Should().Be(30m);
        result.PriceAsOfDate.Should().Be(ValuationDate);
    }

    [Fact]
    public void Calculate_CostOfUnitsHeld_IsQuantityTimesAveragePrice()
    {
        var result = HoldingValuationCalculator.Calculate(Holding(10m, 5m, price: (ValuationDate, 8m)), ValuationDate);

        result.CostOfUnitsHeld.Should().Be(50m);
    }

    [Fact]
    public void Calculate_QuantityHolding_HasNoNetFlowsSinceThePrice()
    {
        var result = HoldingValuationCalculator.Calculate(Holding(10m, 5m, price: (ValuationDate, 8m)), ValuationDate);

        result.NetFlowsSincePrice.Should().BeNull();
    }

    [Fact]
    public void Calculate_UnrealisedGain_IsMarketValueMinusCostOfUnitsHeld()
    {
        var result = HoldingValuationCalculator.Calculate(Holding(10m, 5m, price: (ValuationDate, 3m)), ValuationDate);

        result.MarketValue.Should().Be(30m);
        result.UnrealisedGain.Should().Be(result.MarketValue!.Value - result.CostOfUnitsHeld);
        result.UnrealisedGain.Should().Be(-20m);
    }

    [Fact]
    public void Calculate_PriceDatedTheValuationDate_IsNotStale()
    {
        var monday = new DateOnly(2026, 8, 31);

        var result = HoldingValuationCalculator.Calculate(Holding(10m, 5m, price: (monday, 8m)), monday);

        result.MarketStatus.Should().Be(MarketStatus.Current);
    }

    [Fact]
    public void Calculate_FridayPriceReadOnMonday_IsCurrent()
    {
        var friday = new DateOnly(2026, 8, 28);

        var result = HoldingValuationCalculator.Calculate(Holding(10m, 5m, price: (friday, 8m)), new DateOnly(2026, 8, 31));

        result.MarketStatus.Should().Be(MarketStatus.Current);
    }

    [Fact]
    public void Calculate_FridayPriceReadOnTuesday_IsStale()
    {
        var friday = new DateOnly(2026, 8, 28);

        var result = HoldingValuationCalculator.Calculate(Holding(10m, 5m, price: (friday, 8m)), new DateOnly(2026, 9, 1));

        result.MarketStatus.Should().Be(MarketStatus.Stale);
    }

    [Fact]
    public void Calculate_NoPrice_PriceOnlyReturnAndTotalReturnDefaultNull()
    {
        var result = HoldingValuationCalculator.Calculate(Holding(10m, 5m), ValuationDate);

        result.PriceOnlyReturn.Should().BeNull();
        result.TotalReturn.Should().BeNull();
    }

    [Fact]
    public void Calculate_ZeroQuantityAndNoPrice_IsZeroAndCurrent()
    {
        var result = HoldingValuationCalculator.Calculate(Holding(0m, 0m), ValuationDate);

        using (new AssertionScope())
        {
            result.MarketValue.Should().Be(0m);
            result.UnrealisedGain.Should().Be(0m);
            result.PriceAsOfDate.Should().BeNull();
            result.MarketStatus.Should().Be(MarketStatus.Current);
        }
    }

    [Fact]
    public void Calculate_NonZeroQuantityAndNoPrice_StillReportsUnavailable()
    {
        var result = HoldingValuationCalculator.Calculate(Holding(10m, 5m), ValuationDate);

        result.MarketValue.Should().BeNull();
        result.MarketStatus.Should().Be(MarketStatus.Unavailable);
    }

    [Fact]
    public void NotMarkedToMarket_MarketValueIsZero_NotNull()
    {
        var result = HoldingValuationCalculator.NotMarkedToMarket(28m, 71.5m);

        result.MarketValue.Should().Be(0m);
    }

    [Fact]
    public void NotMarkedToMarket_NeverReportsUnrealisedGain()
    {
        var result = HoldingValuationCalculator.NotMarkedToMarket(28m, 71.5m);

        result.UnrealisedGain.Should().BeNull();
    }

    [Fact]
    public void NotMarkedToMarket_ReportsNoPriceAsOfDateAndIsNeverStale()
    {
        var result = HoldingValuationCalculator.NotMarkedToMarket(28m, 71.5m);

        result.PriceAsOfDate.Should().BeNull();
        result.MarketStatus.Should().Be(MarketStatus.Current);
    }

    [Fact]
    public void NotMarkedToMarket_StillReportsCostOfUnitsHeld()
    {
        var result = HoldingValuationCalculator.NotMarkedToMarket(28m, 71.5m);

        result.CostOfUnitsHeld.Should().Be(2002m);
    }

    [Theory]
    [InlineData(ValuationMethod.ProviderValue, 5000)]
    [InlineData(ValuationMethod.Manual, 1234.56)]
    public void Calculate_BalanceHolding_MarketValueIsTheRecordedFigureDirectly(ValuationMethod method, decimal recorded)
    {
        var result = HoldingValuationCalculator.Calculate(Holding(0m, 0m, method, (ValuationDate, recorded)), ValuationDate);

        result.MarketValue.Should().Be(recorded);
    }

    [Fact]
    public void Calculate_BalanceHolding_WrittenDownToZero_MarketValueIsZero()
    {
        var result = HoldingValuationCalculator.Calculate(Holding(0m, 0m, ValuationMethod.ProviderValue, (ValuationDate, 0m)), ValuationDate);

        result.MarketValue.Should().Be(0m);
    }

    [Fact]
    public void Calculate_BalanceHolding_NoSnapshot_IsUnavailable()
    {
        var result = HoldingValuationCalculator.Calculate(Holding(0m, 0m, ValuationMethod.ProviderValue), ValuationDate);

        using (new AssertionScope())
        {
            result.MarketValue.Should().BeNull();
            result.MarketStatus.Should().Be(MarketStatus.Unavailable);
        }
    }

    [Fact]
    public void Calculate_BalanceHolding_EntryPlusFlowsSinceIt_IsMarketValue()
    {
        var asset = Holding(0m, 0m, ValuationMethod.ProviderValue, (new DateOnly(2026, 8, 1), 12000m));
        asset.RecordTransaction(Deposit(new DateTime(2026, 7, 1), 10000m));
        asset.RecordTransaction(Deposit(new DateTime(2026, 8, 20), 1000m));

        var result = HoldingValuationCalculator.Calculate(asset, ValuationDate);

        using (new AssertionScope())
        {
            result.MarketValue.Should().Be(13000m);
            result.NetFlowsSincePrice.Should().Be(1000m);
            result.PriceAsOfDate.Should().Be(new DateOnly(2026, 8, 1));
        }
    }

    [Fact]
    public void Calculate_BalanceHolding_InvestedAndUnrealisedFromRemainingInvested()
    {
        var asset = Holding(0m, 0m, ValuationMethod.ProviderValue, (new DateOnly(2026, 9, 1), 11500m));
        asset.RecordTransaction(Deposit(new DateTime(2026, 3, 1), 6000m));
        asset.RecordTransaction(Deposit(new DateTime(2026, 6, 1), 4000m));

        var result = HoldingValuationCalculator.Calculate(asset, ValuationDate);

        using (new AssertionScope())
        {
            result.CostOfUnitsHeld.Should().Be(10000m);
            result.UnrealisedGain.Should().Be(1500m);
        }
    }

    [Fact]
    public void Calculate_BalanceHoldingWithDepositsAndNoEntry_IsUnavailable()
    {
        var asset = Holding(0m, 0m, ValuationMethod.ProviderValue);
        asset.RecordTransaction(Deposit(new DateTime(2026, 3, 1), 6000m));

        var result = HoldingValuationCalculator.Calculate(asset, ValuationDate);

        using (new AssertionScope())
        {
            result.MarketValue.Should().BeNull();
            result.CostOfUnitsHeld.Should().Be(6000m);
            result.MarketStatus.Should().Be(MarketStatus.Unavailable);
        }
    }

    [Fact]
    public void Calculate_BalanceHoldingFullyWithdrawnWithNoEntry_IsZeroAndCurrent()
    {
        var asset = Holding(0m, 0m, ValuationMethod.ProviderValue);
        asset.RecordTransaction(Deposit(new DateTime(2026, 3, 1), 6000m));
        asset.RecordTransaction(Withdrawal(new DateTime(2026, 8, 1), 6200m, balanceBefore: 6200m));

        var result = HoldingValuationCalculator.Calculate(asset, ValuationDate);

        using (new AssertionScope())
        {
            result.MarketValue.Should().Be(0m);
            result.CostOfUnitsHeld.Should().Be(0m);
            result.UnrealisedGain.Should().Be(0m);
            result.MarketStatus.Should().Be(MarketStatus.Current);
        }
    }

    [Fact]
    public void Calculate_BalanceHoldingFullyWithdrawnAfterItsEntry_IsZero()
    {
        var asset = Holding(0m, 0m, ValuationMethod.ProviderValue, (new DateOnly(2026, 7, 1), 6100m));
        asset.RecordTransaction(Deposit(new DateTime(2026, 3, 1), 6000m));
        asset.RecordTransaction(Withdrawal(new DateTime(2026, 8, 1), 6200m, balanceBefore: 6200m));

        var result = HoldingValuationCalculator.Calculate(asset, ValuationDate);

        using (new AssertionScope())
        {
            result.MarketValue.Should().Be(0m);
            result.UnrealisedGain.Should().Be(0m);
            result.NetFlowsSincePrice.Should().BeNull();
            result.PriceAsOfDate.Should().Be(new DateOnly(2026, 7, 1));
        }
    }

    [Fact]
    public void Calculate_TransactionDatedAfterTheValuationDate_StillCountsInTheValue()
    {
        var asset = Holding(10m, 5m, price: (ValuationDate, 8m));
        asset.AddTransaction(Transaction.Create(new DateTime(2026, 9, 11), Transaction.TransactionType.Buy, 2m, 5m, 0m));

        var result = HoldingValuationCalculator.Calculate(asset, ValuationDate);

        using (new AssertionScope())
        {
            result.MarketValue.Should().Be(96m);
            result.CostOfUnitsHeld.Should().Be(60m);
        }
    }

    private static Asset Holding(decimal quantity, decimal averagePrice, ValuationMethod method = ValuationMethod.Unspecified, (DateOnly Date, decimal Value)? price = null)
    {
        var asset = Asset.Create("HOLDING", "ISIN", "", "HOLDING");
        asset.SetValuationMethod(method);
        if (quantity > 0m)
        {
            asset.AddTransaction(Transaction.Create(new DateTime(2026, 1, 1), Transaction.TransactionType.Buy, quantity, averagePrice, 0m));
        }

        if (price is { } entry)
        {
            asset.SetPrice(entry.Date, entry.Value, isManual: false);
        }

        return asset;
    }
}
