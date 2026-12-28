using System.Globalization;
using Financial.CashFlow.Application.Models;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Currencies;

namespace Financial.CashFlow.Application.Services;

internal static class AssetSuggestionText
{
    private const int RecentPriceDays = 7;

    internal static string Balance(Account account, DateOnly date) => $"{account.Name} balance on {Written(date)}";

    internal static string BalanceStartsLater(Account account) =>
        $"{account.Name}'s balance starts on {Written(account.OpeningBalance!.StartDate)}.";

    internal static string Holdings(BrokerPortfolios source, BrokerHoldings holdings, DateOnly date)
    {
        var portfolios = holdings.ChosenPortfoliosHeld < holdings.PortfoliosHeld
            ? $" ({holdings.ChosenPortfoliosHeld} of {holdings.PortfoliosHeld} portfolios)"
            : string.Empty;
        var oldestPrice = holdings.OldestPriceDate is { } priceDate && date.DayNumber - priceDate.DayNumber > RecentPriceDays
            ? $", oldest price {Written(priceDate)}"
            : string.Empty;
        return $"{source.Name} holdings{portfolios} on {Written(date)}{oldestPrice}";
    }

    internal static string? SourceMissing(BrokerPortfolios source, Currency currency, IReadOnlyList<InvestmentBroker> brokers)
    {
        var named = brokers.Where(broker => broker.Name == source.Name).ToList();
        if (named.Count == 0)
        {
            return $"{source.Name} no longer exists.";
        }

        if (named.Find(broker => broker.Currency == currency) is not { } inCurrency)
        {
            return $"{source.Name} isn't in {currency}.";
        }

        var missing = source.Portfolios.Except(inCurrency.Portfolios.Select(portfolio => portfolio.Name)).FirstOrDefault();
        return missing is null ? null : $"{source.Name}'s portfolio {missing} no longer exists.";
    }

    internal static string NoValue(BrokerPortfolios source, BrokerHoldings holdings, DateOnly date)
    {
        if (holdings.AssetsWithoutPrice is { Count: > 0 } assets)
        {
            return $"no price for {assets[0]}{AndOthers(assets.Count - 1)} on or before {Written(date)}.";
        }

        var holder = holdings.PortfoliosHeld > 0 ? $"{source.Name}'s chosen portfolios" : source.Name;
        return $"{holder} held nothing on {Written(date)}.";
    }

    private static string AndOthers(int count) => count switch
    {
        0 => string.Empty,
        1 => " and 1 other",
        _ => $" and {count} others"
    };

    private static string Written(DateOnly date) => date.ToString("d MMM yyyy", CultureInfo.InvariantCulture);
}
