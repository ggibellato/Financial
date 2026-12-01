using System;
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
    decimal? TotalReturnNetOfTax = null,
    decimal? NetFlowsSincePrice = null);

public static class HoldingValuationCalculator
{
    public static HoldingValuation Calculate(Asset asset, DateOnly valuationDate)
    {
        var costOfUnitsHeld = OpenPositionCostCalculator.CostOfUnitsHeld(asset);
        var rules = asset.ValuationRules;
        var price = asset.GetPriceAsOf(valuationDate);

        if (price is null)
        {
            return rules.IsClosed(asset)
                ? new HoldingValuation(0m, costOfUnitsHeld, -costOfUnitsHeld, null, MarketStatus.Current, null, null)
                : new HoldingValuation(null, costOfUnitsHeld, null, null, MarketStatus.Unavailable, null, null);
        }

        var marketValue = rules.ValueNow(asset, price);

        return new HoldingValuation(
            marketValue,
            costOfUnitsHeld,
            marketValue - costOfUnitsHeld,
            price.Date,
            rules.StatusOn(price.Date, valuationDate),
            null,
            null,
            NetFlowsSincePrice: rules.NetFlowsAfter(asset, price));
    }

    public static HoldingValuation NotMarkedToMarket(decimal quantity, decimal averagePrice) =>
        new(0m, OpenPositionCostCalculator.CostOfUnitsHeld(quantity, averagePrice), null, null, MarketStatus.Current, null, null);
}
