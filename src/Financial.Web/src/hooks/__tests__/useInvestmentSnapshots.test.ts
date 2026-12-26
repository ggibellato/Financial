import { act, renderHook, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { InvestmentSnapshotDto } from '../../api/types'
import { deferred, never } from '../../test-utils/deferred'
import { pinDate } from '../../test-utils/pinDate'
import { useInvestmentSnapshots } from '../useInvestmentSnapshots'

const CURRENT_YEAR = 2026
const CURRENT_MONTH = 12
const CURRENT_MONTH_INPUT = '2026-12'
const NEXT_MONTH = 1
const NEXT_MONTH_YEAR = 2027
const NEXT_MONTH_INPUT = '2027-01'

const { getInvestmentSnapshotsMock, saveInvestmentSnapshotValueMock } = vi.hoisted(() => ({
  getInvestmentSnapshotsMock: vi.fn<FinancialApiClient['getInvestmentSnapshots']>(),
  saveInvestmentSnapshotValueMock: vi.fn<FinancialApiClient['saveInvestmentSnapshotValue']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: {
    getInvestmentSnapshots: getInvestmentSnapshotsMock,
    saveInvestmentSnapshotValue: saveInvestmentSnapshotValueMock,
  } as Partial<FinancialApiClient>,
}))

const SNAPSHOTS: InvestmentSnapshotDto[] = [
  { accountId: 'a1', accountName: 'ChaseSave', isLiability: false, year: CURRENT_YEAR, month: CURRENT_MONTH, value: 1000 },
  { accountId: 'a2', accountName: 'PlatinumVisa8003', isLiability: true, year: CURRENT_YEAR, month: CURRENT_MONTH, value: 250 },
]

describe('useInvestmentSnapshots', () => {
  beforeEach(() => {
    pinDate('2026-12-15T12:00:00Z')
    getInvestmentSnapshotsMock.mockReset()
    saveInvestmentSnapshotValueMock.mockReset()
    getInvestmentSnapshotsMock.mockResolvedValue(SNAPSHOTS)
  })

  it('fetches the current month snapshots on mount', async () => {
    const { result } = renderHook(() => useInvestmentSnapshots())

    expect(result.current.isLoading).toBe(true)
    await waitFor(() => expect(result.current.isLoading).toBe(false))

    expect(getInvestmentSnapshotsMock).toHaveBeenCalledWith(CURRENT_YEAR, CURRENT_MONTH)
    expect(result.current.monthInputValue).toBe(CURRENT_MONTH_INPUT)
    expect(result.current.snapshots).toEqual(SNAPSHOTS)
  })

  it('[AC P71-F03-remembered-cashflow-month-03] starts on the remembered CashFlow month', async () => {
    sessionStorage.setItem('financial.cashflow.month', '2026-10')

    const { result } = renderHook(() => useInvestmentSnapshots())

    await waitFor(() => expect(result.current.isLoading).toBe(false))
    expect(getInvestmentSnapshotsMock).toHaveBeenCalledWith(2026, 10)
    expect(result.current.monthInputValue).toBe('2026-10')
  })

  it('[AC P71-F03-remembered-cashflow-month-03] remembers a month picked on snapshots for the account views', async () => {
    const { result } = renderHook(() => useInvestmentSnapshots())
    await waitFor(() => expect(result.current.isLoading).toBe(false))

    act(() => result.current.setMonthInputValue('2026-09'))

    expect(sessionStorage.getItem('financial.cashflow.month')).toBe('2026-09')
  })

  it('computes the total value net of liability accounts', async () => {
    const { result } = renderHook(() => useInvestmentSnapshots())
    await waitFor(() => expect(result.current.isLoading).toBe(false))

    expect(result.current.totalValue).toBe(750) // 1000 asset - 250 liability
  })

  it('re-fetches for a new month when the month input changes', async () => {
    const { result } = renderHook(() => useInvestmentSnapshots())
    await waitFor(() => expect(result.current.isLoading).toBe(false))

    act(() => result.current.setMonthInputValue(NEXT_MONTH_INPUT))

    await waitFor(() => expect(getInvestmentSnapshotsMock).toHaveBeenCalledWith(NEXT_MONTH_YEAR, NEXT_MONTH))
  })

  it('clears a previous load error once a refresh succeeds', async () => {
    const { result } = renderHook(() => useInvestmentSnapshots())
    await waitFor(() => expect(result.current.isLoading).toBe(false))
    getInvestmentSnapshotsMock.mockRejectedValueOnce(new Error('Network down'))
    await act(async () => {
      await result.current.refresh()
    })
    expect(result.current.error).toBe('Network down')

    await act(async () => {
      await result.current.refresh()
    })

    expect(result.current.error).toBeNull()
    expect(result.current.snapshots).toEqual(SNAPSHOTS)
  })

  it('ignores an older month that loads after the newer month failed', async () => {
    const pendingCurrentMonth = deferred<InvestmentSnapshotDto[]>()
    getInvestmentSnapshotsMock
      .mockReturnValueOnce(pendingCurrentMonth.promise)
      .mockRejectedValueOnce(new Error('Network down'))
    const { result } = renderHook(() => useInvestmentSnapshots())

    act(() => result.current.setMonthInputValue(NEXT_MONTH_INPUT))
    await waitFor(() => expect(result.current.error).toBe('Network down'))

    await act(async () => pendingCurrentMonth.resolve(SNAPSHOTS))

    expect(result.current.error).toBe('Network down')
    expect(result.current.snapshots).toEqual([])
  })

  it('reloads the month shown when a save started on another month finishes', async () => {
    const nextMonthSnapshots: InvestmentSnapshotDto[] = [{ ...SNAPSHOTS[0], year: NEXT_MONTH_YEAR, month: NEXT_MONTH, value: 1200 }]
    getInvestmentSnapshotsMock.mockImplementation((year, month) =>
      Promise.resolve(year === NEXT_MONTH_YEAR && month === NEXT_MONTH ? nextMonthSnapshots : SNAPSHOTS),
    )
    const pendingSave = deferred<InvestmentSnapshotDto>()
    saveInvestmentSnapshotValueMock.mockReturnValue(pendingSave.promise)
    const { result } = renderHook(() => useInvestmentSnapshots())
    await waitFor(() => expect(result.current.snapshots).toEqual(SNAPSHOTS))
    act(() => result.current.showEditForm(SNAPSHOTS[0]))
    act(() => result.current.setEditValue('1500'))
    act(() => result.current.saveEdit())

    act(() => result.current.setMonthInputValue(NEXT_MONTH_INPUT))
    await waitFor(() => expect(result.current.snapshots).toEqual(nextMonthSnapshots))
    await act(async () => pendingSave.resolve(SNAPSHOTS[0]))

    await waitFor(() => expect(getInvestmentSnapshotsMock).toHaveBeenLastCalledWith(NEXT_MONTH_YEAR, NEXT_MONTH))
    expect(getInvestmentSnapshotsMock).toHaveBeenCalledTimes(3)
    expect(result.current.snapshots).toEqual(nextMonthSnapshots)
  })

  it('surfaces a fetch error', async () => {
    getInvestmentSnapshotsMock.mockRejectedValue(new Error('Network down'))
    const { result } = renderHook(() => useInvestmentSnapshots())

    await waitFor(() => expect(result.current.isLoading).toBe(false))

    expect(result.current.error).toBe('Network down')
  })

  it('saves an edit and re-fetches, leaving other snapshots untouched', async () => {
    saveInvestmentSnapshotValueMock.mockResolvedValue({ ...SNAPSHOTS[0], value: 1500 })
    const { result } = renderHook(() => useInvestmentSnapshots())
    await waitFor(() => expect(result.current.isLoading).toBe(false))

    act(() => result.current.showEditForm(SNAPSHOTS[0]))
    act(() => result.current.setEditValue('1500'))
    act(() => result.current.saveEdit())

    await waitFor(() => expect(saveInvestmentSnapshotValueMock).toHaveBeenCalledWith(CURRENT_YEAR, CURRENT_MONTH, 'a1', { value: 1500 }))
    await waitFor(() => expect(getInvestmentSnapshotsMock).toHaveBeenCalledTimes(2))
    expect(result.current.editingSnapshot).toBeNull()
    expect(result.current.editValue).toBe('')
    expect(result.current.isSaving).toBe(false)
  })

  it('saves to the month the edit was opened on when another month is shown', async () => {
    saveInvestmentSnapshotValueMock.mockResolvedValue({ ...SNAPSHOTS[0], value: 1500 })
    const { result } = renderHook(() => useInvestmentSnapshots())
    await waitFor(() => expect(result.current.isLoading).toBe(false))
    act(() => result.current.showEditForm(SNAPSHOTS[0]))
    act(() => result.current.setEditValue('1500'))
    act(() => result.current.setMonthInputValue(NEXT_MONTH_INPUT))
    await waitFor(() => expect(result.current.isLoading).toBe(false))

    act(() => result.current.saveEdit())

    await waitFor(() => expect(result.current.editingSnapshot).toBeNull())
    expect(saveInvestmentSnapshotValueMock).toHaveBeenCalledExactlyOnceWith(CURRENT_YEAR, CURRENT_MONTH, 'a1', { value: 1500 })
  })

  it('keeps the edit open and marked as saving while the value is sent', async () => {
    saveInvestmentSnapshotValueMock.mockReturnValue(never())
    const { result } = renderHook(() => useInvestmentSnapshots())
    await waitFor(() => expect(result.current.isLoading).toBe(false))
    act(() => result.current.showEditForm(SNAPSHOTS[0]))
    act(() => result.current.setEditValue('1500'))

    act(() => result.current.saveEdit())

    expect(result.current.isSaving).toBe(true)
    expect(result.current.editingSnapshot).toEqual(SNAPSHOTS[0])
  })

  it('saves a negative value', async () => {
    saveInvestmentSnapshotValueMock.mockResolvedValue({ ...SNAPSHOTS[0], value: -5 })
    const { result } = renderHook(() => useInvestmentSnapshots())
    await waitFor(() => expect(result.current.isLoading).toBe(false))

    act(() => result.current.showEditForm(SNAPSHOTS[0]))
    act(() => result.current.setEditValue('-5'))
    act(() => result.current.saveEdit())

    await waitFor(() => expect(saveInvestmentSnapshotValueMock).toHaveBeenCalledWith(CURRENT_YEAR, CURRENT_MONTH, 'a1', { value: -5 }))
    expect(result.current.saveError).toBeNull()
  })

  it('rejects a value that is not a number without calling the server', async () => {
    const { result } = renderHook(() => useInvestmentSnapshots())
    await waitFor(() => expect(result.current.isLoading).toBe(false))

    act(() => result.current.showEditForm(SNAPSHOTS[0]))
    act(() => result.current.setEditValue('abc'))
    act(() => result.current.saveEdit())

    expect(result.current.saveError).toBe('Value must be a number.')
    expect(result.current.saveErrorFields).toEqual({ editValue: 'Value must be a number.' })
    expect(saveInvestmentSnapshotValueMock).not.toHaveBeenCalled()
  })

  it('drops the edit and its messages on cancel', async () => {
    const { result } = renderHook(() => useInvestmentSnapshots())
    await waitFor(() => expect(result.current.isLoading).toBe(false))
    act(() => result.current.showEditForm(SNAPSHOTS[0]))
    act(() => result.current.setEditValue('abc'))
    act(() => result.current.saveEdit())

    act(() => result.current.cancelEdit())

    expect(result.current.editingSnapshot).toBeNull()
    expect(result.current.editValue).toBe('')
    expect(result.current.saveError).toBeNull()
    expect(result.current.saveErrorFields).toEqual({})
  })

  it('surfaces a save error without crashing', async () => {
    saveInvestmentSnapshotValueMock.mockRejectedValue(new Error('Snapshot not found'))
    const { result } = renderHook(() => useInvestmentSnapshots())
    await waitFor(() => expect(result.current.isLoading).toBe(false))

    act(() => result.current.showEditForm(SNAPSHOTS[0]))
    act(() => result.current.setEditValue('15'))
    act(() => result.current.saveEdit())

    await waitFor(() => expect(result.current.saveError).toBe('Snapshot not found'))
    expect(result.current.isSaving).toBe(false)
  })

  it('loads again on retry after a failed load', async () => {
    getInvestmentSnapshotsMock.mockRejectedValueOnce(new Error('Network down'))
    const { result } = renderHook(() => useInvestmentSnapshots())
    await waitFor(() => expect(result.current.error).toBe('Network down'))

    act(() => result.current.retry())

    await waitFor(() => expect(result.current.snapshots).toEqual(SNAPSHOTS))
    expect(result.current.error).toBeNull()
  })

  it('ignores an older month that fails after the newer month loaded', async () => {
    const currentMonth = deferred<InvestmentSnapshotDto[]>()
    getInvestmentSnapshotsMock.mockReturnValueOnce(currentMonth.promise)
    const { result } = renderHook(() => useInvestmentSnapshots())
    act(() => result.current.setMonthInputValue(NEXT_MONTH_INPUT))
    await waitFor(() => expect(result.current.snapshots).toEqual(SNAPSHOTS))

    await act(async () => currentMonth.reject(new Error('Network down')))

    expect(result.current.error).toBeNull()
  })
})
