using Financial.Investment.Domain.Entities;
using Financial.Investment.Domain.Rules;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;
using System.Globalization;
using static Financial.TestUtilities.TestBalanceFlows;

namespace Financial.Investment.Domain.Tests.Rules;

[Trait("Category", "Unit")]
public class ValuationRulesTests
{
    [Theory]
    [InlineData(ValuationMethod.ProviderValue)]
    [InlineData(ValuationMethod.Manual)]
    public void For_ProviderValueAndManual_ArePositionTotal(ValuationMethod method)
    {
        ValuationRules.For(method).Should().BeSameAs(ValuationRules.PositionTotal);
    }

    [Theory]
    [InlineData(ValuationMethod.Unspecified)]
    [InlineData(ValuationMethod.MarketPrice)]
    [InlineData(ValuationMethod.BondQuote)]
    public void For_OtherMethods_ArePerUnit(ValuationMethod method)
    {
        ValuationRules.For(method).Should().BeSameAs(ValuationRules.PerUnit);
    }

    [Fact]
    public void ForBalanceHoldings_OnlyForPositionTotal()
    {
        using (new AssertionScope())
        {
            ValuationRules.PositionTotal.ForBalanceHoldings.Should().BeTrue();
            ValuationRules.PerUnit.ForBalanceHoldings.Should().BeFalse();
        }
    }

    [Fact]
    public void PositionTotal_IsNeverFetchedAndRecordsProviderValuation()
    {
        using (new AssertionScope())
        {
            ValuationRules.PositionTotal.FetchesAutomatically.Should().BeFalse();
            ValuationRules.PositionTotal.ManualEntrySource.Should().Be(PriceSource.ProviderValuation);
            ValuationRules.PerUnit.FetchesAutomatically.Should().BeTrue();
            ValuationRules.PerUnit.ManualEntrySource.Should().Be(PriceSource.Manual);
        }
    }

    [Fact]
    public void AllowsZeroPrice_OnlyForPositionTotal()
    {
        using (new AssertionScope())
        {
            ValuationRules.PositionTotal.AllowsZeroPrice.Should().BeTrue();
            ValuationRules.PerUnit.AllowsZeroPrice.Should().BeFalse();
        }
    }

    [Fact]
    public void ValueOn_PerUnitMultipliesTheQuantityHeldAndPositionTotalTakesTheRecordedFigure()
    {
        var asset = Asset.Create("HOLDING", "ISIN", "", "HOLDING");
        asset.AddTransaction(Transaction.Create(new DateTime(2026, 1, 5), Transaction.TransactionType.Buy, 4m, 20m, 0m));
        var price = Snapshot(25m);

        using (new AssertionScope())
        {
            ValuationRules.PerUnit.ValueOn(asset, price, TestClock.Today).Should().Be(100m);
            ValuationRules.PositionTotal.ValueOn(asset, price, price.Date).Should().Be(25m);
        }
    }

    [Fact]
    public void PositionTotal_ValueOn_AddsTheNetFlowsSinceTheEntry()
    {
        var asset = Asset.Create("PREV", "", "", "PREV");
        asset.AddTransaction(Transaction.Create(new DateTime(2026, 8, 20), Transaction.TransactionType.Buy, 1m, 1000m, 0m));
        asset.AddTransaction(Transaction.Create(new DateTime(2026, 8, 25), Transaction.TransactionType.Sell, 1m, 300m, 0m));
        var entry = AssetPriceSnapshot.Create(new DateOnly(2026, 8, 1), 12000m, ValuationMethod.MarketPrice, PriceSource.ProviderValuation, string.Empty, null, TestClock.Default, new DateOnly(2026, 8, 1));

        using (new AssertionScope())
        {
            ValuationRules.PositionTotal.ValueOn(asset, entry, new DateOnly(2026, 9, 1)).Should().Be(12700m);
            ValuationRules.PositionTotal.ValueOn(asset, entry, new DateOnly(2026, 8, 22)).Should().Be(13000m);
        }
    }

