namespace Financial.CashFlow.Application.DTOs;

public sealed class AssetRecordComparisonDTO
{
    public required IReadOnlyList<AssetRecordSummaryDTO> Records { get; init; }
    public required IReadOnlyList<AssetComparisonLineDTO> Lines { get; init; }
    public required IReadOnlyList<AssetComparisonTotalDTO> Totals { get; init; }
    public required bool HasLaterRecords { get; init; }
}
