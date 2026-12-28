using Financial.CashFlow.Application.DTOs;

namespace Financial.CashFlow.Application.Interfaces;

public interface IAssetRecordComparisonService
{
    AssetRecordComparisonDTO GetAssetRecordComparisonUpToYear(int year);
}
