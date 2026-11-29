import { apiClient } from '../api/financialApiClient'
import type { WithdrawalPreviewDto, WithdrawalPreviewRequestDto } from '../api/types'
import type { WithdrawalPreviewState } from '../utils/balanceTransactions'
import { useAsyncResource } from './useAsyncResource'
import { useDebouncedValue } from './useDebouncedValue'

export const PREVIEW_DEBOUNCE_MS = 300

interface SettledPreview {
  key: string
  request: WithdrawalPreviewRequestDto
  preview: WithdrawalPreviewDto
}

export function useWithdrawalPreview(request: WithdrawalPreviewRequestDto | null): WithdrawalPreviewState {
  const currentKey = request ? JSON.stringify(request) : null
  const debouncedKey = useDebouncedValue(currentKey, PREVIEW_DEBOUNCE_MS)
  const key = request ? debouncedKey : null
  const { data, isLoading, error } = useAsyncResource<SettledPreview>(
    () => {
      if (!key) return null
      const sent = JSON.parse(key) as WithdrawalPreviewRequestDto
      return apiClient.previewWithdrawal(sent).then((preview) => ({ key, request: sent, preview }))
    },
    [key],
    "Couldn't work out the realised gain.",
    { keepDataWhileLoading: true },
  )

  const isForThisWithdrawal = request !== null && data !== null && data.request.date === request.date && data.request.id === request.id
  const isPending = request !== null && error === null
  return {
    preview: isForThisWithdrawal ? data.preview : null,
    isBalanceLoading: isPending && !isForThisWithdrawal,
    isUpdating: isPending && (isLoading || data?.key !== currentKey),
    error,
  }
}
