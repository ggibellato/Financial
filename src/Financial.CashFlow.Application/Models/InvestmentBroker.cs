using Financial.Shared.Abstractions.Currencies;

namespace Financial.CashFlow.Application.Models;

public sealed record InvestmentPortfolio(string Name, bool IsHistoric);

public sealed record InvestmentBroker(string Name, Currency Currency, IReadOnlyList<InvestmentPortfolio> Portfolios);
