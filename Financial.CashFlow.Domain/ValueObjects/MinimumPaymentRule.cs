using System;
using Financial.Shared.Abstractions.Money;

namespace Financial.CashFlow.Domain.ValueObjects;

public sealed record MinimumPaymentRule
{
    public const decimal MinPercentage = 0.01m;
    public const decimal MaxPercentage = 100m;
    public const decimal MinLowestAmount = 0m;
    public const decimal MaxLowestAmount = 10_000m;
    public const string PercentageRangeMessage = "Enter a percentage from 0.01 to 100 with up to 2 decimal places, or leave it empty.";
    public const string AmountRangeMessage = "Enter an amount from 0.00 to 10,000.00 with up to 2 decimal places.";

    public decimal? Percentage { get; }
    public decimal LowestAmount { get; }

    private MinimumPaymentRule(decimal? percentage, decimal lowestAmount)
    {
        Percentage = percentage;
        LowestAmount = lowestAmount;
    }

    public static MinimumPaymentRule Create(decimal? percentage, decimal lowestAmount)
    {
        if (percentage is { } value && (value is < MinPercentage or > MaxPercentage || MoneyRounding.ToCents(value) != value))
        {
            throw new ArgumentException(PercentageRangeMessage);
        }

        EnsureAmountInRange(lowestAmount);
        return new(percentage, lowestAmount);
    }

    public static void EnsureAmountInRange(decimal amount)
    {
        if (amount is < MinLowestAmount or > MaxLowestAmount || MoneyRounding.ToCents(amount) != amount)
        {
            throw new ArgumentException(AmountRangeMessage);
        }
    }

    public decimal Estimate(decimal statementBalance)
    {
        if (statementBalance <= 0m)
        {
            return 0m;
        }

        var fromPercentage = Percentage is { } percentage ? RoundUpToPenny(statementBalance * percentage / 100m) : 0m;
        return Math.Min(Math.Max(LowestAmount, fromPercentage), statementBalance);
    }

    private static decimal RoundUpToPenny(decimal amount) => Math.Ceiling(amount * 100m) / 100m;
}
