using System.Linq;
using Financial.Investment.Domain.Entities;

namespace Financial.Investment.Domain.Rules;

public static class AssetTotalsCalculator
{
    public static (decimal TotalBought, decimal TotalSold, decimal TotalCredits) CalculateTotals(Asset asset)
    {
        decimal totalBought = 0, totalSold = 0;
        foreach (var t in asset.Transactions)
        {
            var (bought, sold) = Classify(t);
            totalBought += bought;
            totalSold += sold;
        }

        var totalCredits = asset.Credits.Sum(c => c.Value);

        return (totalBought, totalSold, totalCredits);
    }

    private static (decimal Bought, decimal Sold) Classify(Transaction transaction) =>
        TransactionTypeEffects.For(transaction.Type) switch
        {
            { WithdrawsAmount: true } => (0m, transaction.Amount.GetValueOrDefault()),
            { Cash: CashEffect.Out } => (-transaction.NetCash, 0m),
            { Cash: CashEffect.In } => (0m, transaction.NetCash),
            _ => (0m, 0m)
        };

    public static (decimal Bought, decimal Sold) ClassifyNetCash(Transaction.TransactionType type, decimal netCash) =>
        TransactionTypeEffects.For(type).Cash switch
        {
            CashEffect.Out => (-netCash, 0m),
            CashEffect.In => (0m, netCash),
            _ => (0m, 0m)
        };
}
