namespace Financial.CashFlow.Application.DTOs;

public sealed class AssetSuggestionDTO
{
    public required Guid AssetLineId { get; init; }
    public required decimal SuggestedValue { get; init; }
    public required string SourceDescription { get; init; }
}
