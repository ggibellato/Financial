using System;
using System.Collections.Generic;
using Financial.Investment.Domain.Entities;

namespace Financial.Investment.Domain.Rules;

public static class PositionReplay
{
    public static decimal ApplyTransactionToQuantity(decimal quantity, Transaction transaction) =>
        TransactionTypeEffects.For(transaction.Type).Quantity switch
        {
            QuantityEffect.Increase => quantity + transaction.Quantity,
            QuantityEffect.Decrease => quantity - transaction.Quantity,
            _ => quantity
        };

    // Shared by every average-cost position replay (a running "as of" preview and sale cost-basis
    // calculation both need the same quantity/average-price fold); stopBefore lets a caller cut the
    // replay short instead of always walking the whole sequence.
    public static (decimal Quantity, decimal AveragePrice) ReplayAveragePosition(
        IEnumerable<Transaction> transactions, Func<Transaction, bool>? stopBefore = null)
    {
        var quantity = 0m;
        var averagePrice = 0m;

        foreach (var transaction in TransactionReplayOrder.Sort(transactions))
        {
            if (stopBefore is not null && stopBefore(transaction))
            {
                break;
            }

            if (TransactionTypeEffects.For(transaction.Type).Quantity == QuantityEffect.Increase)
            {
                averagePrice = AverageCostReplay.Apply(quantity, averagePrice, transaction);
            }

            quantity = ApplyTransactionToQuantity(quantity, transaction);
        }

        return (quantity, averagePrice);
    }
}
