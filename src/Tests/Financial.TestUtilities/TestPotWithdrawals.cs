using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Rules;

namespace Financial.TestUtilities;

public static class TestPotWithdrawals
{
    public static PotOperation SeedOnCard(
        StubCashFlowRepository repository, Account card, decimal amount, DateOnly date, DateOnly statementMonth, string description = "Dentist")
    {
        var reserva = repository.EnsureReserva();
        if (reserva.Category is null)
        {
            reserva.SetCategory(Category.Create("Reserva"));
        }

        if (reserva.Pots!.Count == 0)
        {
            reserva.AddPot(Pot.Create("Investimento", 100m));
        }

        var operation = PotWithdrawal.Build(
            reserva, reserva.Pots.First(), amount, date, description, bank: null, Category.Create("Saude"), Guid.NewGuid(), date,
            new PotWithdrawalCard(card, statementMonth, IsPending: false));
        repository.PotTransactions.AddRange(operation.Transactions);
        repository.Expenses.AddRange(operation.Expenses);
        return operation;
    }

    public static Expense SeedRecorded(StubCashFlowRepository repository, PotOperation operation, Account bank, DateOnly date)
    {
        var entry = RecordedEntry(operation, bank, date);
        repository.Expenses.Add(entry);
        return entry;
    }

    public static Expense RecordedEntry(PotOperation operation, Account bank, DateOnly date) =>
        Expense.Create(
            date, operation.Description, -operation.Amount, operation.PotsAccount.Category!, bank, creditCard: null,
            operationId: operation.OperationId, reportingMonth: operation.StatementMonth);

    public static IReadOnlyList<Expense> RecordedIn(StubCashFlowRepository repository) =>
        repository.Expenses.Where(expense => expense is { OperationId: not null, PaymentSourceAccount: not null }).ToList();
}
