using System;
using System.Collections.Generic;
using Financial.Investment.Domain.Entities;
using Financial.Shared.Abstractions.Money;

namespace Financial.Investment.Domain.Rules;

public sealed record WithdrawalCost(decimal InvestedBefore, decimal CostRemoved);

public sealed record ProportionalCostLedger(
    decimal Invested,
    IReadOnlyDictionary<Guid, WithdrawalCost> Withdrawals,
    Transaction? FirstWithdrawalWithoutDeposit);

public static class ProportionalCostCalculator
{
    public static ProportionalCostLedger Replay(IEnumerable<Transaction> transactions)
    {
        var invested = 0m;
        var hasDeposit = false;
        Transaction? firstWithoutDeposit = null;
        var withdrawals = new Dictionary<Guid, WithdrawalCost>();

        foreach (var transaction in TransactionReplayOrder.Sort(transactions))
        {
            switch (transaction.Type)
            {
                case Transaction.TransactionType.Deposit:
                    invested = AfterDeposit(invested, transaction);
                    hasDeposit = true;
                    break;

                case Transaction.TransactionType.Withdrawal:
                    if (!hasDeposit)
                    {
                        firstWithoutDeposit ??= transaction;
                    }

                    var cost = CostOf(invested, transaction);
                    withdrawals[transaction.Id] = new WithdrawalCost(invested, cost);
                    invested -= cost;
                    break;
            }
        }

        return new ProportionalCostLedger(invested, withdrawals, firstWithoutDeposit);
    }

    public static decimal AfterDeposit(decimal invested, Transaction deposit) => invested + (deposit.Amount ?? 0m) + deposit.Fees;

    public static decimal CostOf(decimal investedBefore, Transaction withdrawal) =>
        CostRemoved(investedBefore, withdrawal.Amount ?? 0m, withdrawal.BalanceBefore ?? 0m);

    public static decimal CostRemoved(decimal investedBefore, decimal amount, decimal balanceBefore) =>
        amount >= balanceBefore
            ? investedBefore
            : MoneyRounding.ToCents(investedBefore * amount / balanceBefore);

    public static RealisedGain RealisedGainFor(Transaction withdrawal, WithdrawalCost cost, DateTimeOffset createdAt) =>
        RealisedGain.Create(
            withdrawal.Id,
            withdrawal.Date,
            CostBasisMethod.ProportionalCost,
            [new RealisedGainLot(null, 1m, cost.CostRemoved)],
            0m,
            withdrawal.NetCash,
            withdrawal.Currency,
            TaxYearCalculator.Calculate(withdrawal.Date, withdrawal.Currency.ToString()),
            createdAt);
}