    [Fact]
    public void PositionTotal_IsClosed_OnlyOnceAFullWithdrawalLeavesNothingInvested()
    {
        var asset = BalanceHolding();
        var closedBefore = ValuationRules.PositionTotal.IsClosed(asset);
        asset.RecordTransaction(Deposit(new DateTime(2026, 10, 1), 10000m));
        var closedWithDeposit = ValuationRules.PositionTotal.IsClosed(asset);
        asset.RecordTransaction(Withdrawal(new DateTime(2026, 11, 5), 13050m, balanceBefore: 13050m));

        using (new AssertionScope())
        {
            closedBefore.Should().BeFalse();
            closedWithDeposit.Should().BeFalse();
            ValuationRules.PositionTotal.IsClosed(asset).Should().BeTrue();
        }
    }

    [Fact]
    public void PerUnit_IsClosed_WhenNoUnitsAreHeld()
    {
        var asset = Asset.Create("HOLDING", "ISIN", "", "HOLDING");
        var closedBefore = ValuationRules.PerUnit.IsClosed(asset);
        asset.AddTransaction(Transaction.Create(new DateTime(2026, 1, 5), Transaction.TransactionType.Buy, 4m, 20m, 0m));

        using (new AssertionScope())
        {
            closedBefore.Should().BeTrue();
            ValuationRules.PerUnit.IsClosed(asset).Should().BeFalse();
        }
    }

    [Theory]
    [InlineData(4, false)]
    [InlineData(5, true)]
    [InlineData(9, true)]
    [InlineData(10, false)]
    public void PerUnit_IsHeldOn_FromThePurchaseUntilTheFullSale(int day, bool expected)
    {
        var asset = Asset.Create("HOLDING", "ISIN", "", "HOLDING");
        asset.AddTransaction(Transaction.Create(new DateTime(2026, 1, 5), Transaction.TransactionType.Buy, 4m, 20m, 0m));
        asset.AddTransaction(Transaction.Create(new DateTime(2026, 1, 10), Transaction.TransactionType.Sell, 4m, 25m, 0m));

        ValuationRules.PerUnit.IsHeldOn(asset, new DateOnly(2026, 1, day)).Should().Be(expected);
    }

    [Theory]
    [InlineData("2026-09-30", false)]
    [InlineData("2026-10-01", true)]
    [InlineData("2026-11-04", true)]
    [InlineData("2026-11-05", false)]
    [Trait("AC", "P78-F05-suggested-values-from-investment-brokers-02")]
    public void PositionTotal_IsHeldOn_UntilAFullWithdrawalThatDiffersFromTheLastEntry(string date, bool expected)
    {
        var asset = BalanceHolding();
        asset.RecordTransaction(Deposit(new DateTime(2026, 10, 1), 10000m));
        asset.RecordTransaction(Withdrawal(new DateTime(2026, 11, 5), 13050m, balanceBefore: 13050m));
        asset.SetPrice(new DateOnly(2026, 11, 1), 12000m, isManual: true);

        ValuationRules.PositionTotal.IsHeldOn(asset, DateOnly.Parse(date, CultureInfo.InvariantCulture)).Should().Be(expected);
    }

    [Fact]
    public void PositionTotal_IsHeldOn_WithoutTransactions_OnceItHasABalanceEntry()
    {
        var asset = BalanceHolding();
        asset.SetPrice(new DateOnly(2026, 11, 1), 12000m, isManual: true);

        using (new AssertionScope())
        {
            ValuationRules.PositionTotal.IsHeldOn(asset, new DateOnly(2026, 10, 31)).Should().BeFalse();
            ValuationRules.PositionTotal.IsHeldOn(asset, new DateOnly(2026, 11, 1)).Should().BeTrue();
        }
    }

    [Fact]
    public void PositionTotal_ValueNow_ClosedHolding_IsZero()
    {
        var asset = BalanceHolding();
        asset.RecordTransaction(Deposit(new DateTime(2026, 10, 1), 10000m));
        asset.RecordTransaction(Withdrawal(new DateTime(2026, 11, 5), 13050m, balanceBefore: 13050m));
        var entry = AssetPriceSnapshot.Create(new DateOnly(2026, 11, 1), 12000m, ValuationMethod.ProviderValue, PriceSource.ProviderValuation, string.Empty, null, TestClock.Default, new DateOnly(2026, 11, 1));

        using (new AssertionScope())
        {
            ValuationRules.PositionTotal.ValueNow(asset, entry).Should().Be(0m);
            ValuationRules.PositionTotal.NetFlowsAfter(asset, entry).Should().BeNull();
        }
    }

