namespace Financial.CashFlow.Application.DTOs;

public sealed class AssetSuggestionSkippedDTO
{
    public required Guid AssetLineId { get; init; }
    public required string Reason { get; init; }
}
