using Financial.Investment.Application.DTOs;

namespace Financial.Investment.Application.Interfaces;

public interface IAssetPriceService
{
    bool SupportsCurrentPrice(AssetPriceRequestDTO request);

    AssetPriceDTO GetCurrentPrice(AssetPriceRequestDTO request);

    AssetQuoteOnDate GetPriceOnDate(AssetPriceRequestDTO request, DateOnly date);

    AssetPriceSeriesDTO GetPriceSeries(AssetPriceRequestDTO request, IReadOnlyCollection<DateOnly> monthStarts);
}
