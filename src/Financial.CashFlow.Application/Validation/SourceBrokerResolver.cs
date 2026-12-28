using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Models;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Currencies;

namespace Financial.CashFlow.Application.Validation;

internal static class SourceBrokerResolver
{
    internal static BrokerPortfolios Resolve(
        IReadOnlyList<InvestmentBroker> brokers, AssetLineSourceBrokerDTO request, Currency currency, AssetLine? current)
    {
        var source = BrokerPortfolios.Create(request.Name, request.Portfolios);
        var linked = current?.SourceBroker is { } saved && saved.Name == source.Name ? saved : null;
        var offered = brokers.Where(broker => broker.Name == source.Name).ToList();

        if (linked is null || current!.Currency != currency)
        {
            EnsureBrokerIsIn(currency, source.Name, offered);
        }

        EnsurePortfoliosExist(source, source.Portfolios.Except(linked?.Portfolios ?? []), offered.Find(broker => broker.Currency == currency));
        return source;
    }

    private static void EnsureBrokerIsIn(Currency currency, string brokerName, IReadOnlyCollection<InvestmentBroker> offered)
    {
        if (offered.Count == 0)
        {
            throw new ArgumentException($"Broker '{brokerName}' is not recognized.");
        }

        if (offered.All(broker => broker.Currency != currency))
        {
            throw new ArgumentException($"{brokerName} isn't in {currency}.");
        }
    }

    private static void EnsurePortfoliosExist(BrokerPortfolios source, IEnumerable<string> newPortfolios, InvestmentBroker? broker)
    {
        var known = broker?.Portfolios.Select(portfolio => portfolio.Name) ?? [];
        if (newPortfolios.Except(known).FirstOrDefault() is { } unknown)
        {
            throw new ArgumentException($"{source.Name} has no portfolio '{unknown}'.");
        }
    }
}
