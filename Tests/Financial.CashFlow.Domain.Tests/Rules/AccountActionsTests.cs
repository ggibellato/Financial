using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Domain.Rules;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Currencies;
using Financial.TestUtilities;
using FluentAssertions;

namespace Financial.CashFlow.Domain.Tests.Rules;

[Trait("Category", "Unit")]
public class AccountActionsTests
{
    private static Account Minimal(params Capability[] capabilities) =>
        Account.CreateWithCapabilities("Minimal", Currency.GBP, capabilities.ToHashSet());

    private static Account Mae() => TestAccounts.Settlement("Mãe", [Currency.BRL, Currency.GBP], "Mãe");

    [Fact]
    public void AllowedFor_Bank_ReturnsEveryActionInOrder()
    {
        AccountActions.AllowedFor(TestAccounts.Bank("Barclays")).Should().Equal(
            AccountAction.AddExpense,
            AccountAction.AddIncome,
            AccountAction.TransferTo,
            AccountAction.TransferFrom,
            AccountAction.PayRecurringBill,
            AccountAction.PayCardStatement,
            AccountAction.ReceiveCardCredit,
            AccountAction.Reconcile,
            AccountAction.WithdrawFromPots,
            AccountAction.PayIn,
            AccountAction.PayOut);
    }

    [Theory]
    [InlineData(Capability.HasCategories, AccountAction.AddExpense)]
    [InlineData(Capability.ReceivesIncome, AccountAction.AddIncome)]
    [InlineData(Capability.CanSendTransfers, AccountAction.TransferTo)]
    [InlineData(Capability.CanReconcile, AccountAction.Reconcile)]
    public void AllowedFor_SingleCapability_ReturnsOnlyItsAction(Capability capability, AccountAction expected)
    {
        AccountActions.AllowedFor(Minimal(capability)).Should().Equal(expected);
    }

    [Fact]
    public void AllowedFor_CanReceiveTransfers_ReturnsTransferFrom()
    {
        AccountActions.AllowedFor(Minimal(Capability.CanReceiveTransfers)).Should().Equal(AccountAction.TransferFrom);
    }

    [Fact]
    public void AllowedFor_HasStatements_ReturnsChargeRefundAndWithdrawFromPots()
    {
        AccountActions.AllowedFor(Minimal(Capability.HasStatements)).Should().Equal(AccountAction.AddCharge, AccountAction.AddRefund, AccountAction.WithdrawFromPots);
    }

    [Fact]
    public void AllowedFor_CanPayBills_ReturnsThePaymentsCardCreditAndWithdrawFromPots()
    {
        AccountActions.AllowedFor(Minimal(Capability.CanPayBills)).Should().Equal(
            AccountAction.PayRecurringBill, AccountAction.PayCardStatement, AccountAction.ReceiveCardCredit, AccountAction.WithdrawFromPots);
    }

    [Fact]
    public void AllowedFor_HasPots_ReturnsDepositAndManagePots()
    {
        AccountActions.AllowedFor(Minimal(Capability.HasPots)).Should().Equal(AccountAction.Deposit, AccountAction.ManagePots);
    }

    [Fact]
    public void AllowedFor_CanWithdraw_ReturnsWithdraw()
    {
        AccountActions.AllowedFor(Minimal(Capability.CanWithdraw)).Should().Equal(AccountAction.Withdraw);
    }

    [Fact]
    public void AllowedFor_CapabilitiesWithoutAnAction_ReturnsNone()
    {
        AccountActions.AllowedFor(Minimal(Capability.HasOpeningBalance, Capability.SupportsRoundUp)).Should().BeEmpty();
    }

    [Fact]
    public void AllowedFor_InactiveBank_ReturnsNone()
    {
        var inactive = Account.CreateWithCapabilities(
            "Closed", Currency.GBP, AccountTemplates.CapabilitiesOf(AccountTemplate.Bank), isActive: false);

        AccountActions.AllowedFor(inactive).Should().BeEmpty();
    }

