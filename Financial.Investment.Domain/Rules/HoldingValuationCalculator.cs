using System;
using System.Linq;
using Financial.Investment.Domain.Entities;

namespace Financial.Investment.Domain.Rules;

public sealed record HoldingValuation(
    decimal? MarketValue,
    decimal CostOfUnitsHeld,
    decimal? UnrealisedGain,
    DateOnly? PriceAsOfDate,
    MarketStatus MarketStatus,
    decimal? PriceOnlyReturn,
    decimal? TotalReturn,
    decimal? TotalReturnNetOfTax = null);

public static class HoldingValuationCalculator
{
    public static HoldingValuation Calculate(Asset asset, DateOnly valuationDate)
    {
        var costOfUnitsHeld = OpenPositionCostCalculator.CostOfUnitsHeld(asset.Quantity, asset.AveragePrice);
        var rules = asset.ValuationRules;
        var price = asset.GetPriceAsOf(valuationDate);

        if (price is null)
        {
            return asset.Quantity == 0m && !rules.ForBalanceHoldings
                ? new HoldingValuation(0m, costOfUnitsHeld, -costOfUnitsHeld, null, MarketStatus.Current, null, null)
                : new HoldingValuation(null, costOfUnitsHeld, null, null, MarketStatus.Unavailable, null, null);
        }

        var marketValue = rules.ValueOn(asset, price, LatestOf(valuationDate, asset));

        return new HoldingValuation(
            marketValue,
            costOfUnitsHeld,
            marketValue - costOfUnitsHeld,
            price.Date,
            rules.StatusOn(price.Date, valuationDate),
            null,
            null);
    }

    private static DateOnly LatestOf(DateOnly valuationDate, Asset asset) =>
        asset.Transactions.Count == 0
            ? valuationDate
            : new[] { valuationDate, DateOnly.FromDateTime(asset.Transactions.Max(transaction => transaction.Date)) }.Max();

    public static HoldingValuation NotMarkedToMarket(decimal quantity, decimal averagePrice) =>
        new(0m, OpenPositionCostCalculator.CostOfUnitsHeld(quantity, averagePrice), null, null, MarketStatus.Current, null, null);
}
