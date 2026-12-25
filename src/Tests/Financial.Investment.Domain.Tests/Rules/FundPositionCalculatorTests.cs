using Financial.Investment.Domain.Entities;
using Financial.Investment.Domain.Rules;
using FluentAssertions;
using static Financial.Investment.Domain.Entities.Transaction;

namespace Financial.Investment.Domain.Tests.Rules;

[Trait("Category", "Unit")]
public class FundPositionCalculatorTests
{
    private static readonly DateOnly YearEnd = new(2025, 12, 31);

    [Fact]
    public void On_PurchaseWithFees_LeavesTheFeesOut()
    {
        var position = FundPositionCalculator.On([Buy(2024, 3, 6, 365m, 10.26m, fees: 1.11m)], YearEnd);

        position.Should().Be(new FundPosition(365m, 10.26m, 3744.90m));
    }

    [Fact]
    public void On_TwoPurchases_WeightsTheAverage()
    {
        var position = FundPositionCalculator.On([OpeningBuy(), Buy(2025, 2, 10, 30m, 120m)], YearEnd);

        position.Should().Be(new FundPosition(40m, 115m, 4600m));
    }

    [Fact]
    public void On_PartialSale_KeepsTheAverage()
    {
        var position = FundPositionCalculator.On([OpeningBuy(), Sell(2025, 5, 10, 4m, fees: 2m)], YearEnd);

        position.Should().Be(new FundPosition(6m, 100m, 600m));
    }

    [Fact]
    public void On_FullSale_ReturnsZeros()
    {
        var position = FundPositionCalculator.On([OpeningBuy(), Sell(2025, 5, 10, 10m)], YearEnd);

        position.Should().Be(FundPosition.Empty);
    }

    [Fact]
    public void On_BuyAfterAFullSale_StartsANewAverage()
    {
        var position = FundPositionCalculator.On([OpeningBuy(), Sell(2024, 6, 10, 10m), Buy(2025, 3, 10, 5m, 80m)], YearEnd);

        position.Should().Be(new FundPosition(5m, 80m, 400m));
    }

    [Fact]
    public void On_SaleLargerThanTheHolding_ResetsAndALaterPurchaseStartsAfresh()
    {
        Transaction[] oversold = [OpeningBuy(), Sell(2024, 6, 10, 12m)];

        var afterOversell = FundPositionCalculator.On(oversold, YearEnd);
        var afterRebuy = FundPositionCalculator.On([.. oversold, Buy(2025, 3, 10, 5m, 80m)], YearEnd);

        afterOversell.Should().Be(FundPosition.Empty);
        afterRebuy.Should().Be(new FundPosition(5m, 80m, 400m));
    }

    [Fact]
    public void On_TransactionsAfterTheDate_AreIgnored()
    {
        var position = FundPositionCalculator.On([Buy(2025, 12, 31, 10m, 100m), Sell(2026, 1, 2, 10m)], YearEnd);

        position.Should().Be(new FundPosition(10m, 100m, 1000m));
    }

    [Fact]
    public void On_SameDayBuyAndSell_AppliesTheBuyFirst()
    {
        var position = FundPositionCalculator.On([Sell(2025, 4, 1, 4m), Buy(2025, 4, 1, 10m, 100m)], YearEnd);

        position.Should().Be(new FundPosition(6m, 100m, 600m));
    }

    [Theory]
    [InlineData(TransactionType.TransferOut)]
    [InlineData(TransactionType.Redemption)]
    public void On_OtherDecreases_ReduceTheQuantityAndKeepTheAverage(TransactionType type)
    {
        var position = FundPositionCalculator.On([OpeningBuy(), Trade(new DateTime(2025, 5, 10), type, 4m, 50m)], YearEnd);

        position.Should().Be(new FundPosition(6m, 100m, 600m));
    }

    [Theory]
    [InlineData(TransactionType.Fee)]
    [InlineData(TransactionType.ReturnOfCapital)]
    public void On_TypesWithoutQuantity_ChangeNothing(TransactionType type)
    {
        var position = FundPositionCalculator.On([OpeningBuy(), Trade(new DateTime(2025, 5, 10), type, 0m, 0m, fees: 5m)], YearEnd);

        position.Should().Be(new FundPosition(10m, 100m, 1000m));
    }

    [Fact]
    public void On_TransferIn_CountsAsAPurchaseAtItsUnitPrice()
    {
        var position = FundPositionCalculator.On(
            [OpeningBuy(), Trade(new DateTime(2025, 5, 10), TransactionType.TransferIn, 10m, 80m)], YearEnd);

        position.Should().Be(new FundPosition(20m, 90m, 1800m));
    }

    [Fact]
    public void On_ValueAtHalfACent_RoundsAwayFromZero()
    {
        var position = FundPositionCalculator.On([Buy(2025, 1, 10, 1m, 10.125m)], YearEnd);

        position.SituationValue.Should().Be(10.13m);
    }

    private static Transaction OpeningBuy() => Buy(2024, 1, 10, 10m, 100m);

    private static Transaction Buy(int year, int month, int day, decimal quantity, decimal unitPrice, decimal fees = 0m) =>
        Trade(new DateTime(year, month, day), TransactionType.Buy, quantity, unitPrice, fees);

    private static Transaction Sell(int year, int month, int day, decimal quantity, decimal fees = 0m) =>
        Trade(new DateTime(year, month, day), TransactionType.Sell, quantity, 130m, fees);

    private static Transaction Trade(DateTime date, TransactionType type, decimal quantity, decimal unitPrice, decimal fees = 0m) =>
        Create(date, type, quantity, unitPrice, fees);
}
