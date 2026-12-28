namespace Financial.CashFlow.Application.DTOs;

public sealed class AssetRecordDTO
{
    public Guid? Id { get; init; }
    public DateOnly? Date { get; init; }
    public required IReadOnlyList<AssetRecordLineDTO> Lines { get; init; }
    public required IReadOnlyList<AssetSectionTotalDTO> Totals { get; init; }
}
