using Financial.Investment.Domain.Entities;
using Financial.Investment.Domain.Rules;
using FluentAssertions;
using static Financial.TestUtilities.TestBalanceFlows;

namespace Financial.Investment.Domain.Tests;

[Trait("Category", "Unit")]
public class AssetTotalsCalculatorTests
{
    [Fact]
    public void CalculateTotals_WithNoTransactionsOrCredits_ReturnsAllZero()
    {
        var asset = Asset.Create("Asset A", "ISIN123", "NYSE", "AAA");

        var (totalBought, totalSold, totalCredits) = AssetTotalsCalculator.CalculateTotals(asset);

        totalBought.Should().Be(0m);
        totalSold.Should().Be(0m);
        totalCredits.Should().Be(0m);
    }

    [Fact]
    public void CalculateTotals_BalanceHolding_DepositsWithFeesAreBoughtAndWithdrawalsAreSoldGross()
    {
        var asset = BalanceHolding();
        asset.RecordTransaction(Deposit(new DateTime(2026, 10, 1), 10000m));
        asset.RecordTransaction(Deposit(new DateTime(2026, 10, 15), 1000m, fees: 5m));
        asset.RecordTransaction(Withdrawal(new DateTime(2026, 11, 5), 3000m, balanceBefore: 12000m, withheld: 75m));

        var (totalBought, totalSold, totalCredits) = AssetTotalsCalculator.CalculateTotals(asset);

        totalBought.Should().Be(11005m);
        totalSold.Should().Be(3000m);
        totalCredits.Should().Be(0m);
    }

    [Fact]
    public void CalculateTotals_SumsBuyTransactionsIntoTotalBought()
    {
        var asset = Asset.Create("Asset A", "ISIN123", "NYSE", "AAA");
        asset.AddTransaction(Transaction.Create(new DateTime(2024, 1, 1), Transaction.TransactionType.Buy, 10m, 5m, 0m));
        asset.AddTransaction(Transaction.Create(new DateTime(2024, 2, 1), Transaction.TransactionType.Buy, 4m, 10m, 0m));

        var (totalBought, totalSold, _) = AssetTotalsCalculator.CalculateTotals(asset);

        totalBought.Should().Be(90m);
        totalSold.Should().Be(0m);
    }

    [Fact]
    public void CalculateTotals_SumsSellTransactionsIntoTotalSold()
    {
        var asset = Asset.Create("Asset A", "ISIN123", "NYSE", "AAA");
        asset.AddTransaction(Transaction.Create(new DateTime(2024, 1, 1), Transaction.TransactionType.Buy, 10m, 5m, 0m));
        asset.AddTransaction(Transaction.Create(new DateTime(2024, 2, 1), Transaction.TransactionType.Sell, 3m, 8m, 0m));

        var (totalBought, totalSold, _) = AssetTotalsCalculator.CalculateTotals(asset);

        totalBought.Should().Be(50m);
        totalSold.Should().Be(24m);
    }

    [Fact]
    public void CalculateTotals_SumsCreditsRegardlessOfType()
    {
        var asset = Asset.Create("Asset A", "ISIN123", "NYSE", "AAA");
        asset.AddCredit(Credit.Create(new DateTime(2024, 1, 1), Credit.CreditType.Dividend, 12.5m));
        asset.AddCredit(Credit.Create(new DateTime(2024, 2, 1), Credit.CreditType.SecuritiesLendingIncome, 7.5m));

        var (_, _, totalCredits) = AssetTotalsCalculator.CalculateTotals(asset);

        totalCredits.Should().Be(20m);
    }

    [Fact]
    public void CalculateTotals_UsesEachTransactionsTotalPrice_NotQuantityTimesUnitPrice()
    {
        var asset = Asset.Create("Asset A", "ISIN123", "NYSE", "AAA");
        asset.AddTransaction(Transaction.Create(new DateTime(2024, 1, 1), Transaction.TransactionType.Buy, 10m, 5m, 1.5m));

        var (totalBought, _, _) = AssetTotalsCalculator.CalculateTotals(asset);

        totalBought.Should().Be(51.5m);
    }

