import { StrictMode } from 'react'
import { act, renderHook, waitFor } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { AccountTransactionDto } from '../../api/types'
import { accountTransactionRow } from '../../test/accountTransactionRow'
import { transactionPage } from '../../test/transactionPage'
import { deferred, never } from '../../test-utils/deferred'
import { useAllAccountTransactions } from '../useAllAccountTransactions'

const { searchMock } = vi.hoisted(() => ({ searchMock: vi.fn<FinancialApiClient['searchAccountTransactions']>() }))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: { searchAccountTransactions: searchMock } as Partial<FinancialApiClient>,
}))

const NO_FILTER = { types: null, categoryPaths: null, description: null }
const FACETS = { availableTypes: ['CardPartPayment', 'CardPayment', 'Expense'], availableCategoryPaths: ['Home', 'Home > Garden'], totalCount: 120 }

const row = (id: string): AccountTransactionDto => accountTransactionRow({ id, kind: 'Expense', date: '2026-10-01', amount: -1 })
const page = (ids: string[], nextCursor: string | null) => transactionPage(ids.map(row), { ...FACETS, nextCursor, matchingCount: 120 })

async function renderLoaded(accountId: string | null = 'a1') {
  const view = renderHook(({ id }) => useAllAccountTransactions(id), { initialProps: { id: accountId }, wrapper: StrictMode })
  await waitFor(() => expect(view.result.current.isLoading).toBe(false))
  searchMock.mockClear()
  return view
}

const idsOf = (list: { rows: AccountTransactionDto[] }) => list.rows.map(({ id }) => id)

