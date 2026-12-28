namespace Financial.CashFlow.Application.DTOs;

public sealed class AssetRecordValueDTO
{
    public required Guid AssetLineId { get; init; }
    public required decimal Value { get; init; }
}
