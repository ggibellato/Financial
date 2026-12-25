import { act, renderHook } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { AccountTransactionDto, ExpenseDto } from '../../api/types'
import { ApiError } from '../../api/apiError'
import { deferred } from '../../test-utils/deferred'
import { useConfirmCharge } from '../useConfirmCharge'

const { confirmExpenseMock } = vi.hoisted(() => ({
  confirmExpenseMock: vi.fn<FinancialApiClient['confirmExpense']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: { confirmExpense: confirmExpenseMock } as Partial<FinancialApiClient>,
}))

const CONFIRMED = { id: 'c1', isPending: false } as ExpenseDto

const ROWS: AccountTransactionDto[] = []

function renderConfirm(onConfirmed: () => Promise<void> = () => Promise.resolve()) {
  return renderHook(({ rows }) => useConfirmCharge(rows, onConfirmed), { initialProps: { rows: ROWS as AccountTransactionDto[] | null } })
}

describe('useConfirmCharge', () => {
  beforeEach(() => {
    confirmExpenseMock.mockReset()
  })

  it('stays on the charge until the refreshed rows have arrived', async () => {
    const refreshed = deferred<void>()
    confirmExpenseMock.mockResolvedValue(CONFIRMED)
    const { result } = renderConfirm(() => refreshed.promise)

    await act(async () => result.current.confirm('c1'))
    const whileRefreshing = result.current.confirmingId
    await act(async () => refreshed.resolve())

    expect(whileRefreshing).toBe('c1')
    expect(result.current.confirmingId).toBeNull()
    expect(result.current.error).toBeNull()
  })

  it('runs one confirm at a time', async () => {
    confirmExpenseMock.mockReturnValue(deferred<ExpenseDto>().promise)
    const { result } = renderConfirm()

    act(() => result.current.confirm('c1'))
    act(() => result.current.confirm('c2'))

    expect(confirmExpenseMock.mock.calls).toEqual([['c1']])
  })

  it('[AC P76-F02-pending-status-15] keeps the server message until the next attempt', async () => {
    const onConfirmed = vi.fn<() => Promise<void>>().mockResolvedValue()
    confirmExpenseMock.mockRejectedValueOnce(new ApiError('This charge is not pending.', 400))
    const { result } = renderConfirm(onConfirmed)

    await act(async () => result.current.confirm('c1'))
    expect(result.current.error).toBe('This charge is not pending.')
    expect(result.current.confirmingId).toBeNull()
    expect(onConfirmed).not.toHaveBeenCalled()

    confirmExpenseMock.mockResolvedValueOnce(CONFIRMED)
    await act(async () => result.current.confirm('c1'))

    expect(result.current.error).toBeNull()
    expect(onConfirmed).toHaveBeenCalledOnce()
  })

  it('shows a plain message when the failure has none', async () => {
    confirmExpenseMock.mockRejectedValue('nope')
    const { result } = renderConfirm()

    await act(async () => result.current.confirm('c1'))

    expect(result.current.error).toBe("The charge couldn't be confirmed. Try again.")
  })

  it.each([
    ['other rows', []],
    ['another tab', null],
  ])('forgets the failure once the screen shows %s', async (_, otherRows) => {
    confirmExpenseMock.mockRejectedValue(new ApiError('This charge is not pending.', 400))
    const { result, rerender } = renderConfirm()
    await act(async () => result.current.confirm('c1'))

    rerender({ rows: otherRows })
    rerender({ rows: ROWS })

    expect(result.current.error).toBeNull()
  })
})
