import { act, renderHook, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api/apiError'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { CardStatementDto } from '../../api/types'
import { account, cardAccount } from '../../test/account'
import { never } from '../../test-utils/deferred'
import { pinDate } from '../../test-utils/pinDate'
import { STATEMENTS_LOAD_ERROR, useCardStatements, type StoredStatement } from '../useCardStatements'
import { UNTRACKED_STATEMENT_FIGURES } from '../../test/statement'

const { getAccountStatementsMock, getAccountsMock, markCardStatementPaidMock, unmarkCardStatementPaidMock, settlePotWithdrawalsMock, unsettlePotWithdrawalsMock } =
  vi.hoisted(() => ({
    getAccountStatementsMock: vi.fn<FinancialApiClient['getAccountStatements']>(),
    getAccountsMock: vi.fn<FinancialApiClient['getAccounts']>(),
    markCardStatementPaidMock: vi.fn<FinancialApiClient['markCardStatementPaid']>(),
    unmarkCardStatementPaidMock: vi.fn<FinancialApiClient['unmarkCardStatementPaid']>(),
    settlePotWithdrawalsMock: vi.fn<FinancialApiClient['settlePotWithdrawals']>(),
    unsettlePotWithdrawalsMock: vi.fn<FinancialApiClient['unsettlePotWithdrawals']>(),
  }))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: {
    getAccountStatements: getAccountStatementsMock,
    getAccounts: getAccountsMock,
    markCardStatementPaid: markCardStatementPaidMock,
    unmarkCardStatementPaid: unmarkCardStatementPaidMock,
    settlePotWithdrawals: settlePotWithdrawalsMock,
    unsettlePotWithdrawals: unsettlePotWithdrawalsMock,
  } as Partial<FinancialApiClient>,
}))

const CARD_ID = 'card-amex'

const OCTOBER: StoredStatement = {
  creditIn: 0, creditCarried: 0, status: 'Unpaid', paidAmount: null, id: 's-oct', year: 2026, month: 10, total: 210.45, outstandingTotal: 210.45, isPaid: false, settledOn: null, dueDate: '2026-11-03', dueDateSource: null, dueDateEarliest: null, dueDateLatest: null, paidOn: null, paidFromAccountName: null, potLinkedTotal: null, potWithdrawals: [], ...UNTRACKED_STATEMENT_FIGURES,
}
const SEPTEMBER: StoredStatement = {
  creditIn: 0, creditCarried: 0, status: 'Paid', paidAmount: 512.3, id: 's-sep', year: 2026, month: 9, total: 512.3, outstandingTotal: 0, isPaid: true, settledOn: null, dueDate: null, dueDateSource: null, dueDateEarliest: null, dueDateLatest: null, paidOn: '2026-10-12', paidFromAccountName: 'Barclays', potLinkedTotal: null, potWithdrawals: [], ...UNTRACKED_STATEMENT_FIGURES,
}
const AUGUST: StoredStatement = {
  ...OCTOBER, id: 's-aug', month: 8, total: -35, outstandingTotal: 0, status: 'NothingDue', dueDate: null,
  potLinkedTotal: null, potWithdrawals: [{ operationId: 'op1', potsAccountName: 'Reserva', potName: 'Investimento', amount: 120 }],
}

const ACCOUNTS = [
  account({ id: 'barclays', name: 'Barclays' }),
  cardAccount({ id: CARD_ID, name: 'BA Amex' }),
  account({ id: 'closed', name: 'Closed', isActive: false }),
]

const PAID_STATEMENT: CardStatementDto = {
  id: 's-oct', creditCardId: CARD_ID, creditCardName: 'BA Amex', year: 2026, month: 10, isPaid: true, settledOn: null, outstandingTotal: 0, accumulatedOutstandingTotal: 0,
}

async function renderLoaded(onChanged = vi.fn()) {
  const hook = renderHook(() => useCardStatements(CARD_ID, onChanged))
  await waitFor(() => expect(hook.result.current.statements).toHaveLength(2))
  return hook
}

async function failPaymentAndReload(result: { current: ReturnType<typeof useCardStatements> }) {
  markCardStatementPaidMock.mockRejectedValueOnce(new ApiError('Something went wrong on the server.', 500))
  getAccountStatementsMock.mockRejectedValueOnce(new Error('Network down'))
  act(() => result.current.openPayForm(OCTOBER))
  act(() => result.current.setPayField('bankId', 'barclays'))
  act(() => result.current.submitPayForm())
  await waitFor(() => expect(result.current.error).not.toBeNull())
}