    [Fact]
    public void CalculateTotals_RedemptionCountsAsSold()
    {
        var asset = Asset.Create("Asset A", "ISIN123", "NYSE", "AAA");
        asset.AddTransaction(Transaction.Create(new DateTime(2024, 1, 1), Transaction.TransactionType.Buy, 10m, 5m, 0m));
        asset.AddTransaction(Transaction.Create(new DateTime(2024, 2, 1), Transaction.TransactionType.Redemption, 10m, 6m, 0m));

        var (totalBought, totalSold, _) = AssetTotalsCalculator.CalculateTotals(asset);

        totalBought.Should().Be(50m);
        totalSold.Should().Be(60m);
    }

    [Theory]
    [InlineData(Transaction.TransactionType.Fee)]
    [InlineData(Transaction.TransactionType.CapitalCall)]
    public void CalculateTotals_OutflowNoQuantityEffectType_CountsAsBought(Transaction.TransactionType type)
    {
        var asset = Asset.Create("Asset A", "ISIN123", "NYSE", "AAA");
        asset.AddTransaction(Transaction.Create(new DateTime(2024, 1, 1), type, 0m, 0m, fees: 15m));

        var (totalBought, totalSold, _) = AssetTotalsCalculator.CalculateTotals(asset);

        totalBought.Should().Be(15m);
        totalSold.Should().Be(0m);
    }

    [Fact]
    public void CalculateTotals_ReturnOfCapital_CountsAsSold()
    {
        var asset = Asset.Create("Asset A", "ISIN123", "NYSE", "AAA");
        asset.AddTransaction(Transaction.Create(new DateTime(2024, 1, 1), Transaction.TransactionType.ReturnOfCapital, 0m, 0m, fees: 5m));

        var (totalBought, totalSold, _) = AssetTotalsCalculator.CalculateTotals(asset);

        totalBought.Should().Be(0m);
        totalSold.Should().Be(-5m, "the fee is still a cash outflow even on an inflow-typed event");
    }

    [Theory]
    [InlineData(Transaction.TransactionType.TransferIn)]
    [InlineData(Transaction.TransactionType.TransferOut)]
    public void CalculateTotals_NoCashEffectType_ContributesToNeitherBucket(Transaction.TransactionType type)
    {
        var asset = Asset.Create("Asset A", "ISIN123", "NYSE", "AAA");
        asset.AddTransaction(Transaction.Create(new DateTime(2024, 1, 1), Transaction.TransactionType.Buy, 10m, 5m, 0m));
        asset.AddTransaction(Transaction.Create(new DateTime(2024, 2, 1), type, 3m, 5m, 0m));

        var (totalBought, totalSold, _) = AssetTotalsCalculator.CalculateTotals(asset);

        totalBought.Should().Be(50m, "a Transfer's own principal is not money bought or sold");
        totalSold.Should().Be(0m);
    }

    [Theory]
    [InlineData(Transaction.TransactionType.Buy, -40, 40, 0)]
    [InlineData(Transaction.TransactionType.CapitalCall, -12.5, 12.5, 0)]
    [InlineData(Transaction.TransactionType.Sell, 30, 0, 30)]
    [InlineData(Transaction.TransactionType.ReturnOfCapital, -5, 0, -5)]
    [InlineData(Transaction.TransactionType.TransferIn, -2, 0, 0)]
    public void ClassifyNetCash_BucketsTheGivenAmountByCashEffect(
        Transaction.TransactionType type, double netCash, double expectedBought, double expectedSold)
    {
        var (bought, sold) = AssetTotalsCalculator.ClassifyNetCash(type, (decimal)netCash);

        bought.Should().Be((decimal)expectedBought);
        sold.Should().Be((decimal)expectedSold);
    }
}
