import { apiClient } from '../api/financialApiClient'
import type { AssetPriceOnDateDto } from '../api/types'
import { quotaDateError, type QuotaLookup, type QuotaLookupState } from '../utils/fundQuotas'
import { useAsyncResource } from './useAsyncResource'
import { useDebouncedValue } from './useDebouncedValue'

export const QUOTA_LOOKUP_DEBOUNCE_MS = 400

export interface QuotaOnDateInput {
  enabled: boolean
  brokerName: string
  portfolioName: string
  assetName: string
  quotaDate: string
}

interface SettledLookup {
  quotaDate: string
  result: AssetPriceOnDateDto
}

function stateOf({ date, price, issue }: AssetPriceOnDateDto): QuotaLookupState {
  if (date && price !== null && !issue) return { status: 'found', quote: { date, price } }
  if (!issue || issue === 'SourceUnreachable') return { status: 'error' }
  return { status: 'unavailable', issue }
}

export function useQuotaOnDate({ enabled, brokerName, portfolioName, assetName, quotaDate }: QuotaOnDateInput): QuotaLookup {
  const wanted = enabled && !quotaDateError(quotaDate) ? quotaDate : null
  const debouncedDate = useDebouncedValue(wanted, QUOTA_LOOKUP_DEBOUNCE_MS)
  const requestedDate = wanted ? debouncedDate : null
  const { data, isLoading, error, retry } = useAsyncResource<SettledLookup>(
    () =>
      requestedDate
        ? apiClient.getPriceOnDate(brokerName, portfolioName, assetName, requestedDate).then((result) => ({ quotaDate: requestedDate, result }))
        : null,
    [requestedDate, brokerName, portfolioName, assetName],
    "Couldn't get the quota value from CVM.",
    { keepDataWhileLoading: true },
  )

  const isCurrent = requestedDate === wanted
  const state: QuotaLookupState = !wanted
    ? { status: 'idle' }
    : !isCurrent || isLoading
      ? { status: 'loading' }
      : error
        ? { status: 'error' }
        : data?.quotaDate === wanted
          ? stateOf(data.result)
          : { status: 'loading' }
  return { ...state, retry }
}