describe('useCardStatements', () => {
  beforeEach(() => {
    pinDate('2026-10-15T12:00:00+01:00')
    getAccountStatementsMock.mockReset().mockResolvedValue([OCTOBER, SEPTEMBER])
    getAccountsMock.mockReset().mockResolvedValue(ACCOUNTS)
    markCardStatementPaidMock.mockReset()
    unmarkCardStatementPaidMock.mockReset()
    settlePotWithdrawalsMock.mockReset()
    unsettlePotWithdrawalsMock.mockReset()
  })

  it('loads nothing without a card', () => {
    const { result } = renderHook(() => useCardStatements(null, vi.fn()))

    expect(result.current.isLoading).toBe(false)
    expect(getAccountStatementsMock).not.toHaveBeenCalled()
    expect(getAccountsMock).not.toHaveBeenCalled()
  })

  it.each([
    ['a card', CARD_ID, true],
    ['no card', null, false],
  ])('reports loading on the first render with %s', (_, cardId, loading) => {
    const seen: boolean[] = []

    renderHook(() => {
      seen.push(useCardStatements(cardId, vi.fn()).isLoading)
    })

    expect(seen[0]).toBe(loading)
  })

  it('loads the statements and the banks that may pay', async () => {
    const { result } = await renderLoaded()

    expect(getAccountStatementsMock).toHaveBeenCalledWith(CARD_ID)
    await waitFor(() => expect(result.current.payers.map((bank) => bank.id)).toEqual(['barclays', 'closed']))
  })

  it('reports a failed load and reloads on retry', async () => {
    getAccountStatementsMock.mockRejectedValueOnce('offline')
    const { result } = renderHook(() => useCardStatements(CARD_ID, vi.fn()))

    await waitFor(() => expect(result.current.error).toBe(STATEMENTS_LOAD_ERROR))
    act(() => result.current.retry())

    await waitFor(() => expect(result.current.statements).toHaveLength(2))
  })

  it('opens the pay form on today, clean until a field changes', async () => {
    const { result } = await renderLoaded()

    act(() => result.current.openPayForm(OCTOBER))

    expect(result.current.payForm).toMatchObject({ bankId: '', date: '2026-10-15' })
    expect(result.current.isFormDirty).toBe(false)

    act(() => result.current.setPayField('bankId', 'barclays'))

    expect(result.current.isFormDirty).toBe(true)
  })

  it('asks for a bank and refuses a future date without calling the API', async () => {
    const { result } = await renderLoaded()
    act(() => result.current.openPayForm(OCTOBER))
    act(() => result.current.setPayField('date', '2026-10-16'))

    act(() => result.current.submitPayForm())

    expect(result.current.payForm?.fieldErrors).toEqual({ bankId: 'Select a bank.', date: 'Date must not be in the future.' })
    expect(result.current.failedSubmit).toEqual({ firstInvalidField: 'bankId' })
    expect(markCardStatementPaidMock).not.toHaveBeenCalled()

    act(() => result.current.setPayField('bankId', 'barclays'))
    expect(result.current.payForm?.fieldErrors.date).toBe('Date must not be in the future.')
    act(() => result.current.setPayField('date', ''))
    act(() => result.current.submitPayForm())

    expect(result.current.payForm?.fieldErrors.date).toBe('Enter a date.')
    expect(result.current.failedSubmit).toEqual({ firstInvalidField: 'date' })
  })

  it('pays with the chosen bank and date, then closes, reloads and reports it', async () => {
    const onChanged = vi.fn()
    markCardStatementPaidMock.mockResolvedValue(PAID_STATEMENT)
    const { result } = await renderLoaded(onChanged)
    act(() => result.current.openPayForm(OCTOBER))
    act(() => result.current.setPayField('bankId', 'barclays'))
    act(() => result.current.setPayField('date', '2026-10-12'))

    act(() => result.current.submitPayForm())

    expect(result.current.payForm?.isSaving).toBe(true)
    await waitFor(() => expect(result.current.payForm).toBeNull())
    expect(result.current.savedCount).toBe(1)
    expect(markCardStatementPaidMock).toHaveBeenCalledWith('s-oct', { paymentSourceBankId: 'barclays', date: '2026-10-12' })
    expect(onChanged).toHaveBeenCalledWith('Statement paid')
    expect(getAccountStatementsMock).toHaveBeenCalledTimes(2)
  })

  it('settles the pot withdrawals with the chosen bank and date, then closes, reloads and reports it', async () => {
    const onChanged = vi.fn()
    settlePotWithdrawalsMock.mockResolvedValue({ ...PAID_STATEMENT, isPaid: false, settledOn: '2026-10-12' })
    const { result } = await renderLoaded(onChanged)
    act(() => result.current.openSettleForm(AUGUST))
    act(() => result.current.setPayField('bankId', 'barclays'))
    act(() => result.current.setPayField('date', '2026-10-12'))

    act(() => result.current.submitPayForm())

    await waitFor(() => expect(result.current.payForm).toBeNull())
    expect(settlePotWithdrawalsMock).toHaveBeenCalledWith('s-aug', { paymentSourceBankId: 'barclays', date: '2026-10-12' })
    expect(markCardStatementPaidMock).not.toHaveBeenCalled()
    expect(onChanged).toHaveBeenCalledWith('Pot withdrawals settled')
  })

  it('keeps the settle form with the reason when settling is refused', async () => {
    settlePotWithdrawalsMock.mockRejectedValue(new ApiError('This statement now has an amount to pay; mark it paid instead.', 409))
    const { result } = await renderLoaded()
    act(() => result.current.openSettleForm(AUGUST))
    act(() => result.current.setPayField('bankId', 'barclays'))

    act(() => result.current.submitPayForm())

    await waitFor(() => expect(result.current.payForm?.error).toBe('This statement now has an amount to pay; mark it paid instead.'))
    expect(result.current.payForm?.kind).toBe('settle')
  })

  it('unmarks a settled statement through unsettle and reports it', async () => {
    const onChanged = vi.fn()
    unsettlePotWithdrawalsMock.mockResolvedValue({ ...PAID_STATEMENT, isPaid: false })
    const { result } = await renderLoaded(onChanged)

    act(() => result.current.requestUnmark({ ...AUGUST, settledOn: '2026-09-03' }))
    act(() => result.current.confirmUnmark())

    await waitFor(() => expect(result.current.unmark).toBeNull())
    expect(unsettlePotWithdrawalsMock).toHaveBeenCalledWith('s-aug')
    expect(unmarkCardStatementPaidMock).not.toHaveBeenCalled()
    expect(onChanged).toHaveBeenCalledWith('Statement unmarked as settled')
  })

  it('keeps the form and shows the reason when the payment is refused', async () => {
    markCardStatementPaidMock.mockRejectedValue(new ApiError('This statement is already paid.', 409))
    const { result } = await renderLoaded()
    act(() => result.current.openPayForm(OCTOBER))
    act(() => result.current.setPayField('bankId', 'barclays'))

    act(() => result.current.submitPayForm())

    await waitFor(() => expect(result.current.payForm?.error).toBe('This statement is already paid.'))
    expect(result.current.payForm?.isSaving).toBe(false)
    expect(result.current.payForm?.bankId).toBe('barclays')
    await waitFor(() => expect(getAccountStatementsMock).toHaveBeenCalledTimes(2))
  })

  it.each([
    ['a refused payment', new ApiError('The paying account must be in the card\'s currency (GBP).', 400)],
    ['a server error', new ApiError('Something went wrong on the server.', 500)],
  ])('reloads the statements after %s and keeps the reason on the form', async (_, failure) => {
    markCardStatementPaidMock.mockRejectedValue(failure)
    const { result } = await renderLoaded()
    act(() => result.current.openPayForm(OCTOBER))
    act(() => result.current.setPayField('bankId', 'barclays'))

    act(() => result.current.submitPayForm())

    await waitFor(() => expect(getAccountStatementsMock).toHaveBeenCalledTimes(2))
    await waitFor(() => expect(result.current.payForm?.isSaving).toBe(false))
    expect(result.current.payForm?.error).toBe(failure.message)
    expect(result.current.payForm?.bankId).toBe('barclays')
  })

  it('clears the reload error once a later payment and its reload succeed', async () => {
    const { result } = await renderLoaded()

    await failPaymentAndReload(result)

    expect(result.current.statements).toHaveLength(2)

    markCardStatementPaidMock.mockResolvedValueOnce(PAID_STATEMENT)
    getAccountStatementsMock.mockResolvedValueOnce([{ ...OCTOBER, status: 'Paid', isPaid: true }, SEPTEMBER])
    act(() => result.current.submitPayForm())

    await waitFor(() => expect(result.current.statements[0].status).toBe('Paid'))
    expect(result.current.payForm).toBeNull()
    expect(result.current.error).toBeNull()
  })

  it('keeps the statements on screen while a failed reload is retried', async () => {
    const { result } = await renderLoaded()
    await failPaymentAndReload(result)
    getAccountStatementsMock.mockReturnValue(never())

    act(() => result.current.retry())

    expect(result.current.statements).toHaveLength(2)
    expect(result.current.isLoading).toBe(false)
  })

  it('ignores opening another payment while one is saving', async () => {
    markCardStatementPaidMock.mockReturnValue(never())
    const { result } = await renderLoaded()
    act(() => result.current.openPayForm(OCTOBER))
    act(() => result.current.setPayField('bankId', 'barclays'))
    act(() => result.current.submitPayForm())

    act(() => result.current.openPayForm({ ...OCTOBER, id: 's-nov', month: 11 }))

    expect(result.current.payForm?.statement.id).toBe('s-oct')
  })

  it('drops an open payment and unmark request when the card changes', async () => {
    const { result, rerender } = renderHook(({ cardId }) => useCardStatements(cardId, vi.fn()), { initialProps: { cardId: CARD_ID as string | null } })
    await waitFor(() => expect(result.current.statements).toHaveLength(2))
    act(() => result.current.openPayForm(OCTOBER))
    act(() => result.current.requestUnmark(SEPTEMBER))
    act(() => result.current.dueDateForm.open(OCTOBER))
    act(() => result.current.minimumPaymentForm.open(OCTOBER))

    rerender({ cardId: null })

    expect(result.current.payForm).toBeNull()
    expect(result.current.unmark).toBeNull()
    expect(result.current.dueDateForm.form).toBeNull()
    expect(result.current.minimumPaymentForm.form).toBeNull()
  })

  it('closes the pay and due date forms together', async () => {
    const { result } = await renderLoaded()
    act(() => result.current.openPayForm(OCTOBER))
    act(() => result.current.dueDateForm.open(OCTOBER))

    act(() => result.current.closeForms())

    expect(result.current.payForm).toBeNull()
    expect(result.current.dueDateForm.form).toBeNull()
  })

  it('is dirty while the due date form has changes', async () => {
    const { result } = await renderLoaded()
    act(() => result.current.dueDateForm.open(OCTOBER))

    act(() => result.current.dueDateForm.setDate('2026-11-05'))

    expect(result.current.isFormDirty).toBe(true)
  })

  it('closes the minimum payment form with the others', async () => {
    const { result } = await renderLoaded()
    act(() => result.current.minimumPaymentForm.open(OCTOBER))

    act(() => result.current.closeForms())

    expect(result.current.minimumPaymentForm.form).toBeNull()
  })

  it('is dirty while the minimum payment form has changes', async () => {
    const { result } = await renderLoaded()
    act(() => result.current.minimumPaymentForm.open(OCTOBER))
    expect(result.current.isFormDirty).toBe(false)

    act(() => result.current.minimumPaymentForm.setAmount('7.50'))

    expect(result.current.isFormDirty).toBe(true)
  })

  it('holds the unmark request while it is being sent', async () => {
    unmarkCardStatementPaidMock.mockReturnValue(never())
    const { result } = await renderLoaded()
    act(() => result.current.requestUnmark(SEPTEMBER))

    act(() => result.current.confirmUnmark())
    act(() => result.current.cancelUnmark())

    expect(result.current.unmark?.isBusy).toBe(true)
  })

  it('unmarks after confirmation, then reloads and reports it', async () => {
    const onChanged = vi.fn()
    unmarkCardStatementPaidMock.mockResolvedValue({ ...PAID_STATEMENT, id: 's-sep', isPaid: false })
    const { result } = await renderLoaded(onChanged)

    act(() => result.current.requestUnmark(SEPTEMBER))
    act(() => result.current.confirmUnmark())

    await waitFor(() => expect(result.current.unmark).toBeNull())
    expect(unmarkCardStatementPaidMock).toHaveBeenCalledWith('s-sep')
    expect(onChanged).toHaveBeenCalledWith('Statement unmarked')
  })

  it('keeps the unmark request open with the reason when it fails, and cancels it', async () => {
    unmarkCardStatementPaidMock.mockRejectedValue(new ApiError('The payment for this statement was changed elsewhere. Reload and try again.', 409))
    const { result } = await renderLoaded()
    act(() => result.current.requestUnmark(SEPTEMBER))

    act(() => result.current.confirmUnmark())

    await waitFor(() => expect(result.current.unmark?.error).toBe('The payment for this statement was changed elsewhere. Reload and try again.'))
    await waitFor(() => expect(getAccountStatementsMock).toHaveBeenCalledTimes(2))

    act(() => result.current.cancelUnmark())

    expect(result.current.unmark).toBeNull()
  })

  it('reloads the statements after an unmark fails for a reason other than a conflict', async () => {
    unmarkCardStatementPaidMock.mockRejectedValue(new ApiError('Something went wrong on the server.', 500))
    const { result } = await renderLoaded()
    act(() => result.current.requestUnmark(SEPTEMBER))

    act(() => result.current.confirmUnmark())

    await waitFor(() => expect(getAccountStatementsMock).toHaveBeenCalledTimes(2))
    await waitFor(() => expect(result.current.unmark?.isBusy).toBe(false))
    expect(result.current.unmark?.error).toBe('Something went wrong on the server.')
  })
})
