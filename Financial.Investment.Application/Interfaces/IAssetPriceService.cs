using Financial.Investment.Application.DTOs;

namespace Financial.Investment.Application.Interfaces;

public interface IAssetPriceService
{
    AssetPriceDTO GetCurrentPrice(AssetPriceRequestDTO request);

    AssetPriceOnDateDTO GetPriceOnDate(AssetPriceRequestDTO request, DateOnly date);

    AssetPriceSeriesDTO GetPriceSeries(AssetPriceRequestDTO request, IReadOnlyCollection<DateOnly> monthStarts);
}
