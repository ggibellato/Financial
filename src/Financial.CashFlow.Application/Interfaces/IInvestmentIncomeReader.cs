using Financial.CashFlow.Application.Models;

namespace Financial.CashFlow.Application.Interfaces;

public interface IInvestmentIncomeReader
{
    IReadOnlyList<InvestmentIncome> GetIncome(DateOnly from, DateOnly to);
}
