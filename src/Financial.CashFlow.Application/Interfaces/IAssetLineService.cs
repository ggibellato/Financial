using Financial.CashFlow.Application.DTOs;

namespace Financial.CashFlow.Application.Interfaces;

public interface IAssetLineService
{
    IReadOnlyList<AssetLineDTO> GetAssetLines();
    IReadOnlyList<AssetLineBrokerDTO> GetBrokers();
    Task<AssetLineDTO> CreateAssetLineAsync(AssetLineCreateDTO request);
    Task<AssetLineDTO> UpdateAssetLineAsync(Guid id, AssetLineUpdateDTO request);
    Task MoveAssetLineAsync(Guid id, AssetLineMoveDTO request);
    Task DeleteAssetLineAsync(Guid id);
}
