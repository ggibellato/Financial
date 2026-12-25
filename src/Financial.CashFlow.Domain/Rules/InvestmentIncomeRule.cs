using Financial.Shared.Abstractions.Currencies;

namespace Financial.CashFlow.Domain.Rules;

public static class InvestmentIncomeRule
{
    private const Currency TitheCurrency = Currency.GBP;

    public static bool Counts(Currency currency) => currency == TitheCurrency;
}
