using Financial.Shared.Abstractions.Currencies;

namespace Financial.CashFlow.Application.Models;

public sealed record InvestmentIncome(DateOnly Date, decimal NetAmount, Currency Currency);
