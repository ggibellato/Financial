using Financial.Investment.Application.DTOs;
using Financial.Investment.Domain.Entities;

namespace Financial.Investment.Application.Services;

internal static class BrokerBreakdownBuilder
{
    internal static IReadOnlyList<PortfolioBreakdownItemDTO> Build(Broker broker, Func<Asset, decimal> investedSelector, Func<Asset, decimal?> marketValueSelector)
    {
        return broker.Portfolios
            .Select(p => BuildPortfolioBreakdown(p, investedSelector, marketValueSelector))
            .Where(p => p.Assets.Count > 0)
            .OrderBy(p => p.PortfolioName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    private static PortfolioBreakdownItemDTO BuildPortfolioBreakdown(Portfolio portfolio, Func<Asset, decimal> investedSelector, Func<Asset, decimal?> marketValueSelector)
    {
        var assets = portfolio.Assets
            .Select(a => BuildAssetBreakdown(a, investedSelector, marketValueSelector))
            .Where(a => a.TotalInvested > 0)
            .OrderBy(a => a.AssetName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        return new PortfolioBreakdownItemDTO
        {
            PortfolioName = portfolio.Name,
            ArcaBucket = portfolio.ArcaBucket,
            TotalInvested = assets.Sum(a => a.TotalInvested),
            MarketValue = assets.All(a => a.MarketValue is null) ? null : assets.Sum(a => a.MarketValue),
            Assets = assets,
        };
    }

    private static AssetBreakdownItemDTO BuildAssetBreakdown(
        Asset asset, Func<Asset, decimal> investedSelector, Func<Asset, decimal?> marketValueSelector) =>
        new()
        {
            AssetName = asset.Name,
            TotalInvested = investedSelector(asset),
            MarketValue = marketValueSelector(asset),
            Segment = asset.Segment,
        };
}
