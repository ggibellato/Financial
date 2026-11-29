import { apiClient } from '../api/financialApiClient'
import type { WithdrawalPreviewRequestDto } from '../api/types'
import type { WithdrawalPreviewState } from '../utils/balanceTransactions'
import { useAsyncResource } from './useAsyncResource'
import { useDebouncedValue } from './useDebouncedValue'

export const PREVIEW_DEBOUNCE_MS = 300

export function useWithdrawalPreview(request: WithdrawalPreviewRequestDto | null): WithdrawalPreviewState {
  const debouncedKey = useDebouncedValue(request ? JSON.stringify(request) : null, PREVIEW_DEBOUNCE_MS)
  const key = request ? debouncedKey : null
  const { data, isLoading, error } = useAsyncResource(
    () => (key ? apiClient.previewWithdrawal(JSON.parse(key) as WithdrawalPreviewRequestDto) : null),
    [key],
    "Couldn't work out the realised gain.",
    { keepDataWhileLoading: true },
  )
  return { preview: data, isLoading, error }
}
