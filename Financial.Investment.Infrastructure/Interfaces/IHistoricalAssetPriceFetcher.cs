using Financial.Investment.Application.DTOs;

namespace Financial.Investment.Infrastructure.Interfaces;

public interface IHistoricalAssetPriceFetcher : IAssetPriceFetcher
{
    AssetPriceOnDateDTO GetPriceOnDate(AssetPriceRequestDTO request, DateOnly date);

    AssetPriceSeriesDTO GetPriceSeries(AssetPriceRequestDTO request, IReadOnlyCollection<DateOnly> monthStarts);
}
