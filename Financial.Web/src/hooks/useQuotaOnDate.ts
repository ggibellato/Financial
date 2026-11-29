import { apiClient } from '../api/financialApiClient'
import type { AssetPriceOnDateDto } from '../api/types'
import { quotaDateError, type QuotaLookup } from '../utils/fundQuotas'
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
  key: string
  result: AssetPriceOnDateDto
}

export function useQuotaOnDate({ enabled, brokerName, portfolioName, assetName, quotaDate }: QuotaOnDateInput): QuotaLookup {
  const key = enabled && !quotaDateError(quotaDate) ? JSON.stringify([brokerName, portfolioName, assetName, quotaDate]) : null
  const debouncedKey = useDebouncedValue(key, QUOTA_LOOKUP_DEBOUNCE_MS)
  const activeKey = key ? debouncedKey : null
  const { data, error, retry } = useAsyncResource<SettledLookup>(
    () => {
      if (!activeKey) return null
      const [broker, portfolio, asset, date] = JSON.parse(activeKey) as string[]
      return apiClient.getPriceOnDate(broker, portfolio, asset, date).then((result) => ({ key: activeKey, result }))
    },
    [activeKey],
    "Couldn't get the quota value from CVM.",
    { keepDataWhileLoading: true },
  )

  if (!key) return { status: 'idle', quote: null, issue: null, retry }
  if (error && activeKey === key) return { status: 'error', quote: null, issue: null, retry }
  if (!data || data.key !== key) return { status: 'loading', quote: null, issue: null, retry }

  const { date, price, issue } = data.result
  if (date && price !== null && !issue) return { status: 'found', quote: { date, price }, issue: null, retry }
  if (issue === 'SourceUnreachable' || !issue) return { status: 'error', quote: null, issue, retry }
  return { status: 'unavailable', quote: null, issue, retry }
}
