using Financial.Investment.Domain.Entities;
using Financial.Investment.Domain.Rules;
using FluentAssertions;

namespace Financial.Investment.Domain.Tests;

[Trait("Category", "Unit")]
public class TransactionTypeEffectsTests
{
    [Theory]
    [InlineData(Transaction.TransactionType.Buy, QuantityEffect.Increase, CashEffect.Out)]
    [InlineData(Transaction.TransactionType.Sell, QuantityEffect.Decrease, CashEffect.In)]
    [InlineData(Transaction.TransactionType.Fee, QuantityEffect.None, CashEffect.Out)]
    [InlineData(Transaction.TransactionType.Redemption, QuantityEffect.Decrease, CashEffect.In)]
    [InlineData(Transaction.TransactionType.TransferIn, QuantityEffect.Increase, CashEffect.None)]
    [InlineData(Transaction.TransactionType.TransferOut, QuantityEffect.Decrease, CashEffect.None)]
    [InlineData(Transaction.TransactionType.CapitalCall, QuantityEffect.None, CashEffect.Out)]
    [InlineData(Transaction.TransactionType.ReturnOfCapital, QuantityEffect.None, CashEffect.In)]
    [InlineData(Transaction.TransactionType.Deposit, QuantityEffect.None, CashEffect.Out)]
    [InlineData(Transaction.TransactionType.Withdrawal, QuantityEffect.None, CashEffect.In)]
    public void For_DeclaresTheExpectedEffects(Transaction.TransactionType type, QuantityEffect expectedQuantity, CashEffect expectedCash)
    {
        var effect = TransactionTypeEffects.For(type);

        effect.Quantity.Should().Be(expectedQuantity);
        effect.Cash.Should().Be(expectedCash);
    }

    [Fact]
    public void For_UnknownType_Throws()
    {
        var act = () => TransactionTypeEffects.For((Transaction.TransactionType)999);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData(Transaction.TransactionType.Deposit, true)]
    [InlineData(Transaction.TransactionType.Withdrawal, true)]
    [InlineData(Transaction.TransactionType.Buy, false)]
    [InlineData(Transaction.TransactionType.CapitalCall, false)]
    [InlineData(Transaction.TransactionType.ReturnOfCapital, false)]
    public void CarriesAmount_OnlyDepositAndWithdrawal(Transaction.TransactionType type, bool expected)
    {
        TransactionTypeEffects.For(type).CarriesAmount.Should().Be(expected);
    }

    [Theory]
    [InlineData(Transaction.TransactionType.Sell, true, true)]
    [InlineData(Transaction.TransactionType.Redemption, true, true)]
    [InlineData(Transaction.TransactionType.Withdrawal, true, true)]
    [InlineData(Transaction.TransactionType.TransferOut, false, true)]
    [InlineData(Transaction.TransactionType.Deposit, false, false)]
    [InlineData(Transaction.TransactionType.ReturnOfCapital, false, false)]
    [InlineData(Transaction.TransactionType.Buy, false, false)]
    public void RealisesGainAndReducesPosition_PerType(Transaction.TransactionType type, bool realisesGain, bool reducesPosition)
    {
        var effect = TransactionTypeEffects.For(type);

        effect.RealisesGain.Should().Be(realisesGain);
        effect.ReducesPosition.Should().Be(reducesPosition);
    }

    [Theory]
    [InlineData(Transaction.TransactionType.Buy, 4)]
    [InlineData(Transaction.TransactionType.TransferIn, 4)]
    [InlineData(Transaction.TransactionType.Sell, -4)]
    [InlineData(Transaction.TransactionType.TransferOut, -4)]
    public void SignedQuantity_FollowsTheQuantityEffect(Transaction.TransactionType type, int expected)
    {
        var transaction = Transaction.Create(new DateTime(2026, 1, 1), type, 4m, 10m, 0m);

        TransactionTypeEffects.SignedQuantity(transaction).Should().Be(expected);
    }
}
