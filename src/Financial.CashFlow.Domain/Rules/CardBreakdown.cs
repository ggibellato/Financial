using System;
using System.Collections.Generic;
using System.Linq;

namespace Financial.CashFlow.Domain.Rules;

public sealed record CardBreakdownLine(
    CardPaymentLineKind Kind,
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
            LinesOf(picture, today),
            cardTotalOwed);

    private static IReadOnlyList<CardBreakdownLine> LinesOf(CardPaymentPicture picture, DateOnly today) =>
        [
            .. ClosedStatementLines(picture),
            .. OfferLines(picture, today),
            .. NewPurchasesLine(picture),
            .. LineWhenNotZero(CardPaymentLineKind.EarlierStatements, picture.EarlierStatementsOwed),
            .. LineWhenNotZero(CardPaymentLineKind.Credit, -picture.Credit)
        ];

    private static IEnumerable<CardBreakdownLine> ClosedStatementLines(CardPaymentPicture picture) =>
        picture.Statements
            .Where(statement => statement.Status != CardStatementStatus.Open && statement.StandardOwed != 0m)
            .Select(statement => new CardBreakdownLine(CardPaymentLineKind.Statement, statement.StandardOwed, statement));

    private static IEnumerable<CardBreakdownLine> OfferLines(CardPaymentPicture picture, DateOnly today) =>
        picture.Offers
            .Where(offer => offer.AmountOwed > 0m)
            .Select(offer => new CardBreakdownLine(
                CardPaymentLineKind.Offer, offer.AmountOwed, Offer: offer, DaysLeft: offer.EndDate.DayNumber - today.DayNumber));

    private static IEnumerable<CardBreakdownLine> NewPurchasesLine(CardPaymentPicture picture)
    {
        var open = picture.Statements.Where(statement => statement.Status == CardStatementStatus.Open).ToList();
        return LineWhenNotZero(CardPaymentLineKind.NewPurchases, open.Sum(statement => statement.StandardOwed), open.FirstOrDefault());
    }

    private static IEnumerable<CardBreakdownLine> LineWhenNotZero(
        CardPaymentLineKind kind, decimal amount, CardStatementFigures? statement = null) =>
        amount == 0m ? [] : [new(kind, amount, statement)];
}
