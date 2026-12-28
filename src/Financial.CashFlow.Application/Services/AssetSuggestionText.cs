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

    internal static string? BrokenLink(BrokerPortfolios source, Currency currency, BrokerLinkStatus status) => status switch
    {
        { BrokerExists: false } => $"{source.Name} no longer exists.",
        { IsInCurrency: false } => $"{source.Name} isn't in {currency}.",
        { MissingPortfolios: [var missing, ..] } => $"{source.Name}'s portfolio {missing} no longer exists.",
        _ => null
    };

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
