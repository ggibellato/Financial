using Financial.Investment.Application.DTOs;

namespace Financial.Investment.Application.Interfaces;

public interface IPriceCheckService
{
    IReadOnlyList<PriceCheckAssetDTO> GetAssets();

    PriceCheckQuoteDTO ReadPrice(string brokerName, string portfolioName, string assetName);

    Task<SaveCheckedPricesResultDTO> SavePricesAsync(SaveCheckedPricesDTO request);
}
