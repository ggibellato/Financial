using System;
using System.Collections.Generic;
using Financial.Investment.Domain.Entities;
using Financial.Shared.Abstractions.Currencies;

namespace Financial.Investment.Domain.Rules;

public sealed record ValueOnDate(decimal? Value, DateOnly? OldestPriceDate, IReadOnlyList<string> AssetsWithoutPrice);

public static class ValueOnDateCalculator
{
    public static ValueOnDate Calculate(IEnumerable<Asset> heldAssets, Currency currency, DateOnly date)
    {
        var value = 0m;
        DateOnly? oldestPriceDate = null;
        var withoutPrice = new List<string>();

        foreach (var asset in heldAssets)
        {
            if (PriceOn(asset, currency, date) is not { } price)
            {
                withoutPrice.Add(asset.Name);
                continue;
            }

            value += asset.ValuationRules.ValueOn(asset, price, date);
            oldestPriceDate = oldestPriceDate < price.Date ? oldestPriceDate : price.Date;
        }

        var isComplete = withoutPrice.Count == 0 && oldestPriceDate is not null;
        return new ValueOnDate(isComplete ? value : null, oldestPriceDate, withoutPrice);
    }

    private static AssetPriceSnapshot? PriceOn(Asset asset, Currency currency, DateOnly date) =>
        asset.GetPriceAsOf(date) is { } price && IsIn(currency, price) ? price : null;

    private static bool IsIn(Currency currency, AssetPriceSnapshot price) =>
        string.IsNullOrEmpty(price.Currency) || string.Equals(price.Currency, currency.ToString(), StringComparison.OrdinalIgnoreCase);
}
