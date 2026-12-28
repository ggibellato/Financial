import { apiClient } from '../api/financialApiClient'
import type { AssetRecordComparisonDto } from '../api/types'
import { useAsyncResource } from './useAsyncResource'

export function useAssetRecordComparison(year: number) {
  const { data, isLoading, error, retry } = useAsyncResource<AssetRecordComparisonDto>(
    () => apiClient.getAssetRecordComparison(year),
    [year],
    'Unable to load the asset records.',
    { initialLoading: true },
  )

  return { comparison: data, isLoading, error, retry }
}
