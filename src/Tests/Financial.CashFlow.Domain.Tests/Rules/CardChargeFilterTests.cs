using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Rules;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.CashFlow.Domain.Tests.Rules;

[Trait("Category", "Unit")]
public class CardChargeFilterTests
{
    private readonly Account _amex = TestAccounts.CreditCard("BA Amex");
    private readonly Account _visa = TestAccounts.CreditCard("Platinum Visa 8003");
    private readonly Account _barclays = TestAccounts.Bank("Barclays");
    private readonly Category _groceries = Category.Create("Mercado");

    private Expense Charge(Account card, DateOnly date, decimal value) =>
        Expense.Create(date, "Charge", value, _groceries, null, card);

    private static CardStatement Statement(Account card, int year, int month, bool isPaid)
    {
        var statement = CardStatement.Create(card, year, month);
        if (isPaid)
        {
            statement.MarkLegacyPaid();
        }

        return statement;
    }

    [Fact]
    public void ChargesFor_ReturnsPaidAndUnpaidChargesOfThatInvoiceMonth()
    {
        var unpaid = Charge(_amex, new DateOnly(2026, 10, 3), 30m);
        var paid = Charge(_amex, new DateOnly(2026, 10, 5), 20m);
        paid.Settle(_barclays, new DateOnly(2026, 10, 20));

        CardChargeFilter.ChargesFor([unpaid, paid], _amex, 2026, 10).Should().Equal(unpaid, paid);
    }

    [Fact]
    public void ChargesFor_LeavesOutAnotherCardAnotherMonthAndBankExpenses()
    {
        var match = Charge(_amex, new DateOnly(2026, 10, 3), 30m);
        var otherCard = Charge(_visa, new DateOnly(2026, 10, 3), 40m);
        var otherMonth = Charge(_amex, new DateOnly(2026, 11, 3), 50m);
        var bankExpense = Expense.Create(new DateOnly(2026, 10, 3), "Shop", 60m, _groceries, _barclays, null);

        CardChargeFilter.ChargesFor([match, otherCard, otherMonth, bankExpense], _amex, 2026, 10).Should().Equal(match);
    }

    [Fact]
    [Trait("AC", "P60-F07-credit-card-template-and-card-migration-06")]
    public void TotalOwed_CountsEveryUnpaidChargeWhateverItsDate()
    {
        var october = Charge(_amex, new DateOnly(2026, 10, 3), 30m);
        var later = Charge(_amex, new DateOnly(2027, 3, 9), 12.50m);
        var otherCard = Charge(_visa, new DateOnly(2026, 10, 3), 40m);

        CardChargeFilter.TotalOwed(_amex, [october, later, otherCard]).Should().Be(42.50m);
    }

    [Fact]
    public void TotalOwed_AsOfADate_CountsOnlyWhatIsDatedOnOrBeforeIt()
    {
        var onTheDate = Charge(_amex, new DateOnly(2026, 10, 31), 30m);
        var dayAfter = Charge(_amex, new DateOnly(2026, 11, 1), 12.50m);

        CardChargeFilter.TotalOwed(_amex, new DateOnly(2026, 10, 31), [onTheDate, dayAfter]).Should().Be(30m);
    }

    [Fact]
    public void TotalOwed_NetsStatementPaymentsAndLeavesOutChargesSettledToABank()
    {
        var paidByTransfer = Charge(_amex, new DateOnly(2026, 9, 3), 100m);
        var payment = Transfer.CreateStatementPayment(new DateOnly(2026, 10, 2), _barclays, _amex, 100m, new DateOnly(2026, 10, 30));
        var settled = Charge(_amex, new DateOnly(2026, 10, 5), 20m);
        settled.Settle(_barclays, new DateOnly(2026, 10, 20));
        var unpaid = Charge(_amex, new DateOnly(2026, 10, 9), 25m);

        CardChargeFilter.TotalOwed(_amex, [paidByTransfer, payment, settled, unpaid]).Should().Be(25m);
    }

    [Fact]
    public void TotalOwed_NetsARefundLargerThanTheCharges_IntoCredit()
    {
        var charge = Charge(_amex, new DateOnly(2026, 10, 3), 25m);
        var refund = Charge(_amex, new DateOnly(2026, 10, 8), -60m);

        CardChargeFilter.TotalOwed(_amex, [charge, refund]).Should().Be(-35m);
    }

    [Fact]
    public void TotalOwed_CreditRefund_LowersTheCredit()
    {
        var refund = Expense.Create(new DateOnly(2026, 10, 8), "Refund", -60m, _groceries, null, _amex);
        var creditRefund = Transfer.CreateCreditRefund(new DateOnly(2026, 10, 20), _amex, TestAccounts.Bank("Barclays"), 25m, null, new DateOnly(2026, 12, 31));

        CardChargeFilter.TotalOwed(_amex, [refund, creditRefund]).Should().Be(-35m);
    }

    [Fact]
    public void TotalOwed_CardInCredit_IsNegative()
    {
        var payment = Transfer.CreateStatementPayment(new DateOnly(2026, 10, 2), _barclays, _amex, 50m, new DateOnly(2026, 10, 30));

        CardChargeFilter.TotalOwed(_amex, [payment]).Should().Be(-50m);
    }

