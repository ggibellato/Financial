using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Rules;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.TestUtilities;
using FluentAssertions;

namespace Financial.CashFlow.Domain.Tests.Rules;

[Trait("Category", "Unit")]
public class PotChargesToPayTests
{
    private static readonly DateOnly Today = new(2026, 11, 20);

    private readonly Account _amex = TestAccounts.CreditCard("BA Amex");
    private readonly Account _paypal = TestAccounts.TrackedPaypal();
    private readonly Account _barclays = TestAccounts.Bank("Barclays");
    private readonly Category _groceries = Category.Create("Mercado");

    private Expense Charge(Account card, DateOnly date, decimal value, Guid? operationId = null) =>
        Expense.Create(date, "Flights", value, _groceries, null, card, new DateOnly(date.Year, date.Month, 1), operationId: operationId);

    private Expense PotCharge(Account card, DateOnly date, decimal value) => Charge(card, date, value, Guid.NewGuid());

    private static IReadOnlyList<Expense> ToPay(
        Account card, IReadOnlyCollection<Expense> expenses, IReadOnlyCollection<CardStatement>? statements = null, IReadOnlyCollection<Transfer>? transfers = null) =>
        PotChargesToPay.On(card, expenses, statements ?? [], transfers ?? [], Today);

    [Fact]
    public void On_KeepsOnlyTheUnpaidPotChargesOfThatCard()
    {
        var october = PotCharge(_amex, new DateOnly(2026, 10, 3), 120m);
        var december = PotCharge(_amex, new DateOnly(2026, 12, 3), 40m);
        var settled = PotCharge(_amex, new DateOnly(2026, 10, 9), 15m);
        settled.Settle(_barclays, new DateOnly(2026, 10, 20));
        var otherCard = PotCharge(_paypal, new DateOnly(2026, 10, 3), 25m);
        var plainCharge = Charge(_amex, new DateOnly(2026, 10, 5), 50m);

        ToPay(_amex, [october, december, settled, otherCard, plainCharge]).Should().Equal(october, december);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void On_StatementPaidOrSettled_LeavesItsPotChargesOutWithoutAnyBankEntry(bool isSettled)
    {
        var october = PotCharge(_amex, new DateOnly(2026, 10, 3), 120m);
        var november = PotCharge(_amex, new DateOnly(2026, 11, 3), 40m);
        var payment = Transfer.CreateStatementPayment(new DateOnly(2026, 11, 2), _barclays, _amex, 120m, Today);
        var statement = CardStatement.Create(_amex, 2026, 10);
        if (isSettled)
        {
            statement.MarkLegacySettled(new DateOnly(2026, 11, 2));
        }
        else
        {
            statement.MarkPaidBy(payment.Id);
        }

        ToPay(_amex, [october, november], [statement], isSettled ? [] : [payment]).Should().Equal(november);
    }

    [Fact]
    public void On_StatementWithNothingDue_LeavesItsPotChargesOut()
    {
        var october = PotCharge(_amex, new DateOnly(2026, 10, 3), 120m);
        var refund = Charge(_amex, new DateOnly(2026, 10, 8), -120m);

        ToPay(_amex, [october, refund]).Should().BeEmpty();
    }

    [Theory]
    [InlineData(100, true)]
    [InlineData(150, false)]
    public void On_TrackedCard_LeavesThePotChargesOutOnceAPaymentCoversTheStatement(decimal paid, bool isStillToPay)
    {
        var flights = PotCharge(_paypal, new DateOnly(2026, 11, 3), 120m);
        var shop = Charge(_paypal, new DateOnly(2026, 11, 4), 30m);
        var paidOn = new DateOnly(2026, 11, 10);
        var payment = Transfer.CreateCardPayment(paidOn, _barclays, _paypal, paid, null, Today);

        ToPay(_paypal, [flights, shop], transfers: [payment]).Should().Equal(isStillToPay ? [flights] : []);
    }

    [Fact]
    public void On_TrackedCard_LeavesThePotChargesOutOnceARefundClearsTheStatement()
    {
        var flights = PotCharge(_paypal, new DateOnly(2026, 11, 3), 20m);
        var refund = Charge(_paypal, new DateOnly(2026, 11, 8), -20m);
        refund.DecideRefund([RefundTarget.ForStatement(2026, 11, 20m)]);

        ToPay(_paypal, [flights, refund]).Should().BeEmpty();
    }
}
