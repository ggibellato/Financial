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
        var status = BrokerLinkStatus.Of(source, currency, brokers);
        var linked = current is not null && current.Currency == currency && current.SourceBroker?.Name == source.Name ? current.SourceBroker : null;

        if (linked is null && !status.BrokerExists)
        {
            throw new ArgumentException($"Broker '{source.Name}' is not recognized.");
        }

        if (linked is null && !status.IsInCurrency)
        {
            throw new ArgumentException($"{source.Name} isn't in {currency}.");
        }

        if (status.MissingPortfolios.Except(linked?.Portfolios ?? []).ToList() is [var unknown, ..])
        {
            throw new ArgumentException($"{source.Name} has no portfolio '{unknown}'.");
        }

        return source;
    }
}
