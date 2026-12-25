using Financial.Investment.Domain.Entities;
using Financial.Investment.Domain.Rules;
using FluentAssertions;
using FluentAssertions.Execution;
using static Financial.TestUtilities.TestBalanceFlows;

namespace Financial.Investment.Domain.Tests.Rules;

[Trait("Category", "Unit")]
public class ProportionalCostCalculatorTests
{
    private static readonly DateTime November1 = new(2026, 11, 1);
    private static readonly DateTime November5 = new(2026, 11, 5);

    [Fact]
    [Trait("AC", "P69-F02-deposits-and-withdrawals-03")]
    public void Replay_DepositWithFees_InvestsAmountPlusFees()
    {
        ProportionalCostCalculator.Replay([Deposit(November1, 1000m, fees: 5m)]).Invested.Should().Be(1005m);
    }

    [Fact]
    public void Replay_InvestedTenThousand_BalanceTwelveThousand_WithdrawThree_RemovesTwentyFiveHundred()
    {
        var withdrawal = Withdrawal(November5, 3000m, balanceBefore: 12000m);

        var ledger = ProportionalCostCalculator.Replay([Deposit(November1, 10000m), withdrawal]);

        using (new AssertionScope())
        {
            ledger.Withdrawals[withdrawal.Id].Should().Be(new WithdrawalCost(10000m, 2500m));
            ledger.Invested.Should().Be(7500m);
            ledger.FirstWithdrawalWithoutDeposit.Should().BeNull();
        }
    }

    [Theory]
    [InlineData(100, 1, 3, 33.33)]
    [InlineData(0.01, 1, 2, 0.01)]
    [InlineData(10, 1, 4, 2.5)]
    public void CostRemoved_RoundsAwayFromZeroToTwoDecimals(decimal invested, decimal amount, decimal balanceBefore, decimal expected)
    {
        ProportionalCostCalculator.CostRemoved(invested, amount, balanceBefore).Should().Be(expected);
    }

    [Fact]
    public void CostRemoved_FullWithdrawal_RemovesExactlyWhatIsInvested()
    {
        var withdrawal = Withdrawal(November5, 3333.33m, balanceBefore: 3333.33m);

        var ledger = ProportionalCostCalculator.Replay([Deposit(November1, 1000.01m), withdrawal]);

        using (new AssertionScope())
        {
            ledger.Withdrawals[withdrawal.Id].CostRemoved.Should().Be(1000.01m);
            ledger.Invested.Should().Be(0m);
        }
    }

    [Fact]
    public void Replay_ZeroInvestedBefore_WholeAmountIsGain()
    {
        var full = Withdrawal(November5, 500m, balanceBefore: 500m);
        var later = Withdrawal(new DateTime(2026, 11, 20), 200m, balanceBefore: 300m);

        var ledger = ProportionalCostCalculator.Replay([Deposit(November1, 400m), full, later]);

        ledger.Withdrawals[later.Id].Should().Be(new WithdrawalCost(0m, 0m));
    }

    [Fact]
    public void Replay_WithdrawalBeforeAnyDeposit_IsReportedAsWithoutDeposit()
    {
        var early = Withdrawal(November1, 100m, balanceBefore: 100m);

        ProportionalCostCalculator.Replay([early, Deposit(November5, 1000m)]).FirstWithdrawalWithoutDeposit.Should().BeSameAs(early);
    }

    [Fact]
    public void Replay_SameDateWithdrawalEnteredFirst_UsesTheSameDateDeposit()
    {
        var withdrawal = Withdrawal(November5, 500m, balanceBefore: 1000m);

        var ledger = ProportionalCostCalculator.Replay([Deposit(November1, 100m), withdrawal, Deposit(November5, 900m)]);

        using (new AssertionScope())
        {
            ledger.Withdrawals[withdrawal.Id].Should().Be(new WithdrawalCost(1000m, 500m));
            ledger.FirstWithdrawalWithoutDeposit.Should().BeNull();
        }
    }

    [Fact]
    public void Replay_TwentyFlowSequence_InvestedMinusGainEqualsDepositsPlusFeesMinusWithdrawals()
    {
        var day = (int d) => new DateTime(2026, 1, 1).AddDays(d);
        Transaction[] flows =
        [
            Deposit(day(0), 10000m, 12.5m),
            Deposit(day(10), 2500m),
            Withdrawal(day(20), 1300m, 13300m, withheld: 40m),
            Deposit(day(30), 750.25m, 3m),
            Withdrawal(day(40), 999.99m, 13100m),
            Deposit(day(50), 1234.56m),
            Withdrawal(day(60), 4000m, 14500m, withheld: 120m),
            Deposit(day(70), 300m),
            Withdrawal(day(80), 11050m, 11050m),
            Deposit(day(90), 5000m, 7m),
            Withdrawal(day(100), 1.11m, 5100m),
            Deposit(day(110), 0.01m),
            Withdrawal(day(120), 2600m, 5300m),
            Deposit(day(130), 8000m),
            Withdrawal(day(140), 333.33m, 10900m),
            Deposit(day(150), 125m),
            Withdrawal(day(160), 7000m, 11000m, withheld: 210m),
            Deposit(day(170), 640m),
            Withdrawal(day(180), 4500m, 4500m),
            Deposit(day(15), 1800m),
            Withdrawal(day(25), 600m, 14800m),
        ];

        var ledger = ProportionalCostCalculator.Replay(flows);
        var gains = flows
            .Where(t => t.Type == Transaction.TransactionType.Withdrawal)
            .Sum(t => t.Amount!.Value - ledger.Withdrawals[t.Id].CostRemoved);
        var deposited = flows.Where(t => t.Type == Transaction.TransactionType.Deposit).Sum(t => t.Amount!.Value + t.Fees);
        var withdrawn = flows.Where(t => t.Type == Transaction.TransactionType.Withdrawal).Sum(t => t.Amount!.Value);

        (ledger.Invested - gains).Should().BeApproximately(deposited - withdrawn, 0.01m);
    }

    [Fact]
    public void RealisedGainFor_Withdrawal_IsProportionalCostWithOneSyntheticLot()
    {
        var withdrawal = Withdrawal(November5, 3000m, balanceBefore: 12000m, withheld: 75m);

        var record = ProportionalCostCalculator.RealisedGainFor(withdrawal, new WithdrawalCost(10000m, 2500m), TestClock.Default);

        using (new AssertionScope())
        {
            record.TransactionId.Should().Be(withdrawal.Id);
            record.Method.Should().Be(CostBasisMethod.ProportionalCost);
            record.LotsConsumed.Should().Equal(new RealisedGainLot(null, 1m, 2500m));
            record.QuantitySold.Should().Be(0m);
            record.Proceeds.Should().Be(2925m);
            record.GainLoss.Should().Be(425m);
            record.TaxYear.Should().Be("2026");
        }
    }
}
