using Financial.CashFlow.Application.Interfaces;
using Financial.CashFlow.Application.Models;

namespace Financial.TestUtilities;

public sealed class StubInvestmentIncomeReader : IInvestmentIncomeReader
{
    public List<InvestmentIncome> Incomes { get; } = [];
    public List<(DateOnly From, DateOnly To)> Calls { get; } = [];

    public IReadOnlyList<InvestmentIncome> GetIncome(DateOnly from, DateOnly to)
    {
        Calls.Add((from, to));
        return Incomes.Where(income => income.Date >= from && income.Date <= to).ToList();
    }
}
