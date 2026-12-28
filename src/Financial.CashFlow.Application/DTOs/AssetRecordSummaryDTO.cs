namespace Financial.CashFlow.Application.DTOs;

public sealed class AssetRecordSummaryDTO
{
    public required Guid Id { get; init; }
    public required DateOnly Date { get; init; }
}