    [Fact]
    public void Credit_CardInCredit_IsTheNegatedTotalOwed()
    {
        var charge = Charge(_amex, new DateOnly(2026, 10, 3), 25m);
        var refund = Charge(_amex, new DateOnly(2026, 10, 8), -60m);

        CardChargeFilter.Credit(_amex, [charge, refund]).Should().Be(35m);
    }

    [Theory]
    [InlineData(40)]
    [InlineData(0)]
    public void CreditOf_CardOwingOrSettled_IsZero(decimal totalOwed)
    {
        CardChargeFilter.CreditOf(totalOwed).Should().Be(0m);
    }

    [Fact]
    public void IsOnPaidStatement_ChargeOnAPaidStatement_IsTrue()
    {
        var charge = Charge(_amex, new DateOnly(2026, 10, 3), 30m);

        CardChargeFilter.IsOnPaidStatement(charge, [Statement(_amex, 2026, 10, isPaid: true)]).Should().BeTrue();
    }

    [Fact]
    public void IsOnPaidStatement_ChargeOnAnUnpaidStatement_IsFalse()
    {
        var charge = Charge(_amex, new DateOnly(2026, 10, 3), 30m);

        CardChargeFilter.IsOnPaidStatement(charge, [Statement(_amex, 2026, 10, isPaid: false), Statement(_amex, 2026, 9, isPaid: true)]).Should().BeFalse();
    }

    [Fact]
    public void IsOnPaidStatement_ChargeWithNoStatement_IsFalse()
    {
        var charge = Charge(_amex, new DateOnly(2026, 10, 3), 30m);

        CardChargeFilter.IsOnPaidStatement(charge, []).Should().BeFalse();
    }

    [Fact]
    public void IsOnPaidStatement_BankExpense_IsFalse()
    {
        var expense = Expense.Create(new DateOnly(2026, 10, 3), "Shop", 60m, _groceries, _barclays, null);

        CardChargeFilter.IsOnPaidStatement(expense, [Statement(_amex, 2026, 10, isPaid: true)]).Should().BeFalse();
    }

    [Fact]
    public void IsPaidThroughStatement_UnsettledChargeOnAPaidStatement_IsTrue()
    {
        var charge = Charge(_amex, new DateOnly(2026, 10, 3), 30m);

        CardChargeFilter.IsPaidThroughStatement(charge, [Statement(_amex, 2026, 10, isPaid: true)]).Should().BeTrue();
    }

    [Fact]
    public void IsPaidThroughStatement_ChargeSettledToABank_IsFalse()
    {
        var charge = Charge(_amex, new DateOnly(2026, 10, 3), 30m);
        charge.Settle(_barclays, new DateOnly(2026, 10, 20));

        CardChargeFilter.IsPaidThroughStatement(charge, [Statement(_amex, 2026, 10, isPaid: true)]).Should().BeFalse();
    }

    [Fact]
    public void IsPaidThroughStatement_ChargeOnAnUnpaidStatement_IsFalse()
    {
        var charge = Charge(_amex, new DateOnly(2026, 10, 3), 30m);

        CardChargeFilter.IsPaidThroughStatement(charge, [Statement(_amex, 2026, 10, isPaid: false)]).Should().BeFalse();
    }

    private Expense ZeroPercentCharge()
    {
        var card = TestAccounts.CreditCard("Paypal Credit", zeroPercentOffers: ZeroPercentOfferRule.Create(99m, 4));
        var charge = Charge(card, new DateOnly(2026, 10, 4), 102.94m);
        charge.SetOfferEndDate(new DateOnly(2027, 2, 4));
        return charge;
    }

    [Fact]
    public void IsPaidThroughStatement_ZeroPercentChargeOnAPaidStatement_IsFalse()
    {
        var charge = ZeroPercentCharge();

        CardChargeFilter.IsPaidThroughStatement(charge, [Statement(charge.CreditCard!, 2026, 10, isPaid: true)]).Should().BeFalse();
    }

    [Fact]
    public void IsOnPaidStatement_ZeroPercentChargeOnAPaidStatement_IsTrue()
    {
        var charge = ZeroPercentCharge();

        CardChargeFilter.IsOnPaidStatement(charge, [Statement(charge.CreditCard!, 2026, 10, isPaid: true)]).Should().BeTrue();
    }

    [Fact]
    public void SettledChargesFor_ReturnsOnlyChargesSettledToABankInThatInvoiceMonth()
    {
        var settled = Charge(_amex, new DateOnly(2026, 10, 3), 30m);
        settled.Settle(_barclays, new DateOnly(2026, 11, 2));
        var unpaid = Charge(_amex, new DateOnly(2026, 10, 5), 20m);
        var otherMonth = Charge(_amex, new DateOnly(2026, 9, 5), 10m);
        otherMonth.Settle(_barclays, new DateOnly(2026, 10, 2));

        CardChargeFilter.SettledChargesFor([settled, unpaid, otherMonth], _amex, 2026, 10).Should().Equal(settled);
    }

    [Fact]
    public void IsStatementPaid_SettledStatement_CountsAsPaid()
    {
        var settled = CardStatement.Create(_amex, 2026, 10);
        settled.MarkLegacySettled(new DateOnly(2026, 11, 3));
        var charge = Charge(_amex, new DateOnly(2026, 10, 3), 30m);

        using (new AssertionScope())
        {
            CardChargeFilter.IsStatementPaid([settled], _amex, 2026, 10).Should().BeTrue();
            CardChargeFilter.IsOnPaidStatement(charge, [settled]).Should().BeTrue();
        }
    }
}
