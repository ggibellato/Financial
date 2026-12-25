using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Rules;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.TestUtilities;

namespace Financial.CashFlow.Domain.Tests.Rules;

internal sealed class TrackedCardScenario
{
    private readonly Account _barclays = TestAccounts.Bank("Barclays");
    private readonly Category _extras = Category.Create("Extras");
    private readonly List<Expense> _expenses = [];
    private readonly List<CardStatement> _statements = [];
    private readonly List<Transfer> _transfers = [];

    public Account Card { get; } = TestAccounts.TrackedPaypal();

    public decimal TotalOwed => CardChargeFilter.TotalOwed(Card, [.. _expenses, .. _transfers]);

    public Expense Charge(DateOnly date, decimal value) => Add(date, value, "Charge");

    public Expense Offer(DateOnly date, decimal value, DateOnly endDate, string description = "Robert Dyas")
    {
        var charge = Add(date, value, description);
        charge.SetOfferEndDate(endDate);
        return charge;
    }

    public Expense Refund(DateOnly date, decimal amount, params RefundTarget[] targets)
    {
        var refund = Add(date, -amount, "Refund");
        if (targets.Length > 0)
        {
            refund.DecideRefund(targets);
        }

        return refund;
    }

    public void Payment(DateOnly date, decimal amount) =>
        _transfers.Add(Transfer.CreateCardPayment(date, _barclays, Card, amount, null, date));

    public void CreditSentToTheBank(DateOnly date, decimal amount) =>
        _transfers.Add(Transfer.CreateCreditRefund(date, Card, _barclays, amount, null, date));

    public void PreTrackingPayment(int year, int month, DateOnly date, decimal amount)
    {
        var linked = Transfer.CreateStatementPayment(date, _barclays, Card, amount, date);
        var statement = CardStatement.Create(Card, year, month);
        statement.MarkPaidBy(linked.Id);
        _transfers.Add(linked);
        _statements.Add(statement);
    }

    public CardPaymentPicture PictureOn(DateOnly today) => CardPaymentOrder.For(Card, _expenses, _statements, _transfers, today);

    public CardRefundSuggestion SuggestionFor(Expense refund) =>
        CardRefundSuggestion.For(refund, _expenses, _statements, _transfers);

    public CardBreakdown BreakdownOn(DateOnly today) => CardBreakdown.For(PictureOn(today), TotalOwed, today);

    public IReadOnlyList<CardWarning> WarningsOn(DateOnly today) => CardWarnings.For(PictureOn(today), TotalOwed, today);

    private Expense Add(DateOnly date, decimal value, string description)
    {
        var charge = Expense.Create(date, description, value, _extras, null, Card);
        _expenses.Add(charge);
        return charge;
    }
}
