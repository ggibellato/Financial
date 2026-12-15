using System;
using System.Collections.Generic;
using System.Linq;

namespace Financial.CashFlow.Domain.Rules;

public enum CardWarningKind
{
    Overdue,
    MinimumAtRisk,
    EndedUnpaid,
    DueSoon,
    EndingSoon
}

public sealed record CardWarning(
    CardWarningKind Kind,
    DateOnly Date,
    decimal Amount,
    CardStatementFigures? Statement = null,
    CardOfferFigures? Offer = null,
    bool MinimumMissed = false,
    bool HasOpenOffer = false);

public static class CardWarnings
{
    public const int DueSoonDays = 7;
    public const int MinimumAtRiskDays = 3;

    public static IReadOnlyList<CardWarning> For(CardPaymentPicture picture, decimal totalOwed, DateOnly today)
    {
        var hasOpenOffer = picture.Offers.Any(offer => offer.IsOpen);
        return OverdueWarning(picture, totalOwed, hasOpenOffer)
            .Concat(UnpaidStatementWarnings(picture, hasOpenOffer, today))
            .Concat(OfferWarnings(picture))
            .OrderBy(warning => warning.Kind)
            .ThenBy(warning => warning.Date)
            .ToList();
    }

    private static IEnumerable<CardWarning> OverdueWarning(CardPaymentPicture picture, decimal totalOwed, bool hasOpenOffer)
    {
        var overdue = picture.Statements
            .Where(statement => statement.Status == CardStatementStatus.Overdue)
            .OrderBy(statement => statement.DueDate!.Date)
            .ToList();
        var amount = Math.Min(overdue.Sum(statement => statement.AmountToPay), totalOwed);
        return amount <= 0m
            ? []
            : [
                new(
                    CardWarningKind.Overdue,
                    overdue[0].DueDate!.Date,
                    amount,
                    overdue[0],
                    MinimumMissed: overdue.Any(statement => statement.MinimumStillToPay > 0m),
                    HasOpenOffer: hasOpenOffer)
            ];
    }

    private static IEnumerable<CardWarning> UnpaidStatementWarnings(CardPaymentPicture picture, bool hasOpenOffer, DateOnly today)
    {
        foreach (var statement in picture.Statements.Where(statement => statement.Status == CardStatementStatus.Unpaid))
        {
            if (statement.DueDate is not { } due || due.Date > today.AddDays(DueSoonDays))
            {
                continue;
            }

            yield return hasOpenOffer && statement.MinimumStillToPay > 0m && due.Date <= today.AddDays(MinimumAtRiskDays)
                ? new(
                    CardWarningKind.MinimumAtRisk,
                    due.Date,
                    Math.Min(statement.MinimumStillToPay, statement.AmountToPay),
                    statement,
                    HasOpenOffer: true)
                : new(CardWarningKind.DueSoon, due.Date, statement.AmountToPay, statement);
        }
    }

    private static IEnumerable<CardWarning> OfferWarnings(CardPaymentPicture picture)
    {
        foreach (var offer in picture.Offers)
        {
            CardWarningKind? kind = offer.Status switch
            {
                CardOfferStatus.EndedUnpaid => CardWarningKind.EndedUnpaid,
                CardOfferStatus.EndingSoon => CardWarningKind.EndingSoon,
                _ => null
            };
            if (kind is { } offerKind)
            {
                yield return new(offerKind, offer.EndDate, offer.AmountOwed, Offer: offer);
            }
        }
    }
}
