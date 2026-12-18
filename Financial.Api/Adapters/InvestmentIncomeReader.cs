using Financial.CashFlow.Application.Interfaces;
using Financial.CashFlow.Application.Models;
using Financial.Investment.Application.Interfaces;

namespace Financial.Api.Adapters;

public sealed class InvestmentIncomeReader : IInvestmentIncomeReader
{
    private readonly ICreditQueryService _creditQueryService;

    public InvestmentIncomeReader(ICreditQueryService creditQueryService)
    {
        _creditQueryService = creditQueryService ?? throw new ArgumentNullException(nameof(creditQueryService));
    }

    public IReadOnlyList<InvestmentIncome> GetIncome(DateOnly from, DateOnly to) =>
        _creditQueryService.GetTitheCreditsBetween(from, to)
            .Select(credit => new InvestmentIncome(credit.Date, credit.NetAmount, credit.Currency))
            .ToList();
}
