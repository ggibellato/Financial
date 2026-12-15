using System;
using System.Collections.Generic;
using System.Linq;

namespace Financial.CashFlow.Domain.Rules;

public enum CardBreakdownLineKind
{
    Statement,
    Offer,
    NewPurchases,
    EarlierStatements,
    Credit
}

public sealed record CardBreakdownLine(
    CardBreakdownLineKind Kind,
    decimal Amount,
    CardStatementFigures? Statement = null,
    CardOfferFigures? Offer = null,
    int? DaysLeft = null);

public sealed record CardBreakdown(CardStatementFigures? ToPay, IReadOnlyList<CardBreakdownLine> Lines, decimal TotalOwed)
{
    public bool AddsUp => Lines.Sum(line => line.Amount) == TotalOwed;

    public static CardBreakdown For(CardPaymentPicture picture, decimal cardTotalOwed, DateOnly today) =>
        new(
            picture.Statements.FirstOrDefault(statement => statement is { Status: CardStatementStatus.Unpaid, IsShort: true }),
            LinesOf(picture, today).ToList(),
            cardTotalOwed);

    private static IEnumerable<CardBreakdownLine> LinesOf(CardPaymentPicture picture, DateOnly today) =>
        [
            .. ClosedStatementLines(picture),
            .. OfferLines(picture, today),
            .. NewPurchasesLine(picture),
            .. LineWhenNotZero(CardBreakdownLineKind.EarlierStatements, picture.EarlierStatementsOwed),
            .. LineWhenNotZero(CardBreakdownLineKind.Credit, -picture.Credit)
        ];

    private static IEnumerable<CardBreakdownLine> ClosedStatementLines(CardPaymentPicture picture) =>
        picture.Statements
            .Where(statement => statement.Status != CardStatementStatus.Open && statement.StandardOwed != 0m)
            .Select(statement => new CardBreakdownLine(CardBreakdownLineKind.Statement, statement.StandardOwed, statement));

    private static IEnumerable<CardBreakdownLine> OfferLines(CardPaymentPicture picture, DateOnly today) =>
        picture.Offers
            .Where(offer => offer.AmountOwed > 0m)
            .OrderBy(offer => offer.EndDate)
            .ThenBy(offer => offer.Charge.Date)
            .ThenBy(offer => offer.Charge.Id)
            .Select(offer => new CardBreakdownLine(
                CardBreakdownLineKind.Offer, offer.AmountOwed, Offer: offer, DaysLeft: offer.EndDate.DayNumber - today.DayNumber));

    private static IEnumerable<CardBreakdownLine> NewPurchasesLine(CardPaymentPicture picture)
    {
        var open = picture.Statements.Where(statement => statement.Status == CardStatementStatus.Open).ToList();
        return LineWhenNotZero(CardBreakdownLineKind.NewPurchases, open.Sum(statement => statement.StandardOwed), open.FirstOrDefault());
    }

    private static IEnumerable<CardBreakdownLine> LineWhenNotZero(
        CardBreakdownLineKind kind, decimal amount, CardStatementFigures? statement = null) =>
        amount == 0m ? [] : [new(kind, amount, statement)];
}
