using Financial.CashFlow.Application.DTOs;

namespace Financial.CashFlow.Application.Interfaces;

public interface IAssetSuggestionService
{
    AssetSuggestionsDTO GetSuggestions(DateOnly date);
}
