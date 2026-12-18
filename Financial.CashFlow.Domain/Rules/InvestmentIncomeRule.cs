using System;
using Financial.Shared.Abstractions.Currencies;

namespace Financial.CashFlow.Domain.Rules;

public static class InvestmentIncomeRule
{
    public const Currency TitheCurrency = Currency.GBP;

    public static bool Counts(DateOnly date, Currency currency, DateOnly? startMonth) =>
        startMonth is { } month && currency == TitheCurrency && date >= new DateOnly(month.Year, month.Month, 1);
}
