namespace Financial.CashFlow.Application.DTOs;

public sealed class AssetRecordSaveDTO
{
    public required DateOnly Date { get; init; }
    public required IReadOnlyList<AssetRecordValueDTO> Values { get; init; }
}
