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
                DeleteRecordedNoLongerCovered(repository, card, today);
            }

            return true;
        });
    }

    private static void DeleteRecordedNoLongerCovered(ICashFlowRepository repository, Account card, DateOnly today)
    {
        var (expenses, statements, transfers) = CardRecords.Read(repository);
        var openCharges = CardChargeFilter.ChargesFor(expenses, card).Where(charge => !CardChargeFilter.IsOnPaidStatement(charge, statements));
        var recorded = RecordedInvestmentWithdrawals.Of(openCharges, expenses);
        if (recorded.Count == 0)
        {
            return;
        }

        var picture = CardPaymentOrder.For(card, expenses, statements, transfers, today);
        foreach (var entry in recorded.Where(entry => !picture.CoversWithdrawal(entry.OperationId!.Value)))
        {
            repository.DeleteExpense(entry.Id);
        }
    }
}
