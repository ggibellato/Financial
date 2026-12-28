using Financial.CashFlow.Application.DTOs;

namespace Financial.CashFlow.Application.Interfaces;

public interface IAssetRecordService
{
    IReadOnlyList<AssetRecordSummaryDTO> GetAssetRecords();
    AssetRecordDTO GetNewAssetRecord();
    AssetRecordDTO GetAssetRecord(Guid id);
    Task<AssetRecordDTO> CreateAssetRecordAsync(AssetRecordSaveDTO request);
    Task<AssetRecordDTO> UpdateAssetRecordAsync(Guid id, AssetRecordSaveDTO request);
    Task DeleteAssetRecordAsync(Guid id);
}
