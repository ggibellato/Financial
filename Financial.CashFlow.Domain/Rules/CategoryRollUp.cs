using System;
using System.Collections.Generic;
using System.Linq;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;

namespace Financial.CashFlow.Domain.Rules;

public sealed record CategoryTotal(Category Category, decimal Direct, decimal Total);

public static class CategoryRollUp
{
    public static IReadOnlyList<CategoryTotal> For(IEnumerable<Expense> expenses)
    {
        var totals = new Dictionary<Guid, CategoryTotal>();
        foreach (var expense in expenses)
        {
            Add(totals, expense.Category, expense.Value, expense.Value);
            for (var ancestor = expense.Category.Parent; ancestor is not null; ancestor = ancestor.Parent)
            {
                Add(totals, ancestor, 0m, expense.Value);
            }
        }

        return CategoryTreeOrder.Of(totals.Values.Select(total => total.Category))
            .Select(category => totals[category.Id])
            .ToList();
    }

    private static void Add(Dictionary<Guid, CategoryTotal> totals, Category category, decimal direct, decimal total)
    {
        var current = totals.GetValueOrDefault(category.Id) ?? new CategoryTotal(category, 0m, 0m);
        totals[category.Id] = current with { Direct = current.Direct + direct, Total = current.Total + total };
    }
}
