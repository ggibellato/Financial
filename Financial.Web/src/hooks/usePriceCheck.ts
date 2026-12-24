import { useCallback, useEffect, useMemo, useReducer } from 'react'
import { apiClient } from '../api/financialApiClient'
import type { CheckedPriceDto, PriceCheckAssetDto, PriceCheckQuoteDto, SaveCheckedPricesResultDto } from '../api/types'
import { getErrorMessage, getSaveErrorMessage } from '../utils/formatters'
import { EMPTY_ENTRY, priceCheckKey, selectPrices, type PriceCheckEntry, type PriceCheckRow, type PriceCheckSelection } from '../utils/priceCheck'
import { useAsyncResource, useLatestRequestGuard } from './useAsyncResource'

const PARALLEL_READS = 4

export interface PriceCheckProgress {
  completed: number
  loaded: number
  total: number
  lastAssetName: string
}

export interface PriceSaveResult {
  savedCount: number
  skippedCount: number
  failures: SaveCheckedPricesResultDto['failures']
}

interface PriceCheckState {
  entries: Record<string, PriceCheckEntry>
  progress: PriceCheckProgress | null
  isSaving: boolean
  saveError: string | null
  saveResult: PriceSaveResult | null
}

type PriceCheckAction =
  | { type: 'CHECK_START'; keys: string[] }
  | { type: 'QUOTE_READ'; key: string; assetName: string; quote: PriceCheckQuoteDto }
  | { type: 'MANUAL_PRICE'; key: string; value: string }
  | { type: 'SAVE_REVIEW' }
  | { type: 'SAVE_START' }
  | { type: 'SAVE_SUCCESS'; savedKeys: string[]; result: PriceSaveResult }
  | { type: 'SAVE_ERROR'; message: string }

const INITIAL_STATE: PriceCheckState = { entries: {}, progress: null, isSaving: false, saveError: null, saveResult: null }

function updateEntries(entries: PriceCheckState['entries'], keys: string[], change: Partial<PriceCheckEntry>): PriceCheckState['entries'] {
  const changed = keys.map((key) => [key, { ...(entries[key] ?? EMPTY_ENTRY), ...change }])
  return { ...entries, ...Object.fromEntries(changed) }
}

function startChecking(entries: PriceCheckState['entries'], keys: string[]): PriceCheckState['entries'] {
  const savedKeys = keys.filter((key) => entries[key]?.isSaved)
  const withoutSavedPrices = updateEntries(entries, savedKeys, { manualPrice: '', isSaved: false })
  return updateEntries(withoutSavedPrices, keys, { isChecking: true, quote: null })
}

function advance(progress: PriceCheckProgress | null, assetName: string, wasLoaded: boolean): PriceCheckProgress | null {
  if (!progress) return progress
  return {
    ...progress,
    completed: progress.completed + 1,
    loaded: progress.loaded + (wasLoaded ? 1 : 0),
    lastAssetName: assetName,
  }
}

function reducer(state: PriceCheckState, action: PriceCheckAction): PriceCheckState {
  switch (action.type) {
    case 'CHECK_START':
      return {
        ...state,
        entries: startChecking(state.entries, action.keys),
        progress: { completed: 0, loaded: 0, total: action.keys.length, lastAssetName: '' },
        saveResult: null,
      }
    case 'QUOTE_READ': {
      const wasLoaded = action.quote.price !== null
      return {
        ...state,
        entries: updateEntries(state.entries, [action.key], { isChecking: false, quote: action.quote, ...(wasLoaded && { manualPrice: '' }) }),
        progress: advance(state.progress, action.assetName, wasLoaded),
      }
    }
    case 'MANUAL_PRICE':
      return { ...state, entries: updateEntries(state.entries, [action.key], { manualPrice: action.value, isSaved: false }) }
    case 'SAVE_REVIEW':
      return { ...state, saveError: null, saveResult: null }
    case 'SAVE_START':
      return { ...state, isSaving: true, saveError: null }
    case 'SAVE_SUCCESS':
      return {
        ...state,
        isSaving: false,
        entries: updateEntries(state.entries, action.savedKeys, { isSaved: true }),
        saveResult: action.result,
      }
    case 'SAVE_ERROR':
      return { ...state, isSaving: false, saveError: action.message }
  }
}