    [Fact]
    public void AllowedFor_NullAccount_Throws()
    {
        var act = () => AccountActions.AllowedFor(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void AllowedFor_CreditCardAccount_ReturnsChargeRefundAndWithdrawFromPots()
    {
        AccountActions.AllowedFor(TestAccounts.CreditCard("BA Amex")).Should().Equal(AccountAction.AddCharge, AccountAction.AddRefund, AccountAction.WithdrawFromPots);
    }

    [Fact]
    [Trait("AC", "P74-F06-pot-withdrawals-01")]
    public void AllowedFor_CardTrackingPartPayments_OffersRecordCardPaymentAndWithdrawFromPots()
    {
        var card = TestAccounts.CreditCard("PayPal Credit");
        card.SetZeroPercentOffers(ZeroPercentOfferRule.Create(99m, 4));

        AccountActions.AllowedFor(card, isInCredit: true).Should().Equal(
            AccountAction.AddCharge,
            AccountAction.AddRefund,
            AccountAction.RecordCardPayment,
            AccountAction.RefundCreditToBank,
            AccountAction.WithdrawFromPots);
    }

    [Fact]
    public void AllowedFor_InactiveCardTrackingPartPayments_ReturnsNone()
    {
        var card = TestAccounts.CreditCard("PayPal Credit");
        card.SetZeroPercentOffers(ZeroPercentOfferRule.Create(99m, 4));
        card.SetActive(false);

        AccountActions.AllowedFor(card).Should().BeEmpty();
    }

    [Fact]
    public void AllowedFor_PotsAccount_ReturnsDepositWithdrawAndManagePots()
    {
        var pots = Account.Create("Holiday pots", AccountTemplate.Pots, Currency.GBP);

        AccountActions.AllowedFor(pots).Should().Equal(AccountAction.Deposit, AccountAction.Withdraw, AccountAction.ManagePots);
    }

    [Fact]
    public void AllowedFor_InactivePotsAccount_ReturnsNone()
    {
        AccountActions.AllowedFor(TestAccounts.Pots("Holiday pots", isActive: false)).Should().BeEmpty();
    }

    [Fact]
    public void AllowedFor_InactiveCreditCardAccount_ReturnsNone()
    {
        var inactive = Account.CreateWithCapabilities(
            "Closed card", Currency.GBP, AccountTemplates.CapabilitiesOf(AccountTemplate.CreditCard), isActive: false);

        AccountActions.AllowedFor(inactive).Should().BeEmpty();
    }

    [Fact]
    public void AllowedFor_CreditCardInCredit_AddsRefundCreditToBankAfterAddRefund()
    {
        AccountActions.AllowedFor(TestAccounts.CreditCard("BA Amex"), isInCredit: true)
            .Should().Equal(AccountAction.AddCharge, AccountAction.AddRefund, AccountAction.RefundCreditToBank, AccountAction.WithdrawFromPots);
    }

    [Fact]
    public void AllowedFor_InactiveCreditCardInCredit_ReturnsNone()
    {
        var inactive = Account.CreateWithCapabilities(
            "Closed card", Currency.GBP, AccountTemplates.CapabilitiesOf(AccountTemplate.CreditCard), isActive: false);

        AccountActions.AllowedFor(inactive, isInCredit: true).Should().BeEmpty();
    }

    [Fact]
    public void AllowedFor_BankFlaggedInCredit_DoesNotOfferRefundCreditToBank()
    {
        AccountActions.AllowedFor(TestAccounts.Bank("Barclays"), isInCredit: true).Should().NotContain(AccountAction.RefundCreditToBank);
    }

    [Fact]
    public void AllowedFor_AccountWithCategoriesAndStatements_HasAddChargeInsteadOfAddExpense()
    {
        AccountActions.AllowedFor(Minimal(Capability.HasCategories, Capability.HasStatements, Capability.ReceivesIncome))
            .Should().Equal(AccountAction.AddCharge, AccountAction.AddRefund, AccountAction.AddIncome, AccountAction.WithdrawFromPots);
    }

    [Fact]
    [Trait("AC", "P64-F04-savings-web-05")]
    public void AllowedFor_SavingsAccount_OffersAddExpenseAndAddInterestAfterAddIncome()
    {
        AccountActions.AllowedFor(TestAccounts.Savings("Chase Save")).Should().Equal(
            AccountAction.AddExpense,
            AccountAction.AddIncome,
            AccountAction.AddInterest,
            AccountAction.TransferTo,
            AccountAction.TransferFrom,
            AccountAction.Reconcile,
            AccountAction.PayIn,
            AccountAction.PayOut);
    }

    [Fact]
    public void AllowedFor_SettlementAccount_ReturnsAddEntryAndSettle()
    {
        var mae = Mae();

        AccountActions.AllowedFor(mae).Should().Equal(AccountAction.AddEntry, AccountAction.Settle);
    }

    [Fact]
    public void AllowedFor_InactiveSettlementAccount_ReturnsNone()
    {
        var mae = Mae();
        mae.SetActive(false);

        AccountActions.AllowedFor(mae).Should().BeEmpty();
    }

    [Fact]
    public void AllowedFor_HasParticipantsWithoutCanSettle_ReturnsOnlyAddEntry()
    {
        AccountActions.AllowedFor(Minimal(Capability.HasParticipants)).Should().Equal(AccountAction.AddEntry);
    }

    [Fact]
    public void DisabledFor_SettlementAccountWhoseEveryBalanceRoundsToZero_DisablesSettleWithNothingToSettle()
    {
        var mae = Mae();

        AccountActions.DisabledFor(mae, [(Currency.BRL, -0.0032m), (Currency.GBP, 0.00214099m)])
            .Should().Equal(new Dictionary<AccountAction, string> { [AccountAction.Settle] = "Nothing to settle." });
    }

    [Fact]
    public void DisabledFor_SettlementAccountWithOneCurrencyOutstanding_DisablesNothing()
    {
        var mae = Mae();

        AccountActions.DisabledFor(mae, [(Currency.BRL, 0m), (Currency.GBP, 0.005m)]).Should().BeEmpty();
    }

    [Fact]
    public void DisabledFor_InactiveSettledAccount_DisablesNothing()
    {
        var mae = Mae();
        mae.SetActive(false);

        AccountActions.DisabledFor(mae, [(Currency.BRL, 0m), (Currency.GBP, 0m)]).Should().BeEmpty();
    }

    [Fact]
    public void DisabledFor_SettlementAccountWithoutBalances_DisablesNothing()
    {
        AccountActions.DisabledFor(Mae(), []).Should().BeEmpty();
    }

    [Fact]
    public void DisabledFor_Bank_DisablesNothing()
    {
        AccountActions.DisabledFor(TestAccounts.Bank("Barclays"), []).Should().BeEmpty();
    }

    [Fact]
    public void DisabledFor_NullArguments_AreRejected()
    {
        FluentActions.Invoking(() => AccountActions.DisabledFor(null!, [])).Should().Throw<ArgumentNullException>().WithParameterName("account");
        FluentActions.Invoking(() => AccountActions.DisabledFor(TestAccounts.Bank("Barclays"), null!)).Should().Throw<ArgumentNullException>().WithParameterName("currentBalances");
    }
}
