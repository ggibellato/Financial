import { act, renderHook } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api/apiError'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { AccountStatementDto } from '../../api/types'
import { deferred } from '../../test-utils/deferred'
import { UNTRACKED_STATEMENT_FIGURES } from '../../test/statement'
import { useStatementMinimumPaymentForm } from '../useStatementMinimumPaymentForm'

const { setStatementMinimumPaymentMock } = vi.hoisted(() => ({
  setStatementMinimumPaymentMock: vi.fn<FinancialApiClient['setStatementMinimumPayment']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: { setStatementMinimumPayment: setStatementMinimumPaymentMock } as Partial<FinancialApiClient>,
}))

const CARD_ID = 'card-paypal'
const NOVEMBER: AccountStatementDto = {
  id: 's-nov', year: 2026, month: 11, total: 0, creditIn: 0, outstandingTotal: 0, creditCarried: 0, status: 'Unpaid', isPaid: false, settledOn: null, dueDate: '2026-11-30', dueDateSource: 'Calculated', dueDateEarliest: null, dueDateLatest: null, paidOn: null, paidAmount: null, paidFromAccountName: null, potLinkedTotal: null, investmentWithdrawalCount: 0, ...UNTRACKED_STATEMENT_FIGURES, minimumPayment: 5, minimumPaymentSource: 'Estimated',
}
const OCTOBER: AccountStatementDto = { ...NOVEMBER, id: 's-oct', month: 10 }

function renderForm(cardId: string | null = CARD_ID) {
  const onSaved = vi.fn()
  const hook = renderHook(() => useStatementMinimumPaymentForm(cardId, onSaved))
  act(() => hook.result.current.open(NOVEMBER))
  return { ...hook, onSaved }
}

describe('useStatementMinimumPaymentForm', () => {
  beforeEach(() => {
    setStatementMinimumPaymentMock.mockReset().mockResolvedValue(undefined)
  })

  it('opens with the minimum shown and is dirty only once it changes', () => {
    const { result } = renderForm()

    expect(result.current.form?.amount).toBe('5')
    expect(result.current.isDirty).toBe(false)
    act(() => result.current.setAmount('7.50'))
    expect(result.current.isDirty).toBe(true)
    act(() => result.current.setAmount('5'))
    expect(result.current.isDirty).toBe(false)
    act(() => result.current.setAmount('7.50'))
    act(() => result.current.close())
    expect(result.current.isDirty).toBe(false)
  })

  it('[AC P74-F03-part-payments-14] saves the typed minimum, closes and reports it', async () => {
    const { result, onSaved } = renderForm()

    act(() => result.current.setAmount('7.50'))
    await act(async () => result.current.save())

    expect(setStatementMinimumPaymentMock).toHaveBeenCalledExactlyOnceWith(CARD_ID, 2026, 11, 7.5)
    expect(onSaved).toHaveBeenCalledExactlyOnceWith('Minimum saved')
    expect(result.current.form).toBeNull()
  })

  it('[AC P74-F03-part-payments-14] clears the typed minimum', async () => {
    const { result, onSaved } = renderForm()

    await act(async () => result.current.clear())

    expect(setStatementMinimumPaymentMock).toHaveBeenCalledExactlyOnceWith(CARD_ID, 2026, 11, null)
    expect(onSaved).toHaveBeenCalledExactlyOnceWith('Minimum cleared')
  })

  it.each([
    ['0', 0],
    ['10000', 10000],
  ])('accepts %s', async (text, amount) => {
    const { result } = renderForm()

    act(() => result.current.setAmount(text))
    await act(async () => result.current.save())

    expect(setStatementMinimumPaymentMock).toHaveBeenCalledWith(CARD_ID, 2026, 11, amount)
  })

  it.each(['', '-0.01', '10000.01', '7.505', 'abc'])('rejects "%s" without sending it, until the amount changes', (text) => {
    const { result } = renderForm()

    act(() => result.current.setAmount(text))
    act(() => result.current.save())

    expect(result.current.form?.amountError).toBe('Enter an amount from 0.00 to 10,000.00 with up to 2 decimal places.')
    expect(result.current.failedValidations).toBe(1)
    expect(setStatementMinimumPaymentMock).not.toHaveBeenCalled()
    act(() => result.current.setAmount('7'))
    expect(result.current.form?.amountError).toBeUndefined()
  })

  it('keeps the amount and shows the server message when saving fails', async () => {
    setStatementMinimumPaymentMock.mockRejectedValue(new ApiError('This statement closed before tracking started.', 400))
    const { result, onSaved } = renderForm()

    act(() => result.current.setAmount('7.50'))
    await act(async () => result.current.save())

    expect(result.current.form).toMatchObject({ amount: '7.50', pendingAction: null, error: 'This statement closed before tracking started.' })
    expect(onSaved).not.toHaveBeenCalled()
  })

  it.each([
    ['save', "Couldn't save the minimum payment. Try again."],
    ['clear', "Couldn't clear the minimum payment. Try again."],
  ] as const)('names the action when a %s fails without a server message', async (action, message) => {
    setStatementMinimumPaymentMock.mockRejectedValue(null)
    const { result } = renderForm()

    await act(async () => result.current[action]())

    expect(result.current.form?.error).toBe(message)
  })

  it('ignores another save, clear or open while one is in flight', async () => {
    const request = deferred<void>()
    setStatementMinimumPaymentMock.mockReturnValue(request.promise)
    const { result } = renderForm()

    act(() => result.current.save())
    expect(result.current.form?.pendingAction).toBe('save')
    act(() => result.current.save())
    act(() => result.current.clear())
    act(() => result.current.open(OCTOBER))

    expect(setStatementMinimumPaymentMock).toHaveBeenCalledTimes(1)
    expect(result.current.form?.statement).toBe(NOVEMBER)
    await act(async () => request.resolve())
    expect(result.current.form).toBeNull()
  })

  it('sends nothing without a card', () => {
    const { result } = renderForm(null)

    act(() => result.current.save())

    expect(setStatementMinimumPaymentMock).not.toHaveBeenCalled()
  })
})
