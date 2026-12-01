using Financial.Investment.Domain.Entities;
using Financial.Investment.Domain.Exceptions;
using Financial.Investment.Domain.Rules;
using FluentAssertions;
using FluentAssertions.Execution;
using static Financial.TestUtilities.TestBalanceFlows;

namespace Financial.Investment.Domain.Tests;

[Trait("Category", "Unit")]
public class BalanceHoldingTransactionsTests
{
    private static readonly DateTime November1 = new(2026, 11, 1);
    private static readonly DateTime November5 = new(2026, 11, 5);
    private static readonly DateTime November8 = new(2026, 11, 8);

    [Theory]
    [Trait("AC", "P69-F02-deposits-and-withdrawals-14")]
    [InlineData(Transaction.TransactionType.Buy)]
    [InlineData(Transaction.TransactionType.Sell)]
    [InlineData(Transaction.TransactionType.CapitalCall)]
    public void RecordTransaction_ShareOrCashTypeOnBalanceHolding_Throws(Transaction.TransactionType type)
    {
        var asset = BalanceHolding();
        var quantity = TransactionTypeEffects.For(type).Quantity == QuantityEffect.None ? 0m : 1m;
        var transaction = Transaction.Create(November5, type, quantity, quantity, fees: 1m);

        var act = () => asset.RecordTransaction(transaction);

        using (new AssertionScope())
        {
            act.Should().Throw<InvestmentRuleViolationException>().WithMessage(Asset.TrackedByBalanceMessage);
            asset.Transactions.Should().BeEmpty();
        }
    }

    [Fact]
    public void RealisedGainGross_AddsBackTheIrWithheldOnWithdrawals()
    {
        var asset = BalanceHolding();
        asset.RecordTransaction(Deposit(November1, 10000m));
        asset.RecordTransaction(Withdrawal(November5, 3000m, balanceBefore: 12000m, withheld: 75m));

        using (new AssertionScope())
        {
            asset.RealisedGainLossSharesOnly.Should().Be(425m);
            asset.RealisedGainGross.Should().Be(500m);
            Asset.Create("BCIA11", "", "BVMF", "BCIA11").RealisedGainGross.Should().BeNull();
        }
    }

    [Fact]
    public void RecordTransaction_DepositOnQuantityHolding_Throws()
    {
        var asset = Asset.Create("BCIA11", "", "BVMF", "BCIA11");

        var act = () => asset.RecordTransaction(Deposit(November1, 100m));

        using (new AssertionScope())
        {
            act.Should().Throw<InvestmentRuleViolationException>().WithMessage(Asset.TrackedByQuantityMessage);
            asset.Transactions.Should().BeEmpty();
        }
    }

    [Fact]
    public void AddCredit_OnBalanceHolding_Throws()
    {
        var asset = BalanceHolding();

        var act = () => asset.AddCredit(Credit.CreateWithId(Guid.NewGuid(), November1, Credit.CreditType.Dividend, 10m), TestClock.Default);

        using (new AssertionScope())
        {
            act.Should().Throw<InvestmentRuleViolationException>().WithMessage(Asset.TrackedByBalanceMessage);
            asset.Credits.Should().BeEmpty();
        }
    }

    [Fact]
    public void RecordCorporateAction_OnBalanceHolding_Throws()
    {
        var asset = BalanceHolding();

        var act = () => asset.RecordCorporateAction(CorporateAction.CreateSplit(November1, 2m), TestClock.Default);

        using (new AssertionScope())
        {
            act.Should().Throw<InvestmentRuleViolationException>().WithMessage(Asset.TrackedByBalanceMessage);
            asset.CorporateActions.Should().BeEmpty();
        }
    }

    [Fact]
    public void RecordTransaction_WithdrawalBeforeAnyDeposit_ThrowsSubjectMessage()
    {
        var asset = BalanceHolding();
        asset.RecordTransaction(Deposit(November8, 1000m));

        var act = () => asset.RecordTransaction(Withdrawal(November5, 100m, balanceBefore: 100m));

        using (new AssertionScope())
        {
            act.Should().Throw<InvestmentRuleViolationException>().WithMessage("There's no deposit on or before 05/11/2026 to withdraw from.");
            asset.Transactions.Should().ContainSingle();
        }
    }

    [Fact]
    [Trait("AC", "P69-F02-deposits-and-withdrawals-13")]
    public void RetractTransaction_OnlyDepositBeforeAWithdrawal_ThrowsNamingTheWithdrawal()
    {
        var asset = BalanceHolding();
        var deposit = Deposit(November1, 1000m);
        asset.RecordTransaction(deposit);
        asset.RecordTransaction(Withdrawal(November5, 100m, balanceBefore: 1000m));

        var act = () => asset.RetractTransaction(deposit.Id);

        using (new AssertionScope())
        {
            act.Should().Throw<InvestmentRuleViolationException>()
                .WithMessage("The withdrawal on 05/11/2026 would have no deposit before it. Adjust that withdrawal first.");
            asset.Transactions.Should().Contain(deposit);
            asset.RealisedGains.Should().ContainSingle(r => r.Status == RealisedGainStatus.Active);
        }
    }

