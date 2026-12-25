import { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { apiClient } from '../api/financialApiClient'
import type { AccountTransactionDto, AccountTransactionPageDto, AccountTransactionSearchDto } from '../api/types'
import { kindLabel } from '../components/accountActions'
import { getErrorMessage } from '../utils/formatters'
import { useLatestRequestGuard } from './useAsyncResource'
import { useColumnFilters, type ColumnFilterControls, type ColumnSelections, type FilterSummary } from './useColumnFilters'
import { useDebouncedValue } from './useDebouncedValue'

export const ALL_TRANSACTIONS_LOAD_ERROR = 'Unable to load the transactions.'
export const REFRESH_TRANSACTIONS_ERROR = 'Unable to refresh the transactions.'
export const MORE_TRANSACTIONS_LOAD_ERROR = 'Unable to load more transactions.'
export const DESCRIPTION_DEBOUNCE_MS = 300

const TYPE_COLUMN = 'kind'
const CATEGORY_COLUMN = 'category'
const DESCRIPTION_COLUMN = 'description'

interface FilterOption {
  type?: string
  categoryPath?: string
}

const OPTION_ACCESSORS = {
  [TYPE_COLUMN]: ({ type }: FilterOption) => (type === undefined ? null : kindLabel(type)),
  [CATEGORY_COLUMN]: ({ categoryPath }: FilterOption) => categoryPath,
}
const TEXT_ACCESSORS = { [DESCRIPTION_COLUMN]: () => null }

type Search = Omit<AccountTransactionSearchDto, 'cursor'>

interface LoadedTransactions {
  rows: AccountTransactionDto[]
  firstBatch: AccountTransactionDto[]
  nextCursor: string | null
  matchingCount: number
  totalCount: number
  isFiltered: boolean
  availableTypes: string[]
  availableCategoryPaths: string[]
  isLoading: boolean
  isLoadingMore: boolean
  isRefreshing: boolean
  error: string | null
  loadMoreError: string | null
}

const NOT_LOADED: LoadedTransactions = {
  rows: [],
  firstBatch: [],
  nextCursor: null,
  matchingCount: 0,
  totalCount: 0,
  isFiltered: false,
  availableTypes: [],
  availableCategoryPaths: [],
  isLoading: true,
  isLoadingMore: false,
  isRefreshing: false,
  error: null,
  loadMoreError: null,
}

function loadedPage(rows: AccountTransactionDto[], page: AccountTransactionPageDto, isFiltered: boolean): LoadedTransactions {
  const { nextCursor, matchingCount, totalCount, availableTypes, availableCategoryPaths } = page
  return { ...NOT_LOADED, nextCursor, matchingCount, totalCount, availableTypes, availableCategoryPaths, rows, firstBatch: rows, isFiltered, isLoading: false }
}

async function loadAtLeast(accountId: string, search: Search, rowCount: number) {
  let page = await apiClient.searchAccountTransactions(accountId, { ...search, cursor: null })
  const rows = [...page.transactions]
  while (rows.length < rowCount && page.nextCursor !== null) {
    page = await apiClient.searchAccountTransactions(accountId, { ...search, cursor: page.nextCursor })
    rows.push(...page.transactions)
  }
  return { rows, page }
}

export interface AllAccountTransactions {
  rows: AccountTransactionDto[]
  firstBatch: AccountTransactionDto[]
  filters: ColumnFilterControls
  rowCount: FilterSummary
  hasMore: boolean
  isLoading: boolean
  isLoadingMore: boolean
  isRefreshing: boolean
  error: string | null
  loadMoreError: string | null
  loadMore: () => void
  retry: () => void
  refresh: () => Promise<void>
}

export function useAllAccountTransactions(accountId: string | null): AllAccountTransactions {
  const [loaded, setLoaded] = useState(NOT_LOADED)
  const [selections, setSelections] = useState<ColumnSelections>({})
  const [retryCount, setRetryCount] = useState(0)
  const [shownAccountId, setShownAccountId] = useState(accountId)
  if (shownAccountId !== accountId) {
    setShownAccountId(accountId)
    setSelections({})
    setLoaded(NOT_LOADED)
  }
  const beginRequest = useLatestRequestGuard()

  const { availableTypes, availableCategoryPaths } = loaded
  const options = useMemo<FilterOption[]>(
    () => [...availableTypes.map((type) => ({ type })), ...availableCategoryPaths.map((categoryPath) => ({ categoryPath }))],
    [availableTypes, availableCategoryPaths],
  )
  const filters = useColumnFilters(options, OPTION_ACCESSORS, [selections, setSelections], TEXT_ACCESSORS)
  const typedDescription = filters.searchText(DESCRIPTION_COLUMN).trim()
  const settledDescription = useDebouncedValue(typedDescription, DESCRIPTION_DEBOUNCE_MS)
  const description = typedDescription === '' ? null : settledDescription || null
  const types = filters.isColumnFiltered(TYPE_COLUMN) ? availableTypes.filter((type) => selections[TYPE_COLUMN].has(kindLabel(type))) : null
  const categoryPaths = filters.isColumnFiltered(CATEGORY_COLUMN)
    ? availableCategoryPaths.filter((path) => selections[CATEGORY_COLUMN].has(path))
    : null
  const search: Search = { types, categoryPaths, description }
  const searchKey = JSON.stringify(search)
  const isFiltered = types !== null || categoryPaths !== null || description !== null

  const listKey = `${accountId}|${searchKey}|${retryCount}`
  const [shownListKey, setShownListKey] = useState(listKey)
  if (shownListKey !== listKey) {
    setShownListKey(listKey)
    setLoaded((current) => ({ ...current, rows: [], nextCursor: null, isLoading: true, isLoadingMore: false, isRefreshing: false, error: null, loadMoreError: null }))
  }

  useEffect(() => {
    const isLatest = beginRequest()
    if (accountId === null) return
    apiClient
      .searchAccountTransactions(accountId, { ...search, cursor: null })
      .then((page) => {
        if (isLatest()) setLoaded(loadedPage(page.transactions, page, isFiltered))
      })
      .catch((err: unknown) => {
        if (isLatest()) setLoaded((current) => ({ ...current, isLoading: false, error: getErrorMessage(err, ALL_TRANSACTIONS_LOAD_ERROR) }))
      })
    return () => void beginRequest()
    // eslint-disable-next-line react-hooks/exhaustive-deps -- listKey stands for accountId, search and isFiltered
  }, [listKey, beginRequest])

  const loadMore = () => {
    const { rows, firstBatch, nextCursor, isLoading, isLoadingMore, isRefreshing } = loaded
    if (accountId === null || nextCursor === null || isLoading || isLoadingMore || isRefreshing) return
    const isLatest = beginRequest()
    setLoaded((current) => ({ ...current, isLoadingMore: true, loadMoreError: null }))
    apiClient
      .searchAccountTransactions(accountId, { ...search, cursor: nextCursor })
      .then((page) => {
        if (isLatest()) setLoaded({ ...loadedPage([...rows, ...page.transactions], page, isFiltered), firstBatch })
      })
      .catch((err: unknown) => {
        if (isLatest()) setLoaded((current) => ({ ...current, isLoadingMore: false, loadMoreError: getErrorMessage(err, MORE_TRANSACTIONS_LOAD_ERROR) }))
      })
  }

  const reloadShownRows = () => {
    if (accountId === null) return Promise.resolve()
    const isLatest = beginRequest()
    setLoaded((current) => ({ ...current, isLoadingMore: false, isRefreshing: true, error: null, loadMoreError: null }))
    return loadAtLeast(accountId, search, loaded.rows.length)
      .then(({ rows, page }) => {
        if (isLatest()) setLoaded(loadedPage(rows, page, isFiltered))
      })
      .catch((err: unknown) => {
        if (isLatest()) setLoaded((current) => ({ ...current, isLoading: false, isRefreshing: false, error: getErrorMessage(err, REFRESH_TRANSACTIONS_ERROR) }))
      })
  }
  const latestReload = useRef(reloadShownRows)
  useEffect(() => {
    latestReload.current = reloadShownRows
  })
  const refresh = useCallback(() => latestReload.current(), [])
  const retry = () => {
    if (loaded.rows.length > 0) void reloadShownRows()
    else setRetryCount((count) => count + 1)
  }

  return {
    rows: loaded.rows,
    firstBatch: loaded.firstBatch,
    filters,
    rowCount: {
      isFiltered: loaded.isFiltered,
      shownCount: loaded.matchingCount,
      totalCount: loaded.totalCount,
      onClearFilters: filters.clearFilters,
    },
    hasMore: loaded.nextCursor !== null,
    isLoading: loaded.isLoading,
    isLoadingMore: loaded.isLoadingMore,
    isRefreshing: loaded.isRefreshing,
    error: loaded.error,
    loadMoreError: loaded.loadMoreError,
    loadMore,
    retry,
    refresh,
  }
}
