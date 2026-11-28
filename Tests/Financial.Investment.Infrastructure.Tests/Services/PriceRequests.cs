using Financial.Investment.Application.DTOs;
using Financial.Investment.Domain.Entities;

namespace Financial.Investment.Infrastructure.Tests.Services;

internal static class PriceRequests
{
    public static AssetPriceRequestDTO For(GlobalAssetClass assetClass, ValuationMethod valuationMethod) =>
        new() { Exchange = "BVMF", Ticker = "TEST", AssetClass = assetClass, ValuationMethod = valuationMethod };
}