    [Fact]
    public void ReviseTransaction_DepositMovedAfterTheWithdrawal_ThrowsNamingTheWithdrawal()
    {
        var asset = BalanceHolding();
        var deposit = Deposit(November1, 1000m);
        asset.RecordTransaction(deposit);
        asset.RecordTransaction(Withdrawal(November5, 100m, balanceBefore: 1000m));
        var moved = Transaction.CreateWithId(deposit.Id, November8, Transaction.TransactionType.Deposit, 0m, 0m, 0m, amount: 1000m);

        var act = () => asset.ReviseTransaction(moved);

        using (new AssertionScope())
        {
            act.Should().Throw<InvestmentRuleViolationException>().WithMessage("The withdrawal on 05/11/2026*");
            asset.Transactions.Should().Contain(deposit);
        }
    }

    [Fact]
    public void RecordTransaction_Withdrawal_RecordsItsProportionalRealisedGain()
    {
        var asset = BalanceHolding();
        asset.RecordTransaction(Deposit(November1, 10000m));
        var withdrawal = Withdrawal(November5, 3000m, balanceBefore: 12000m, withheld: 75m);

        asset.RecordTransaction(withdrawal);

        var record = asset.RealisedGains.Should().ContainSingle().Subject;
        using (new AssertionScope())
        {
            record.TransactionId.Should().Be(withdrawal.Id);
            record.CostBasis.Should().Be(2500m);
            record.GainLoss.Should().Be(425m);
            asset.RealisedGainLossSharesOnly.Should().Be(425m);
            asset.RemainingInvested.Should().Be(7500m);
        }
    }

    [Fact]
    [Trait("AC", "P69-F02-deposits-and-withdrawals-11")]
    public void RecordTransaction_BackdatedDeposit_RecalculatesLaterWithdrawals()
    {
        var asset = BalanceHolding();
        asset.RecordTransaction(Deposit(November1, 10000m));
        var withdrawal = Withdrawal(November8, 3000m, balanceBefore: 12000m);
        asset.RecordTransaction(withdrawal);
        var original = asset.RealisedGains.Single();

        asset.RecordTransaction(Deposit(November5, 2000m));

        var active = asset.RealisedGains.Single(r => r.Status == RealisedGainStatus.Active);
        using (new AssertionScope())
        {
            original.Status.Should().Be(RealisedGainStatus.Superseded);
            active.TransactionId.Should().Be(withdrawal.Id);
            active.CostBasis.Should().Be(3000m);
            active.GainLoss.Should().Be(0m);
            asset.RemainingInvested.Should().Be(9000m);
        }
    }

    [Fact]
    [Trait("AC", "P69-F02-deposits-and-withdrawals-06")]
    public void PositionType_FullWithdrawal_IsFlat_LaterDeposit_IsLong()
    {
        var asset = BalanceHolding();
        asset.RecordTransaction(Deposit(November1, 1000m));
        asset.RecordTransaction(Withdrawal(November5, 1200m, balanceBefore: 1200m));
        var afterFullWithdrawal = asset.PositionType;

        asset.RecordTransaction(Deposit(November8, 500m));

        using (new AssertionScope())
        {
            afterFullWithdrawal.Should().Be(PositionType.Flat);
            asset.PositionType.Should().Be(PositionType.Long);
            asset.RemainingInvested.Should().Be(500m);
        }
    }

    [Fact]
    public void RemainingInvested_QuantityHolding_IsNull()
    {
        Asset.Create("BCIA11", "", "BVMF", "BCIA11").RemainingInvested.Should().BeNull();
    }

    [Fact]
    public void RecordTransaction_WithdrawalWithTaxRules_IsClassifiedWithNoRule()
    {
        var investments = Investments.Create();
        investments.CreateTaxRule(Jurisdiction.BR, EventCategory.CapitalGain, "BR capital gains", "desc", new DateOnly(2026, 1, 1), null);
        var asset = BalanceHolding();
        asset.RecordTransaction(Deposit(November1, 1000m), investments: investments);

        asset.RecordTransaction(Withdrawal(November5, 500m, balanceBefore: 1000m), investments: investments);

        var classification = asset.TaxClassifications.Should().ContainSingle().Subject;
        using (new AssertionScope())
        {
            classification.CalculationStatus.Should().Be(CalculationStatus.Incomplete);
            classification.TaxRuleId.Should().BeNull();
        }
    }

    [Fact]
    public void SetCostBasisMethod_ProportionalCost_Throws()
    {
        var broker = Broker.Create("XPI", "BRL");

        var act = () => broker.SetCostBasisMethod(CostBasisMethod.ProportionalCost);

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage(Broker.ProportionalCostNotSelectableMessage + "*");
            broker.CostBasisMethod.Should().Be(CostBasisMethod.AverageCost);
        }
    }
}
