using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Interfaces;

namespace Financial.Api.Tests.Access;

internal sealed class FixedMarketData : IAssetPriceService, IDividendService
{
    private const decimal Price = 10.5m;

    public bool SupportsCurrentPrice(AssetPriceRequestDTO request) => true;

    public AssetPriceDTO GetCurrentPrice(AssetPriceRequestDTO request) =>
        new() { Exchange = request.Exchange, Ticker = request.Ticker, Price = Price };

    public AssetQuoteOnDate GetPriceOnDate(AssetPriceRequestDTO request, DateOnly date) => new(null, null);

    public AssetPriceSeriesDTO GetPriceSeries(AssetPriceRequestDTO request, IReadOnlyCollection<DateOnly> monthStarts) => new();

    public IReadOnlyList<DividendHistoryItemDTO> GetDividendHistory(DividendLookupRequestDTO request) => [];

    public DividendSummaryDTO GetDividendSummary(DividendLookupRequestDTO request) =>
        new() { Exchange = request.Exchange, Ticker = request.Ticker, Name = "Sample Asset", History = [], YearTotals = [] };
}
