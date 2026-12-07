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
        var position = FundPositionCalculator.On([Trade(2024, 3, 6, TransactionType.Buy, 365m, 10.26m, fees: 1.11m)], YearEnd);

        position.Should().Be(new FundPosition(365m, 10.26m, 3744.90m));
    }

    [Fact]
    public void On_TwoPurchases_WeightsTheAverage()
    {
        var position = FundPositionCalculator.On(
            [Trade(2024, 1, 10, TransactionType.Buy, 10m, 100m), Trade(2025, 2, 10, TransactionType.Buy, 30m, 120m)], YearEnd);

        position.Should().Be(new FundPosition(40m, 115m, 4600m));
    }

    [Fact]
    public void On_PartialSale_KeepsTheAverage()
    {
        var position = FundPositionCalculator.On(
            [Trade(2024, 1, 10, TransactionType.Buy, 10m, 100m), Trade(2025, 5, 10, TransactionType.Sell, 4m, 130m, fees: 2m)], YearEnd);

        position.Should().Be(new FundPosition(6m, 100m, 600m));
    }

    [Fact]
    public void On_FullSale_ReturnsZeros()
    {
        var position = FundPositionCalculator.On(
            [Trade(2024, 1, 10, TransactionType.Buy, 10m, 100m), Trade(2025, 5, 10, TransactionType.Sell, 10m, 130m)], YearEnd);

        position.Should().Be(FundPosition.Empty);
    }

    [Fact]
    public void On_BuyAfterAFullSale_StartsANewAverage()
    {
        var position = FundPositionCalculator.On(
            [
                Trade(2024, 1, 10, TransactionType.Buy, 10m, 100m),
                Trade(2024, 6, 10, TransactionType.Sell, 10m, 130m),
                Trade(2025, 3, 10, TransactionType.Buy, 5m, 80m),
            ],
            YearEnd);

        position.Should().Be(new FundPosition(5m, 80m, 400m));
    }

    [Fact]
    public void On_SaleLargerThanTheHolding_ResetsAndALaterPurchaseStartsAfresh()
    {
        var oversold = FundPositionCalculator.On(
            [Trade(2024, 1, 10, TransactionType.Buy, 10m, 100m), Trade(2024, 6, 10, TransactionType.Sell, 12m, 130m)], YearEnd);
        var rebought = FundPositionCalculator.On(
            [
                Trade(2024, 1, 10, TransactionType.Buy, 10m, 100m),
                Trade(2024, 6, 10, TransactionType.Sell, 12m, 130m),
                Trade(2025, 3, 10, TransactionType.Buy, 5m, 80m),
            ],
            YearEnd);

        oversold.Should().Be(FundPosition.Empty);
        rebought.Should().Be(new FundPosition(5m, 80m, 400m));
    }

    [Fact]
    public void On_TransactionsAfterTheDate_AreIgnored()
    {
        var position = FundPositionCalculator.On(
            [Trade(2025, 12, 31, TransactionType.Buy, 10m, 100m), Trade(2026, 1, 2, TransactionType.Sell, 10m, 130m)], YearEnd);

        position.Should().Be(new FundPosition(10m, 100m, 1000m));
    }

    [Fact]
    public void On_SameDayBuyAndSell_AppliesTheBuyFirst()
    {
        var position = FundPositionCalculator.On(
            [Trade(2025, 4, 1, TransactionType.Sell, 4m, 130m), Trade(2025, 4, 1, TransactionType.Buy, 10m, 100m)], YearEnd);

        position.Should().Be(new FundPosition(6m, 100m, 600m));
    }

    [Theory]
    [InlineData(TransactionType.TransferOut)]
    [InlineData(TransactionType.Redemption)]
    public void On_OtherDecreases_ReduceTheQuantityAndKeepTheAverage(TransactionType type)
    {
        var position = FundPositionCalculator.On(
            [Trade(2024, 1, 10, TransactionType.Buy, 10m, 100m), Trade(2025, 5, 10, type, 4m, 50m)], YearEnd);

        position.Should().Be(new FundPosition(6m, 100m, 600m));
    }

    [Theory]
    [InlineData(TransactionType.Fee)]
    [InlineData(TransactionType.ReturnOfCapital)]
    public void On_TypesWithoutQuantity_ChangeNothing(TransactionType type)
    {
        var position = FundPositionCalculator.On(
            [Trade(2024, 1, 10, TransactionType.Buy, 10m, 100m), Trade(2025, 5, 10, type, 0m, 0m, fees: 5m)], YearEnd);

        position.Should().Be(new FundPosition(10m, 100m, 1000m));
    }

    [Fact]
    public void On_TransferIn_CountsAsAPurchaseAtItsUnitPrice()
    {
        var position = FundPositionCalculator.On(
            [Trade(2024, 1, 10, TransactionType.Buy, 10m, 100m), Trade(2025, 5, 10, TransactionType.TransferIn, 10m, 80m)], YearEnd);

        position.Should().Be(new FundPosition(20m, 90m, 1800m));
    }

    [Fact]
    public void On_ValueAtHalfACent_RoundsAwayFromZero()
    {
        var position = FundPositionCalculator.On([Trade(2025, 1, 10, TransactionType.Buy, 1m, 10.125m)], YearEnd);

        position.SituationValue.Should().Be(10.13m);
    }

    private static Transaction Trade(int year, int month, int day, TransactionType type, decimal quantity, decimal unitPrice, decimal fees = 0m) =>
        Create(new DateTime(year, month, day), type, quantity, unitPrice, fees);
}
