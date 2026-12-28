using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Currencies;

namespace Financial.CashFlow.Application.Models;

internal sealed record BrokerLinkStatus(bool BrokerExists, bool IsInCurrency, IReadOnlyList<string> MissingPortfolios)
{
    internal static BrokerLinkStatus Of(BrokerPortfolios source, Currency currency, IReadOnlyList<InvestmentBroker> brokers)
    {
        var named = brokers.Where(broker => broker.Name == source.Name).ToList();
        var inCurrency = named.Find(broker => broker.Currency == currency);
        var known = inCurrency?.Portfolios.Select(portfolio => portfolio.Name) ?? [];
        return new BrokerLinkStatus(named.Count > 0, inCurrency is not null, source.Portfolios.Except(known).ToList());
    }
}
