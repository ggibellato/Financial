using Financial.Investment.Application.DTOs;
using Financial.Investment.Domain.ValueObjects;

namespace Financial.Investment.Infrastructure.Interfaces;

public interface IAssetPriceFetcher
{
    bool Supports(AssetPriceRequestDTO request);

    AssetValueSnapshot GetSnapshot(AssetPriceRequestDTO request);
}
