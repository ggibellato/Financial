import { act, renderHook } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api/apiError'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { AccountStatementDto } from '../../api/types'
import { deferred, never } from '../../test-utils/deferred'
import { dueDateEditorHint, dueDateRangeHint, dueDateRangeOf, useStatementDueDateForm } from '../useStatementDueDateForm'
import { UNTRACKED_STATEMENT_FIGURES } from '../../test/statement'

const { setStatementDueDateMock } = vi.hoisted(() => ({
  setStatementDueDateMock: vi.fn<FinancialApiClient['setStatementDueDate']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: { setStatementDueDate: setStatementDueDateMock } as Partial<FinancialApiClient>,
}))

const CARD_ID = 'card-amex'

type SaveRequest = ReturnType<typeof deferred<void>>

const OCTOBER: AccountStatementDto = {
  id: 's-oct', year: 2026, month: 10, total: 210.45, creditIn: 0, outstandingTotal: 210.45, creditCarried: 0, status: 'Unpaid', isPaid: false, settledOn: null, dueDate: '2026-10-25', dueDateSource: null, dueDateEarliest: null, dueDateLatest: null, paidOn: null, paidAmount: null, paidFromAccountName: null, potLinkedTotal: null, investmentWithdrawalCount: 0, ...UNTRACKED_STATEMENT_FIGURES,
}
const NOVEMBER_UNSTORED: AccountStatementDto = { ...OCTOBER, id: null, month: 11, status: 'NothingDue', dueDate: null }

function renderForm(statement: AccountStatementDto = OCTOBER, cardId: string | null = CARD_ID) {
  const onSaved = vi.fn()
  const hook = renderHook(() => useStatementDueDateForm(cardId, onSaved))
  act(() => hook.result.current.open(statement))
  return { ...hook, onSaved }
}

