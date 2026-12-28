import type { AssetSuggestionDto } from '../api/types'
import { parseNumberInput } from './numberInput'

type Amounts = Record<string, string>

const COMPLETE_DATE = /^[1-9]\d{3}-\d{2}-\d{2}$/

export function isCompleteDate(date: string): boolean {
  return COMPLETE_DATE.test(date)
}

export function suggestionToShow(suggestions: AssetSuggestionDto[], lineId: string, amount: string): AssetSuggestionDto | undefined {
  return suggestions.find(({ assetLineId, suggestedValue }) => assetLineId === lineId && suggestedValue !== parseNumberInput(amount))
}

export function suggestionsForEmptyLines(suggestions: AssetSuggestionDto[], amounts: Amounts): AssetSuggestionDto[] {
  return Object.entries(amounts).flatMap(([lineId, amount]) =>
    amount.trim() === '' ? suggestions.filter(({ assetLineId }) => assetLineId === lineId) : [],
  )
}

export function suggestedAmounts(suggestions: AssetSuggestionDto[]): Amounts {
  return Object.fromEntries(suggestions.map(({ assetLineId, suggestedValue }) => [assetLineId, String(suggestedValue)]))
}
