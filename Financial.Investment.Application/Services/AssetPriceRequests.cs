using Financial.Investment.Application.DTOs;
using Financial.Investment.Domain.Entities;

namespace Financial.Investment.Application.Services;

internal static class AssetPriceRequests
{
    public static AssetPriceRequestDTO For(Asset asset, string brokerName, string portfolioName, string assetName) =>
        DescribeWith(asset, new AssetPriceRequestDTO
        {
            Exchange = asset.Exchange,
            Ticker = asset.Ticker,
            BrokerName = brokerName,
            PortfolioName = portfolioName,
            AssetName = assetName
        });

    /// <summary>
    /// Once the asset is resolved, its own class and name are authoritative. The caller's values
    /// are a copy that drifts: the portfolio grid sends the stored class while the asset page
    /// sends a label from a front-end table, so the same asset could be priced two different ways
    /// depending on which screen asked.
    /// </summary>
    public static AssetPriceRequestDTO DescribeWith(Asset asset, AssetPriceRequestDTO request) =>
        new()
        {
            Exchange = request.Exchange,
            Ticker = request.Ticker,
            AssetClass = asset.Class,
            ValuationMethod = asset.ValuationMethod,
            CvmFundCnpj = asset.IsPricedFromCvm ? asset.Cnpj : null,
            BrokerName = request.BrokerName,
            Name = string.IsNullOrWhiteSpace(request.Name) ? asset.Name : request.Name,
            PortfolioName = request.PortfolioName,
            AssetName = request.AssetName
        };
}
