using Financial.Investment.Domain.Entities;
using Financial.Investment.Domain.Exceptions;
using Financial.Investment.Domain.Rules;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.Investment.Domain.Tests;

[Trait("Category", "Unit")]
public class AssetBalanceConversionTests
{
    private static readonly DateOnly Today = new(2026, 11, 10);
    private static readonly TimeZoneInfo London = TimeZoneInfo.FindSystemTimeZoneById("Europe/London");
    private static readonly DateTimeOffset RetrievedAt = new(2026, 9, 30, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ConvertToBalanceTracking_ReplacesBuysAndPricesAndSwitchesMode()
    {
        var asset = Workaround();
        var buyIds = asset.Transactions.Select(t => t.Id).ToList();

        asset.ConvertToBalanceTracking(null, Today, London);

        using (new AssertionScope())
        {
            asset.IsTrackedByBalance.Should().BeTrue();
            asset.ValuationMethod.Should().Be(ValuationMethod.ProviderValue);
            asset.Transactions.Select(t => (t.Id, t.Type, t.Amount, t.Fees)).Should().Equal(
                (buyIds[0], Transaction.TransactionType.Deposit, (decimal?)1000m, 0m),
                (buyIds[1], Transaction.TransactionType.Deposit, (decimal?)1000m, 5m));
            asset.PriceSnapshots.Select(p => (p.Date, p.Price, p.Source, p.RetrievedAt, p.SourceReference)).Should().Equal(
                (new DateOnly(2026, 9, 30), 2100m, PriceSource.ProviderValuation, RetrievedAt, "migrated: unit value 1050 × 2 units"));
            asset.RemainingInvested.Should().Be(2005m);
        }
    }

    [Fact]
    public void ConvertToBalanceTracking_Blocked_ThrowsAndChangesNothing()
    {
        var asset = Workaround();
        asset.AddTransaction(Transaction.Create(new DateTime(2026, 10, 1), Transaction.TransactionType.Sell, 1m, 1100m, 0m));

        var act = () => asset.ConvertToBalanceTracking(null, Today, London);

        act.Should().Throw<InvestmentRuleViolationException>().WithMessage("1 sell");
        ShouldBeUnchanged(asset, transactionCount: 3);
    }

    [Fact]
    public void ConvertToBalanceTracking_AlreadyBalance_Throws()
    {
        var asset = TestBalanceFlows.BalanceHolding();

        var act = () => asset.ConvertToBalanceTracking(null, Today, London);

        act.Should().Throw<InvestmentRuleViolationException>().WithMessage(Asset.AlreadyTrackedByBalanceMessage);
    }

    [Fact]
    public void ConvertToBalanceTracking_UnresolvedFlags_ThrowsAndChangesNothing()
    {
        var asset = Workaround();
        asset.SetPrice(new DateOnly(2026, 8, 15), 1000m, PriceSource.Manual, "BRL", null, new DateTimeOffset(2026, 9, 5, 12, 0, 0, TimeSpan.Zero), Today);

        var act = () => asset.ConvertToBalanceTracking(null, Today, London);

        act.Should().Throw<InvestmentRuleViolationException>().WithMessage(Asset.UnresolvedQuantityBasisMessage);
        ShouldBeUnchanged(asset, transactionCount: 2, snapshotCount: 2);
    }

    [Fact]
    public void ConvertToBalanceTracking_InvalidRow_ChangesNothing()
    {
        var asset = Workaround();

        var act = () => asset.ConvertToBalanceTracking(null, new DateOnly(2026, 8, 15), London);

        act.Should().Throw<ArgumentException>();
        ShouldBeUnchanged(asset, transactionCount: 2);
    }

    private static Asset Workaround()
    {
        var asset = Asset.Create("GRAO", "", "BVMF", "GRAO");
        asset.AddTransaction(Transaction.Create(new DateTime(2026, 8, 1), Transaction.TransactionType.Buy, 1m, 1000m, 0m));
        asset.AddTransaction(Transaction.Create(new DateTime(2026, 9, 1), Transaction.TransactionType.Buy, 1m, 1000m, 5m));
        asset.SetPrice(new DateOnly(2026, 9, 30), 1050m, PriceSource.Manual, "BRL", null, RetrievedAt, Today);
        return asset;
    }

    private static void ShouldBeUnchanged(Asset asset, int transactionCount, int snapshotCount = 1)
    {
        using (new AssertionScope())
        {
            asset.IsTrackedByBalance.Should().BeFalse();
            asset.Transactions.Should().HaveCount(transactionCount).And.NotContain(t => t.Type == Transaction.TransactionType.Deposit);
            asset.PriceSnapshots.Should().HaveCount(snapshotCount).And.OnlyContain(p => p.Source == PriceSource.Manual);
        }
    }
}
