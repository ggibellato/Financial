using Financial.CashFlow.Application.Interfaces;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Rules;

namespace Financial.CashFlow.Application.Services;

internal static class CardInvestmentWithdrawals
{
    internal static Task<bool> SaveAsync(ICashFlowRepository repository, IEnumerable<Account?> cards, DateOnly today, Func<bool> change)
    {
        var changedCards = cards.OfType<Account>().DistinctBy(card => card.Id).ToList();
        return repository.ApplyAndSaveAsync(() =>
        {
            if (!change())
            {
                return false;
            }

            foreach (var card in changedCards.Where(card => card.TracksPartPayments))
            {
                Sync(repository, card, today);
            }

            return true;
        });
    }

    private static void Sync(ICashFlowRepository repository, Account card, DateOnly today)
    {
        var (expenses, statements, transfers) = CardRecords.Read(repository);
        var potCharges = CardChargeFilter.OpenPotCharges(card, expenses, statements).ToList();
        if (potCharges.Count == 0)
        {
            return;
        }

        var transactions = repository.GetPotTransactions().ToList();
        var accounts = repository.GetAccounts().ToList();
        var withdrawals = potCharges
            .Select(charge => PotOperation.Read(charge.OperationId!.Value, transactions, expenses, accounts))
            .OfType<PotOperation>()
            .ToList();

        var payments = CardPaymentOrder.For(card, expenses, statements, transfers, today).Payments;
        var changes = PotOperation.ChangesToMatch(payments, withdrawals);
        foreach (var entry in changes.ToDelete)
        {
            repository.DeleteExpense(entry.Id);
        }

        foreach (var entry in changes.ToAdd)
        {
            repository.AddExpense(entry);
        }
    }
}