    [Fact]
    public void NetFlowsAfter_PositionTotalSumsTheFlowsAfterTheEntry_PerUnitHasNone()
    {
        var asset = BalanceHolding();
        asset.RecordTransaction(Deposit(new DateTime(2026, 10, 1), 10000m));
        asset.RecordTransaction(Deposit(new DateTime(2026, 11, 5), 1500m));
        asset.RecordTransaction(Withdrawal(new DateTime(2026, 11, 8), 500m, balanceBefore: 13500m));
        var entry = AssetPriceSnapshot.Create(new DateOnly(2026, 11, 1), 12000m, ValuationMethod.ProviderValue, PriceSource.ProviderValuation, string.Empty, null, TestClock.Default, new DateOnly(2026, 11, 1));

        using (new AssertionScope())
        {
            ValuationRules.PositionTotal.NetFlowsAfter(asset, entry).Should().Be(1000m);
            ValuationRules.PositionTotal.ValueNow(asset, entry).Should().Be(13000m);
            ValuationRules.PerUnit.NetFlowsAfter(asset, entry).Should().BeNull();
        }
    }

    [Theory]
    [InlineData(35, MarketStatus.Current)]
    [InlineData(36, MarketStatus.Stale)]
    public void PositionTotal_StatusOn_StaleAfterThirtyFiveDays(int daysOld, MarketStatus expected)
    {
        var today = new DateOnly(2026, 9, 10);

        ValuationRules.PositionTotal.StatusOn(today.AddDays(-daysOld), today).Should().Be(expected);
    }

    [Theory]
    [InlineData(2026, 8, 28, 2026, 8, 31, MarketStatus.Current)]
    [InlineData(2026, 8, 28, 2026, 9, 1, MarketStatus.Stale)]
    public void PerUnit_StatusOn_UsesTheWeekdayRule(int priceYear, int priceMonth, int priceDay, int year, int month, int day, MarketStatus expected)
    {
        ValuationRules.PerUnit.StatusOn(new DateOnly(priceYear, priceMonth, priceDay), new DateOnly(year, month, day)).Should().Be(expected);
    }

    [Fact]
    public void ValueOfPortion_PerUnitMultipliesAndPositionTotalProRates()
    {
        var price = Snapshot(1000m);

        using (new AssertionScope())
        {
            ValuationRules.PerUnit.ValueOfPortion(3m, 4m, price).Should().Be(3000m);
            ValuationRules.PositionTotal.ValueOfPortion(3m, 4m, price).Should().Be(750m);
        }
    }

    [Theory]
    [InlineData(12000.55)]
    [InlineData(0)]
    public void PositionTotal_ValidateManualEntry_AcceptsUpToTwoDecimals(decimal balance)
    {
        FluentActions.Invoking(() => ValuationRules.PositionTotal.ValidateManualEntry(balance, null)).Should().NotThrow();
    }

    [Fact]
    public void PositionTotal_ValidateManualEntry_RefusesThreeDecimals()
    {
        FluentActions.Invoking(() => ValuationRules.PositionTotal.ValidateManualEntry(12000.555m, null))
            .Should().Throw<ArgumentException>().WithMessage("Enter a balance with up to 2 decimals.");
    }

    [Fact]
    public void PositionTotal_ValidateManualEntry_AllowsANoteOfOneHundredCharactersOnly()
    {
        using (new AssertionScope())
        {
            FluentActions.Invoking(() => ValuationRules.PositionTotal.ValidateManualEntry(1m, new string('a', 100))).Should().NotThrow();
            FluentActions.Invoking(() => ValuationRules.PositionTotal.ValidateManualEntry(1m, new string('a', 101)))
                .Should().Throw<ArgumentException>().WithMessage("Keep the note to 100 characters or fewer.");
        }
    }

    [Fact]
    public void PerUnit_ValidateManualEntry_LeavesPricesAsTheyAre()
    {
        FluentActions.Invoking(() => ValuationRules.PerUnit.ValidateManualEntry(12.34567m, new string('a', 300))).Should().NotThrow();
    }

    private static AssetPriceSnapshot Snapshot(decimal price) =>
        AssetPriceSnapshot.Create(TestClock.Today, price, ValuationMethod.MarketPrice, PriceSource.Unknown, string.Empty, null, TestClock.Default, TestClock.Today);
}
