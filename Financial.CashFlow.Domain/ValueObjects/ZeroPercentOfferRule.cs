using System;
using Financial.Shared.Abstractions.Money;

namespace Financial.CashFlow.Domain.ValueObjects;

public sealed record ZeroPercentOfferRule
{
    public const decimal MinMinimumPurchase = 0m;
    public const decimal MaxMinimumPurchase = 100_000m;
    public const int MinLengthMonths = 1;
    public const int MaxLengthMonths = 120;
    public const string MinimumPurchaseRangeMessage = "Enter an amount from 0.00 to 100,000.00 with up to 2 decimal places.";
    public const string LengthMonthsRangeMessage = "Enter a number of months from 1 to 120.";

    public decimal MinimumPurchase { get; }
    public int LengthMonths { get; }

    private ZeroPercentOfferRule(decimal minimumPurchase, int lengthMonths)
    {
        MinimumPurchase = minimumPurchase;
        LengthMonths = lengthMonths;
    }

    public static ZeroPercentOfferRule Create(decimal minimumPurchase, int lengthMonths)
    {
        if (minimumPurchase is < MinMinimumPurchase or > MaxMinimumPurchase || MoneyRounding.ToCents(minimumPurchase) != minimumPurchase)
        {
            throw new ArgumentException(MinimumPurchaseRangeMessage);
        }

        if (lengthMonths is < MinLengthMonths or > MaxLengthMonths)
        {
            throw new ArgumentException(LengthMonthsRangeMessage);
        }

        return new(minimumPurchase, lengthMonths);
    }

    public bool Allows(decimal value) => value >= MinimumPurchase;

    public DateOnly DefaultEndDate(DateOnly purchaseDate) => purchaseDate.AddMonths(LengthMonths);
}
