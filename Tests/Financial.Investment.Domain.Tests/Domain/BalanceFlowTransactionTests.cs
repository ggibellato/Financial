using Financial.Investment.Domain.Entities;
using Financial.Shared.Abstractions.Currencies;
using FluentAssertions;
using FluentAssertions.Execution;
using static Financial.TestUtilities.TestBalanceFlows;

namespace Financial.Investment.Domain.Tests;

[Trait("Category", "Unit")]
public class BalanceFlowTransactionTests
{
    private static readonly DateOnly Today = new(2026, 11, 10);
    private static readonly DateTime November5 = new(2026, 11, 5);

    [Fact]
    public void BalanceFlow_DepositOfOneThousand_IsOneThousand()
    {
        Deposit(November5, 1000m, fees: 5m).BalanceFlow.Should().Be(1000m);
    }

    [Fact]
    public void BalanceFlow_WithdrawalOfThreeThousand_IsMinusThreeThousand()
    {
        Withdrawal(November5, 3000m, balanceBefore: 12000m, withheld: 75m).BalanceFlow.Should().Be(-3000m);
    }

    [Fact]
    public void NetCash_DepositWithFees_IsMinusAmountPlusFees()
    {
        Deposit(November5, 1000m, fees: 5m).NetCash.Should().Be(-1005m);
    }

    [Fact]
    public void NetCash_WithdrawalWithIr_IsAmountMinusIr()
    {
        Withdrawal(November5, 3000m, balanceBefore: 12000m, withheld: 75m).NetCash.Should().Be(2925m);
    }

    [Fact]
    public void CreateBalanceFlow_FutureDate_Throws()
    {
        var act = () => Flow(Transaction.TransactionType.Deposit, 100m, date: new DateTime(2026, 11, 11));

        act.Should().Throw<ArgumentException>().WithMessage(Transaction.FutureDateMessage);
    }

    [Fact]
    public void CreateBalanceFlow_Today_IsAccepted()
    {
        var flow = Flow(Transaction.TransactionType.Deposit, 100m, date: new DateTime(2026, 11, 10));

        using (new AssertionScope())
        {
            flow.Amount.Should().Be(100m);
            flow.Quantity.Should().Be(0m);
            flow.UnitPrice.Should().Be(0m);
        }
    }

    [Theory]
    [InlineData(0, Transaction.AmountRequiredMessage)]
    [InlineData(-1, Transaction.AmountRequiredMessage)]
    [InlineData(10.001, Transaction.AmountDecimalsMessage)]
    [InlineData(1_000_000_000.01, Transaction.AmountTooLargeMessage)]
    public void CreateBalanceFlow_InvalidAmount_Throws(decimal amount, string message)
    {
        var act = () => Flow(Transaction.TransactionType.Deposit, amount);

        act.Should().Throw<ArgumentException>().WithMessage(message);
    }

    [Fact]
    public void CreateBalanceFlow_OneBillion_IsAccepted()
    {
        Flow(Transaction.TransactionType.Deposit, 1_000_000_000m).Amount.Should().Be(1_000_000_000m);
    }

    [Theory]
    [InlineData(0, 0.005, 100, Transaction.AmountDecimalsMessage)]
    [InlineData(0, 100, 100, Transaction.WithheldNotBelowAmountMessage)]
    [InlineData(0, 0, 99.99, Transaction.BalanceBeforeBelowAmountMessage)]
    [InlineData(1, 0, 100, Transaction.WithdrawalFeesMessage)]
    public void CreateBalanceFlow_InvalidWithdrawal_Throws(decimal fees, decimal withheld, decimal balanceBefore, string message)
    {
        var act = () => Flow(Transaction.TransactionType.Withdrawal, 100m, fees, withheld, balanceBefore);

        act.Should().Throw<ArgumentException>().WithMessage(message);
    }

    [Fact]
    public void CreateBalanceFlow_WithdrawalWithoutBalanceBefore_Throws()
    {
        var act = () => Flow(Transaction.TransactionType.Withdrawal, 100m);

        act.Should().Throw<ArgumentException>().WithMessage(Transaction.BalanceBeforeBelowAmountMessage);
    }

    [Fact]
    public void CreateBalanceFlow_BalanceBeforeEqualToAmount_AndIrJustBelowIt_AreAccepted()
    {
        var flow = Flow(Transaction.TransactionType.Withdrawal, 100m, withheld: 99.99m, balanceBefore: 100m);

        flow.BalanceBefore.Should().Be(100m);
    }

    [Theory]
    [InlineData(5, null, Transaction.DepositWithheldMessage)]
    [InlineData(0, 500, Transaction.BalanceBeforeOnOtherTypeMessage)]
    public void CreateBalanceFlow_InvalidDeposit_Throws(decimal withheld, int? balanceBefore, string message)
    {
        var act = () => Flow(Transaction.TransactionType.Deposit, 100m, withheld: withheld, balanceBefore: balanceBefore);

        act.Should().Throw<ArgumentException>().WithMessage(message);
    }

    [Fact]
    public void Create_BuyWithAnAmount_Throws()
    {
        var act = () => Transaction.Create(November5, Transaction.TransactionType.Buy, 1m, 10m, 0m, amount: 10m);

        act.Should().Throw<ArgumentException>().WithMessage(Transaction.AmountOnShareTypeMessage);
    }

    [Fact]
    public void Create_SellWithABalanceBefore_Throws()
    {
        var act = () => Transaction.Create(November5, Transaction.TransactionType.Sell, 1m, 10m, 0m, balanceBefore: 10m);

        act.Should().Throw<ArgumentException>().WithMessage(Transaction.BalanceBeforeOnOtherTypeMessage);
    }

    [Fact]
    public void Create_DepositWithoutAnAmount_Throws()
    {
        var act = () => Transaction.Create(November5, Transaction.TransactionType.Deposit, 0m, 0m, 0m);

        act.Should().Throw<ArgumentException>().WithMessage(Transaction.AmountRequiredMessage);
    }

    private static Transaction Flow(
        Transaction.TransactionType type, decimal amount, decimal fees = 0m, decimal withheld = 0m, decimal? balanceBefore = null, DateTime? date = null) =>
        Transaction.CreateBalanceFlow(
            Guid.NewGuid(),
            date ?? November5,
            type,
            amount,
            fees,
            withheld,
            balanceBefore,
            Currency.BRL,
            null,
            Today);
}