function readQuote({ brokerName, portfolioName, assetName }: PriceCheckAssetDto): Promise<PriceCheckQuoteDto> {
  return apiClient.getPriceCheckQuote(brokerName, portfolioName, assetName).catch((err: unknown) => ({
    price: null,
    source: null,
    sourceReference: null,
    readAt: null,
    publishedOn: null,
    historyDate: null,
    replacesManualPrice: false,
    failureReason: getErrorMessage(err, 'Unable to read the price.'),
  }))
}

function savedKeysOf(prices: CheckedPriceDto[], failures: PriceSaveResult['failures']): string[] {
  const failedKeys = new Set(failures.map(priceCheckKey))
  return prices.map(priceCheckKey).filter((key) => !failedKeys.has(key))
}

export interface PriceCheckData {
  rows: PriceCheckRow[]
  isLoading: boolean
  error: string | null
  retry: () => void
  progress: PriceCheckProgress | null
  isRunning: boolean
  canCheck: boolean
  checkPrices: () => void
  setManualPrice: (key: string, value: string) => void
  selection: PriceCheckSelection
  isSaving: boolean
  saveError: string | null
  saveResult: PriceSaveResult | null
  beginReview: () => void
  savePrices: () => Promise<boolean>
}

export function usePriceCheck(): PriceCheckData {
  const { data: assets, isLoading, error, retry } = useAsyncResource(
    () => apiClient.getPriceCheckAssets(),
    [],
    'Unable to load the assets.',
    { initialLoading: true },
  )
  const [state, dispatch] = useReducer(reducer, INITIAL_STATE)
  const beginRun = useLatestRequestGuard()

  useEffect(() => () => void beginRun(), [beginRun])

  const rows = useMemo<PriceCheckRow[]>(
    () => (assets ?? []).map((asset) => {
      const key = priceCheckKey(asset)
      return { key, asset, ...(state.entries[key] ?? EMPTY_ENTRY) }
    }),
    [assets, state.entries],
  )
  const selection = useMemo(() => selectPrices(rows), [rows])
  const isRunning = state.progress !== null && state.progress.completed < state.progress.total
  const canCheck = !isRunning && !state.isSaving && rows.some((row) => row.asset.canReadAutomatically)

  const checkPrices = useCallback(() => {
    const queue = (assets ?? []).filter((asset) => asset.canReadAutomatically)
    const isCurrentRun = beginRun()
    dispatch({ type: 'CHECK_START', keys: queue.map(priceCheckKey) })

    const readNext = async (): Promise<void> => {
      const asset = queue.shift()
      if (!asset || !isCurrentRun()) return
      const quote = await readQuote(asset)
      if (!isCurrentRun()) return
      dispatch({ type: 'QUOTE_READ', key: priceCheckKey(asset), assetName: asset.assetName, quote })
      return readNext()
    }
    Array.from({ length: PARALLEL_READS }, () => void readNext())
  }, [assets, beginRun])

  const setManualPrice = useCallback((key: string, value: string) => dispatch({ type: 'MANUAL_PRICE', key, value }), [])
  const beginReview = useCallback(() => dispatch({ type: 'SAVE_REVIEW' }), [])

  const savePrices = useCallback(async () => {
    const { prices, skippedCount } = selection
    dispatch({ type: 'SAVE_START' })
    try {
      const { savedCount, failures } = await apiClient.saveCheckedPrices({ prices })
      dispatch({ type: 'SAVE_SUCCESS', savedKeys: savedKeysOf(prices, failures), result: { savedCount, skippedCount, failures } })
      return true
    } catch (err) {
      dispatch({ type: 'SAVE_ERROR', message: getSaveErrorMessage(err, 'Unable to save the prices.') })
      return false
    }
  }, [selection])

  return {
    rows,
    isLoading,
    error,
    retry,
    progress: state.progress,
    isRunning,
    canCheck,
    checkPrices,
    setManualPrice,
    selection,
    isSaving: state.isSaving,
    saveError: state.saveError,
    saveResult: state.saveResult,
    beginReview,
    savePrices,
  }
}
