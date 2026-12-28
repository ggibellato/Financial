import { apiClient } from '../api/financialApiClient'
import type { AssetSuggestionsDto } from '../api/types'
import { isCompleteDate } from '../utils/assetSuggestions'
import { useAsyncResource } from './useAsyncResource'

export interface AssetSuggestions extends AssetSuggestionsDto {
  isLoading: boolean
  hasFailed: boolean
  retry: () => void
}

const NO_SUGGESTIONS: AssetSuggestionsDto = { suggestions: [], notSuggested: [] }

export function useAssetSuggestions(date: string): AssetSuggestions {
  const { data, isLoading, error, retry } = useAsyncResource(
    () => (isCompleteDate(date) ? apiClient.getAssetSuggestions(date) : null),
    [date],
    'Unable to load the suggestions.',
  )
  return { ...(data ?? NO_SUGGESTIONS), isLoading, hasFailed: error !== null, retry }
}