describe('useAllAccountTransactions', () => {
  beforeEach(() => {
    searchMock.mockReset().mockResolvedValue(page(['r1', 'r2'], 'c1'))
  })
  afterEach(() => {
    vi.useRealTimers()
  })

  it('loads the first page without a cursor', async () => {
    const { result } = renderHook(() => useAllAccountTransactions('a1'))

    expect(result.current.isLoading).toBe(true)
    await waitFor(() => expect(result.current.isLoading).toBe(false))
    expect(searchMock.mock.calls).toEqual([['a1', { ...NO_FILTER, cursor: null }]])
    expect(idsOf(result.current)).toEqual(['r1', 'r2'])
    expect(result.current.hasMore).toBe(true)
    expect(result.current.filters.filterSummary).toMatchObject({ isFiltered: false, shownCount: 120, totalCount: 120 })
  })

  it('asks for nothing while the tab is closed', () => {
    renderHook(() => useAllAccountTransactions(null))

    expect(searchMock).not.toHaveBeenCalled()
  })

  it('adds the next page below the loaded rows, which stay while it loads', async () => {
    const { result } = await renderLoaded()
    const next = deferred<ReturnType<typeof page>>()
    searchMock.mockReturnValue(next.promise)

    act(() => result.current.loadMore())

    expect(result.current).toMatchObject({ isLoading: false, isLoadingMore: true })
    expect(idsOf(result.current)).toEqual(['r1', 'r2'])
    await act(async () => next.resolve(page(['r3'], null)))
    expect(searchMock.mock.calls).toEqual([['a1', { ...NO_FILTER, cursor: 'c1' }]])
    expect(idsOf(result.current)).toEqual(['r1', 'r2', 'r3'])
    expect(result.current).toMatchObject({ isLoadingMore: false, hasMore: false })
  })

  it('does not ask again while a page is loading or after the last page', async () => {
    const { result } = await renderLoaded()
    const next = deferred<ReturnType<typeof page>>()
    searchMock.mockReturnValue(next.promise)

    act(() => result.current.loadMore())
    act(() => result.current.loadMore())
    await act(async () => next.resolve(page(['r3'], null)))
    act(() => result.current.loadMore())

    expect(searchMock).toHaveBeenCalledOnce()
  })

  it('keeps the rows when the next page fails and loads it on the next try', async () => {
    const { result } = await renderLoaded()
    searchMock.mockRejectedValueOnce('offline')

    await act(async () => result.current.loadMore())

    expect(result.current).toMatchObject({ loadMoreError: 'Unable to load more transactions.', isLoadingMore: false, error: null })
    expect(idsOf(result.current)).toEqual(['r1', 'r2'])
    searchMock.mockResolvedValue(page(['r3'], null))
    await act(async () => result.current.loadMore())
    expect(result.current.loadMoreError).toBeNull()
    expect(idsOf(result.current)).toEqual(['r1', 'r2', 'r3'])
  })

  it('reports a failed first page and loads it on retry', async () => {
    searchMock.mockRejectedValue('offline')
    const { result } = await renderLoaded()

    expect(result.current).toMatchObject({ error: 'Unable to load the transactions.', rows: [] })
    searchMock.mockResolvedValue(page(['r1'], null))
    act(() => result.current.retry())
    expect(result.current).toMatchObject({ error: null, isLoading: true })
    await waitFor(() => expect(idsOf(result.current)).toEqual(['r1']))
  })

  it('offers the filter values of the whole account, one entry per type label', async () => {
    const { result } = await renderLoaded()

    expect(result.current.filters.availableValues).toEqual({ kind: ['Card payment', 'Expense'], category: ['Home', 'Home > Garden'] })
  })

  it('clears the list and asks the server for the first page of the ticked types', async () => {
    const { result } = await renderLoaded()
    const filtered = deferred<ReturnType<typeof page>>()
    searchMock.mockReturnValue(filtered.promise)

    act(() => result.current.filters.toggleValue('kind', 'Expense'))

    expect(result.current).toMatchObject({ rows: [], isLoading: true, hasMore: false })
    expect(searchMock).toHaveBeenLastCalledWith('a1', { ...NO_FILTER, types: ['CardPartPayment', 'CardPayment'], cursor: null })
    await act(async () => filtered.resolve({ ...page(['p1'], 'c9'), matchingCount: 70 }))
    expect(result.current.filters.filterSummary).toMatchObject({ isFiltered: true, shownCount: 70, totalCount: 120 })

    searchMock.mockResolvedValue(page(['p2'], null))
    await act(async () => result.current.loadMore())
    expect(searchMock).toHaveBeenLastCalledWith('a1', { ...NO_FILTER, types: ['CardPartPayment', 'CardPayment'], cursor: 'c9' })
    expect(idsOf(result.current)).toEqual(['p1', 'p2'])
  })

  it('sends the ticked categories, and an empty list when none is ticked', async () => {
    const { result } = await renderLoaded()

    await act(async () => result.current.filters.toggleValue('category', 'Home'))
    expect(searchMock).toHaveBeenLastCalledWith('a1', { ...NO_FILTER, categoryPaths: ['Home > Garden'], cursor: null })

    await act(async () => result.current.filters.toggleValue('category', 'Home > Garden'))
    expect(searchMock).toHaveBeenLastCalledWith('a1', { ...NO_FILTER, categoryPaths: [], cursor: null })
  })

  it('waits for a pause in typing before searching the description, but clears at once', async () => {
    const { result } = await renderLoaded()
    vi.useFakeTimers()

    act(() => result.current.filters.setSearchText('description', 'te'))
    act(() => vi.advanceTimersByTime(299))
    act(() => result.current.filters.setSearchText('description', ' tesco '))
    act(() => vi.advanceTimersByTime(299))
    expect(searchMock).not.toHaveBeenCalled()
    await act(async () => vi.advanceTimersByTime(1))
    expect(searchMock.mock.lastCall).toEqual(['a1', { ...NO_FILTER, description: 'tesco', cursor: null }])

    await act(async () => result.current.filters.clearFilters())
    expect(searchMock.mock.lastCall).toEqual(['a1', { ...NO_FILTER, cursor: null }])
    expect(result.current.filters.filterSummary.isFiltered).toBe(false)
  })

  it('ignores a page that answers after the filter changed', async () => {
    const { result } = await renderLoaded()
    const late = deferred<ReturnType<typeof page>>()
    searchMock.mockReturnValueOnce(late.promise).mockResolvedValue(page(['filtered'], null))

    act(() => result.current.loadMore())
    await act(async () => result.current.filters.toggleValue('kind', 'Expense'))
    await act(async () => late.resolve(page(['late'], 'c2')))

    expect(idsOf(result.current)).toEqual(['filtered'])
  })

  it('refreshes every page already loaded without emptying the list', async () => {
    const { result } = await renderLoaded()
    searchMock.mockResolvedValue(page(['r3', 'r4'], 'c2'))
    await act(async () => result.current.loadMore())
    searchMock.mockClear()
    const first = deferred<ReturnType<typeof page>>()
    searchMock.mockReturnValueOnce(first.promise).mockResolvedValueOnce(page(['r2', 'r3'], 'c3'))

    act(() => void result.current.refresh())

    expect(result.current.isLoading).toBe(false)
    expect(idsOf(result.current)).toEqual(['r1', 'r2', 'r3', 'r4'])
    await act(async () => first.resolve(page(['new', 'r1'], 'c1')))
    await waitFor(() => expect(idsOf(result.current)).toEqual(['new', 'r1', 'r2', 'r3']))
    expect(searchMock.mock.calls.map(([, { cursor }]) => cursor)).toEqual([null, 'c1'])
    expect(result.current.hasMore).toBe(true)
  })

  it('keeps the rows when a refresh fails and refreshes them on retry', async () => {
    const { result } = await renderLoaded()
    searchMock.mockRejectedValue('offline')

    await act(() => result.current.refresh())

    expect(result.current).toMatchObject({ error: 'Unable to refresh the transactions.', isRefreshing: false, isLoading: false })
    expect(idsOf(result.current)).toEqual(['r1', 'r2'])
    searchMock.mockResolvedValue(page(['r2'], null))
    await act(async () => result.current.retry())
    expect(result.current.error).toBeNull()
    expect(idsOf(result.current)).toEqual(['r2'])
  })

  it('loads no further page while a refresh runs, so the refreshed rows are not lost', async () => {
    const { result } = await renderLoaded()
    const refreshed = deferred<ReturnType<typeof page>>()
    searchMock.mockReturnValue(refreshed.promise)

    act(() => void result.current.refresh())
    expect(result.current.isRefreshing).toBe(true)
    act(() => result.current.loadMore())
    await act(async () => refreshed.resolve(page(['r2', 'r3'], 'c2')))

    expect(searchMock).toHaveBeenCalledOnce()
    expect(idsOf(result.current)).toEqual(['r2', 'r3'])
    expect(result.current.isRefreshing).toBe(false)
  })

  it('keeps the same first batch while more pages arrive, and a new one after a refresh', async () => {
    const { result } = await renderLoaded()
    const { firstBatch } = result.current

    await act(async () => result.current.loadMore())
    expect(result.current.firstBatch).toBe(firstBatch)
    await act(() => result.current.refresh())
    expect(result.current.firstBatch).not.toBe(firstBatch)
  })

  it('starts again without filters for another account', async () => {
    const { result, rerender } = await renderLoaded()
    await act(async () => result.current.filters.toggleValue('kind', 'Expense'))
    searchMock.mockReset().mockReturnValue(never())

    rerender({ id: 'a2' })

    expect(result.current).toMatchObject({ rows: [], isLoading: true })
    expect(result.current.filters.isFiltered).toBe(false)
    expect(searchMock).toHaveBeenLastCalledWith('a2', { ...NO_FILTER, cursor: null })
  })
})
