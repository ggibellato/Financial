using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.ValueObjects;

namespace Financial.CashFlow.Domain.Rules;

public enum CardRefundTargetKind
{
    Statement,
    Offer,
    NewPurchases,
    Credit
}

public sealed record CardRefundTarget(
    CardRefundTargetKind Kind, decimal? Owed, decimal Suggested, DateOnly? StatementMonth = null, Expense? Offer = null)
{
    public string Name => Kind switch
    {
        CardRefundTargetKind.Statement => $"{Formatted(StatementMonth, "MMMM")} statement",
        CardRefundTargetKind.Offer => $"{Offer!.Description} (0% until {Formatted(Offer.OfferEndDate, "d MMM yyyy")})",
        CardRefundTargetKind.NewPurchases => "Not yet on a statement",
        _ => "Card credit"
    };

    public bool IsFor(RefundTarget target) => target.ChargeId == Offer?.Id && target.StatementMonth == StatementMonth;

    private static string Formatted(DateOnly? date, string format) => date!.Value.ToString(format, CultureInfo.InvariantCulture);
}

public sealed record CardRefundSuggestion(IReadOnlyList<CardRefundTarget> Targets)
{
    public static CardRefundSuggestion For(
        Expense refund, IEnumerable<Expense> expenses, IEnumerable<CardStatement> statements, IEnumerable<Transfer> transfers)
    {
        var statementList = statements.ToList();
        if (!refund.IsCardRefund || !refund.CreditCard!.TracksPartPayments || CardChargeFilter.IsOnPaidStatement(refund, statementList))
        {
            throw new ArgumentException(Expense.RefundOnTrackedCardOnlyMessage);
        }

        var picture = PictureJustBefore(refund, expenses, statementList, transfers);
        return new(Share(-refund.Value, TargetsOwedIn(picture, refund)));
    }

    public void EnsureAllows(IEnumerable<RefundTarget> chosen)
    {
        foreach (var choice in chosen)
        {
            var target = Targets.FirstOrDefault(candidate => candidate.IsFor(choice))
                ?? throw new ArgumentException(Expense.RefundTargetNotAllowedMessage);
            if (choice.Amount > target.Owed)
            {
                throw new ArgumentException(FormattableString.Invariant($"{target.Name} only owes £{target.Owed:F2}."));
            }
        }
    }

    private static CardPaymentPicture PictureJustBefore(
        Expense refund, IEnumerable<Expense> expenses, List<CardStatement> statements, IEnumerable<Transfer> transfers)
    {
        var statementPayments = statements.Select(statement => statement.PaymentTransferId).OfType<Guid>().ToHashSet();
        return CardPaymentOrder.For(
            refund.CreditCard!,
            expenses.Where(expense => expense.Id != refund.Id),
            statements,
            transfers.Where(transfer => transfer.Date != refund.Date || statementPayments.Contains(transfer.Id)),
            refund.Date);
    }

    private static IEnumerable<CardRefundTarget> TargetsOwedIn(CardPaymentPicture picture, Expense refund)
    {
        var closed = picture.Statements
            .Where(statement => statement.Status != CardStatementStatus.Open && statement.StandardOwed > 0m)
            .Select(statement => StatementTarget(CardRefundTargetKind.Statement, statement, statement.StandardOwed));
        var offers = picture.Offers
            .Where(offer => offer.AmountOwed > 0m && offer.Charge.Date <= refund.Date)
            .Select(offer => new CardRefundTarget(CardRefundTargetKind.Offer, offer.AmountOwed, 0m, Offer: offer.Charge))
            .ToList();
        var open = picture.Statements
            .Where(statement => statement.Status == CardStatementStatus.Open && statement.AmountToPay > 0m)
            .Select(statement => StatementTarget(CardRefundTargetKind.NewPurchases, statement, statement.AmountToPay));

        var sameAmount = offers.Where(target => target.Offer!.Value == -refund.Value).Take(1).ToList();
        return [.. sameAmount, .. closed, .. offers.Except(sameAmount), .. open, new(CardRefundTargetKind.Credit, null, 0m)];
    }

    private static CardRefundTarget StatementTarget(CardRefundTargetKind kind, CardStatementFigures statement, decimal owed) =>
        new(kind, owed, 0m, StatementMonth: new DateOnly(statement.Year, statement.Month, 1));

    private static List<CardRefundTarget> Share(decimal refundAmount, IEnumerable<CardRefundTarget> targets)
    {
        var left = refundAmount;
        var shared = new List<CardRefundTarget>();
        foreach (var target in targets)
        {
            var amount = Math.Min(left, target.Owed ?? left);
            left -= amount;
            shared.Add(target with { Suggested = amount });
        }

        return shared;
    }
}
