using Financial.CashFlow.Application.Interfaces;

namespace Financial.CashFlow.Application.Services;

internal static class AccountReferenceReader
{
    internal static HashSet<Guid> ReferencedAccountIds(ICashFlowRepository repository) => [.. References(repository)];

    internal static bool IsReferenced(ICashFlowRepository repository, Guid accountId) =>
        References(repository).Contains(accountId);

    private static IEnumerable<Guid> References(ICashFlowRepository repository)
    {
        foreach (var adjustment in repository.GetBalanceAdjustments())
        {
            yield return adjustment.Account.Id;
        }
        foreach (var payment in repository.GetExternalPayments())
        {
            yield return payment.Account.Id;
        }
        foreach (var income in repository.GetIncomes())
        {
            if (income.Account is not null)
            {
                yield return income.Account.Id;
            }
            if (income.PotsAccount is not null)
            {
                yield return income.PotsAccount.Id;
            }
        }
        foreach (var expense in repository.GetExpenses())
        {
            if (expense.PaymentSourceAccount is not null)
            {
                yield return expense.PaymentSourceAccount.Id;
            }
            if (expense.CreditCard is not null)
            {
                yield return expense.CreditCard.Id;
            }
        }
        foreach (var statement in repository.GetCardStatements())
        {
            yield return statement.CreditCard.Id;
        }
        foreach (var investmentAccount in repository.GetInvestmentAccounts())
        {
            if (investmentAccount.CreditCard is not null)
            {
                yield return investmentAccount.CreditCard.Id;
            }
            if (investmentAccount.PotsAccount is not null)
            {
                yield return investmentAccount.PotsAccount.Id;
            }
            if (investmentAccount.SavingsAccount is not null)
            {
                yield return investmentAccount.SavingsAccount.Id;
            }
        }
        foreach (var line in repository.GetAssetLines())
        {
            if (line.SourceAccount is not null)
            {
                yield return line.SourceAccount.Id;
            }
        }
        foreach (var incomeSource in repository.GetIncomeSources())
        {
            if (incomeSource.PotsAccount is not null)
            {
                yield return incomeSource.PotsAccount.Id;
            }
        }
        foreach (var transfer in repository.GetTransfers())
        {
            yield return transfer.SourceAccount.Id;
            yield return transfer.DestinationAccount.Id;
        }
        foreach (var entry in repository.GetSettlementTransactions())
        {
            yield return entry.Account.Id;
        }
        foreach (var potsOwner in repository.GetAccounts().Where(account => account.Pots is { Count: > 0 }))
        {
            yield return potsOwner.Id;
        }
    }
}
