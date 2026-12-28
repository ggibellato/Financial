namespace Financial.CashFlow.Application.DTOs;

public sealed class AssetSuggestionsDTO
{
    public required IReadOnlyList<AssetSuggestionDTO> Suggestions { get; init; }
    public required IReadOnlyList<AssetSuggestionSkippedDTO> NotSuggested { get; init; }
}
