using System.Globalization;
using Financial.Investment.Domain.Entities;
using Financial.Investment.Domain.Exceptions;
using Financial.Investment.Domain.ValueObjects;
using FluentAssertions;
using FluentAssertions.Execution;
using static Financial.TestUtilities.TestBalanceFlows;

namespace Financial.Investment.Domain.Tests;

[Trait("Category", "Unit")]
public class WithdrawalPreviewTests
{
    private static readonly DateTime October20 = new(2026, 10, 20);
    private static readonly DateOnly November1 = new(2026, 11, 1);
    private static readonly DateTime November3 = new(2026, 11, 3);
    private static readonly DateTime November5 = new(2026, 11, 5);
    private static readonly DateOnly Today = new(2026, 11, 30);

    [Fact]
    public void PreviewWithdrawal_QuantityHolding_Throws()
    {
        var asset = Asset.Create("BCIA11", "", "BVMF", "BCIA11");

        var act = () => asset.PreviewWithdrawal(November5, null, 100m, 0m, 1000m, Today);

        act.Should().Throw<InvestmentRuleViolationException>().WithMessage(Asset.TrackedByQuantityMessage);
    }

    [Fact]
    public void PreviewWithdrawal_NoEntryOnOrBeforeTheDate_ReturnsNullBalanceAndFigures()
    {
        var asset = BalanceHolding();
        asset.RecordTransaction(Deposit(October20, 10000m));
        AddEntry(asset, new DateOnly(2026, 11, 10), 12000m);

        var preview = asset.PreviewWithdrawal(November5, null, 3000m, 0m, null, Today);

        preview.Should().Be(new WithdrawalPreview(null, null, null, null, null));
    }

    [Fact]
    public void PreviewWithdrawal_BalanceOnDate_IsTheEntryPlusTheDepositsSince()
    {
        var asset = BalanceHolding();
        asset.RecordTransaction(Deposit(October20, 10000m));
        AddEntry(asset, November1, 12000m);
        asset.RecordTransaction(Deposit(November3, 1000m));

        var preview = asset.PreviewWithdrawal(November5, null, null, null, null, Today);

        using (new AssertionScope())
        {
            preview.BalanceOnDate.Should().Be(13000m);
            preview.BalanceEntryDate.Should().Be(November1);
        }
    }

    [Fact]
    public void PreviewWithdrawal_ValidInputs_ReturnsCostRemovedAndGrossAndNetGain()
    {
        var asset = HoldingWithTenThousandInvestedAndTwelveThousandBalance();

        var preview = asset.PreviewWithdrawal(November5, null, 3000m, 75m, 12000m, Today);

        preview.Should().Be(new WithdrawalPreview(12000m, November1, 2500m, 500m, 425m));
    }

    [Fact]
    public void PreviewWithdrawal_NoBalanceBeforeTyped_UsesTheBalanceOnTheDate()
    {
        var asset = HoldingWithTenThousandInvestedAndTwelveThousandBalance();

        var preview = asset.PreviewWithdrawal(November5, null, 3000m, null, null, Today);

        preview.Should().Be(new WithdrawalPreview(12000m, November1, 2500m, 500m, 500m));
    }

    [Fact]
    public void PreviewWithdrawal_EditedWithdrawal_ExcludesItsOwnFlowAndKeepsItsPlaceAmongSameDateWithdrawals()
    {
        var asset = HoldingWithTenThousandInvestedAndTwelveThousandBalance();
        var first = Withdrawal(November5, 3000m, 12000m);
        asset.RecordTransaction(first);
        asset.RecordTransaction(Withdrawal(November5, 1800m, 9000m));

        var preview = asset.PreviewWithdrawal(November5, first.Id, 6000m, 0m, 12000m, Today);

        using (new AssertionScope())
        {
            preview.BalanceOnDate.Should().Be(10200m);
            preview.CostRemoved.Should().Be(5000m);
            asset.Transactions.Should().HaveCount(3);
            asset.Transactions.Single(t => t.Id == first.Id).Amount.Should().Be(3000m);
        }
    }

    [Fact]
    public void PreviewWithdrawal_NewSameDateWithdrawal_ComesAfterTheExistingOnes()
    {
        var asset = HoldingWithTenThousandInvestedAndTwelveThousandBalance();
        asset.RecordTransaction(Withdrawal(November5, 3000m, 12000m));
        asset.RecordTransaction(Withdrawal(November5, 1800m, 9000m));

        var preview = asset.PreviewWithdrawal(November5, null, 1000m, 0m, 7200m, Today);

        preview.CostRemoved.Should().Be(833.33m);
    }

    [Theory]
    [InlineData(null, "0", "12000")]
    [InlineData("0", "0", "12000")]
    [InlineData("3000.001", "0", "12000")]
    [InlineData("3000", "0", "2999.99")]
    [InlineData("3000", "3000", "12000")]
    [InlineData("3000", "-1", "12000")]
    public void PreviewWithdrawal_InvalidInputs_ReturnsNullFigures(string? amount, string withheld, string balanceBefore)
    {
        var asset = HoldingWithTenThousandInvestedAndTwelveThousandBalance();

        var preview = asset.PreviewWithdrawal(November5, null, amount is null ? null : Money(amount), Money(withheld), Money(balanceBefore), Today);

        preview.Should().Be(new WithdrawalPreview(12000m, November1, null, null, null));
    }

    [Fact]
    public void PreviewWithdrawal_FutureDate_ReturnsNullFigures()
    {
        var asset = HoldingWithTenThousandInvestedAndTwelveThousandBalance();

        var preview = asset.PreviewWithdrawal(Today.AddDays(1).ToDateTime(TimeOnly.MinValue), null, 3000m, 0m, 12000m, Today);

        preview.CostRemoved.Should().BeNull();
    }

    [Fact]
    public void PreviewWithdrawal_NoDepositOnOrBeforeTheDate_ReturnsNullFigures()
    {
        var asset = BalanceHolding();
        asset.RecordTransaction(Deposit(November3, 10000m));
        AddEntry(asset, November1, 12000m);

        var preview = asset.PreviewWithdrawal(new DateTime(2026, 11, 2), null, 3000m, 0m, 12000m, Today);

        preview.Should().Be(new WithdrawalPreview(12000m, November1, null, null, null));
    }

    private static Asset HoldingWithTenThousandInvestedAndTwelveThousandBalance()
    {
        var asset = BalanceHolding();
        asset.RecordTransaction(Deposit(October20, 10000m));
        AddEntry(asset, November1, 12000m);
        return asset;
    }

    private static decimal Money(string value) => decimal.Parse(value, CultureInfo.InvariantCulture);

    private static void AddEntry(Asset asset, DateOnly date, decimal balance) =>
        asset.SetPrice(date, balance, PriceSource.ProviderValuation, "BRL", null, TestClock.Default, Today);
}
