using System.Collections.Generic;
using System.Linq;
using Financial.CashFlow.Domain.Entities.Transactions;

namespace Financial.CashFlow.Domain.Rules;

public static class RecordedInvestmentWithdrawals
{
    public static IReadOnlyList<Expense> Of(IEnumerable<Expense> cardCharges, IEnumerable<Expense> expenses)
    {
        var operationIds = cardCharges.Select(charge => charge.OperationId).Where(id => id is not null).ToHashSet();
        return expenses.Where(expense => expense.PaymentSourceAccount is not null && operationIds.Contains(expense.OperationId)).ToList();
    }
}
