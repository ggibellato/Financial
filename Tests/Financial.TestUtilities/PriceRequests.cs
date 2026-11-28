using Financial.Investment.Application.DTOs;
using Financial.Investment.Domain.Entities;

namespace Financial.TestUtilities;

public static class PriceRequests
{
    public static AssetPriceRequestDTO For(GlobalAssetClass assetClass, ValuationMethod valuationMethod) =>
        new() { Exchange = "BVMF", Ticker = "TEST", AssetClass = assetClass, ValuationMethod = valuationMethod };
}
