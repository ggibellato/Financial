using System;
using System.Collections.Generic;
using System.Linq;
using Financial.Investment.Domain.Entities;

namespace Financial.Investment.Domain.Rules;

public sealed record FundPosition(decimal Quantity, decimal AverageCost, decimal SituationValue)
{
    public static FundPosition Empty { get; } = new(0m, 0m, 0m);
}

public static class FundPositionCalculator
{
    public static FundPosition On(IEnumerable<Transaction> transactions, DateOnly date)
    {
        var quantity = 0m;
        var averageCost = 0m;
        var lastDay = date.ToDateTime(TimeOnly.MaxValue);

        foreach (var transaction in TransactionReplayOrder.Sort(transactions.Where(t => t.Date <= lastDay)))
        {
            if (TransactionTypeEffects.For(transaction.Type).Quantity == QuantityEffect.Increase)
            {
                averageCost = AverageCostReplay.Blend(quantity, averageCost, transaction.Quantity, transaction.UnitPrice * transaction.Quantity);
            }

            quantity += TransactionTypeEffects.SignedQuantity(transaction);
            if (quantity <= 0m)
            {
                quantity = 0m;
                averageCost = 0m;
            }
        }

        return quantity == 0m
            ? FundPosition.Empty
            : new FundPosition(quantity, averageCost, Math.Round(quantity * averageCost, 2, MidpointRounding.AwayFromZero));
    }
}