describe('useStatementDueDateForm', () => {
  beforeEach(() => {
    setStatementDueDateMock.mockReset().mockResolvedValue(undefined)
  })

  it('limits the date to the first and last day of the statement month', () => {
    expect(dueDateRangeOf(OCTOBER)).toEqual({ min: '2026-10-01', max: '2026-10-31' })
    expect(dueDateRangeOf({ ...OCTOBER, year: 2028, month: 2 })).toEqual({ min: '2028-02-01', max: '2028-02-29' })
  })

  describe('on a card closing on day 20', () => {
    const NOVEMBER_CLOSING_20: AccountStatementDto = {
      ...OCTOBER,
      id: 's-nov',
      month: 11,
      dueDate: null,
      dueDateEarliest: '2026-11-21',
      dueDateLatest: '2027-01-19',
    }

    it('[AC P74-F01-card-statement-settings-09] limits the date to the window the API sends and names it in the hint', () => {
      expect(dueDateRangeOf(NOVEMBER_CLOSING_20)).toEqual({ min: '2026-11-21', max: '2027-01-19' })
      expect(dueDateRangeHint(NOVEMBER_CLOSING_20)).toBe('The due date must be between 21 November 2026 and 19 January 2027.')
    })

    it.each(['2026-11-20', '2027-01-20'])('[AC P74-F01-card-statement-settings-09] refuses %s with the window message', (date) => {
      const { result } = renderForm(NOVEMBER_CLOSING_20)
      act(() => result.current.setDate(date))

      act(() => result.current.save())

      expect(result.current.form?.dateError).toBe('The due date must be between 21 November 2026 and 19 January 2027.')
      expect(setStatementDueDateMock).not.toHaveBeenCalled()
    })

    it('[AC P74-F01-card-statement-settings-09] accepts 10 December 2026 for the November statement', async () => {
      const { result } = renderForm(NOVEMBER_CLOSING_20)
      act(() => result.current.setDate('2026-12-10'))

      await act(async () => result.current.save())

      expect(setStatementDueDateMock).toHaveBeenCalledWith(CARD_ID, 2026, 11, { dueDate: '2026-12-10' })
    })
  })

  it('says a calculated date is kept for the statement once saved, and says nothing extra for a typed one', () => {
    const windowed = { ...OCTOBER, dueDateEarliest: '2026-10-06', dueDateLatest: '2026-12-04' }

    expect(dueDateEditorHint({ ...windowed, dueDateSource: 'Calculated' })).toBe(
      "Calculated from the card's closing day and due days. Saving it keeps this date for this statement. The due date must be between 6 October 2026 and 4 December 2026.",
    )
    expect(dueDateEditorHint({ ...windowed, dueDateSource: 'FromStatement' })).toBe('The due date must be between 6 October 2026 and 4 December 2026.')
  })

  it('names the statement month in the hint when the window is that month', () => {
    expect(dueDateRangeHint({ ...OCTOBER, dueDateEarliest: '2026-10-01', dueDateLatest: '2026-10-31' })).toBe('The due date must be in October 2026.')
    expect(dueDateRangeHint(OCTOBER)).toBe('The due date must be in October 2026.')
  })

  it('opens pre-filled with the row date and is dirty only once the date differs', () => {
    const { result } = renderForm()

    expect(result.current.form?.date).toBe('2026-10-25')
    expect(result.current.isDirty).toBe(false)

    act(() => result.current.setDate('2026-10-20'))
    expect(result.current.isDirty).toBe(true)

    act(() => result.current.setDate('2026-10-25'))
    expect(result.current.isDirty).toBe(false)
  })

  it('opens empty on a month with no date', () => {
    const { result } = renderForm(NOVEMBER_UNSTORED)

    expect(result.current.form?.date).toBe('')
    expect(result.current.isDirty).toBe(false)
  })

  it('refuses an empty date without calling the server', () => {
    const { result } = renderForm(NOVEMBER_UNSTORED)

    act(() => result.current.save())

    expect(result.current.form?.dateError).toBe('Enter a due date.')
    expect(result.current.failedValidations).toBe(1)
    expect(setStatementDueDateMock).not.toHaveBeenCalled()
  })

  it.each(['2026-09-30', '2026-11-01'])('refuses %s, outside October, and clears the message when the date changes', (date) => {
    const { result } = renderForm()
    act(() => result.current.setDate(date))

    act(() => result.current.save())

    expect(result.current.form?.dateError).toBe('The due date must be in October 2026.')
    expect(setStatementDueDateMock).not.toHaveBeenCalled()

    act(() => result.current.setDate('2026-10-20'))
    expect(result.current.form?.dateError).toBeUndefined()
  })

  it.each(['2026-10-01', '2026-10-31'])('accepts %s, the edge of October', async (date) => {
    const { result } = renderForm()
    act(() => result.current.setDate(date))

    await act(async () => result.current.save())

    expect(setStatementDueDateMock).toHaveBeenCalledWith(CARD_ID, 2026, 10, { dueDate: date })
  })

  it('saves the date by year and month, closes and reports it', async () => {
    const { result, onSaved } = renderForm(NOVEMBER_UNSTORED)
    act(() => result.current.setDate('2026-11-25'))

    await act(async () => result.current.save())

    expect(setStatementDueDateMock).toHaveBeenCalledWith(CARD_ID, 2026, 11, { dueDate: '2026-11-25' })
    expect(result.current.form).toBeNull()
    expect(onSaved).toHaveBeenCalledWith('Due date saved')
  })

  it('clears with a null date, closes and reports it', async () => {
    const { result, onSaved } = renderForm()

    await act(async () => result.current.clear())

    expect(setStatementDueDateMock).toHaveBeenCalledWith(CARD_ID, 2026, 10, { dueDate: null })
    expect(result.current.form).toBeNull()
    expect(onSaved).toHaveBeenCalledWith('Due date cleared')
  })

  it('marks which action is pending and ignores a second submit or opening another row', () => {
    setStatementDueDateMock.mockReturnValue(never())
    const { result } = renderForm()

    act(() => result.current.clear())
    expect(result.current.form?.pendingAction).toBe('clear')

    act(() => result.current.save())
    act(() => result.current.clear())
    act(() => result.current.open(NOVEMBER_UNSTORED))

    expect(setStatementDueDateMock).toHaveBeenCalledTimes(1)
    expect(result.current.form?.statement).toBe(OCTOBER)
  })

  it("keeps the form and its value and shows the server's reason on a refusal", async () => {
    setStatementDueDateMock.mockRejectedValue(new ApiError("The October 2026 statement is paid, so its due date can't change.", 400))
    const { result, onSaved } = renderForm()
    act(() => result.current.setDate('2026-10-20'))

    await act(async () => result.current.save())

    expect(result.current.form?.error).toBe("The October 2026 statement is paid, so its due date can't change.")
    expect(result.current.form?.date).toBe('2026-10-20')
    expect(result.current.form?.pendingAction).toBeNull()
    expect(onSaved).not.toHaveBeenCalled()
  })

  it.each([
    ['succeeds', (request: SaveRequest) => request.resolve()],
    ['fails', (request: SaveRequest) => request.reject(new ApiError('Refused.', 400))],
  ])('leaves a form reopened on another month alone when the earlier request %s', async (_, settle) => {
    const request = deferred<void>()
    setStatementDueDateMock.mockReturnValue(request.promise)
    const { result } = renderForm()
    act(() => result.current.clear())
    act(() => result.current.close())
    act(() => result.current.open(NOVEMBER_UNSTORED))

    await act(async () => settle(request))

    expect(result.current.form?.statement).toBe(NOVEMBER_UNSTORED)
    expect(result.current.form?.error).toBeNull()
  })

  it('sends nothing without a card', () => {
    const { result } = renderForm(OCTOBER, null)

    act(() => result.current.save())

    expect(setStatementDueDateMock).not.toHaveBeenCalled()
  })
})
