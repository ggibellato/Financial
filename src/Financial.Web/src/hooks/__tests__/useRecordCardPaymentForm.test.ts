import { act, renderHook, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api/apiError'
import type { CardPaymentResult, FinancialApiClient } from '../../api/financialApiClient'
import type { AccountStatementDto, AccountTransferDto } from '../../api/types'
import { account, cardAccount, savingsAccount } from '../../test/account'
import { deferred, never } from '../../test-utils/deferred'
import { pinDate } from '../../test-utils/pinDate'
import { paymentSavedMessage, useRecordCardPaymentForm } from '../useRecordCardPaymentForm'

const { getAccountStatementsMock, createCardPaymentMock, updateCardPaymentMock } = vi.hoisted(() => ({
  getAccountStatementsMock: vi.fn<FinancialApiClient['getAccountStatements']>(),
  createCardPaymentMock: vi.fn<FinancialApiClient['createCardPayment']>(),
  updateCardPaymentMock: vi.fn<FinancialApiClient['updateCardPayment']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: {
    getAccountStatements: getAccountStatementsMock,
    createCardPayment: createCardPaymentMock,
    updateCardPayment: updateCardPaymentMock,
  } as Partial<FinancialApiClient>,
}))

const PAYPAL = { id: 'paypal', name: 'PayPal Credit', currency: 'GBP' }

function statement(year: number, month: number, fields: Partial<AccountStatementDto>): AccountStatementDto {
  return { year, month, status: 'Paid', closingDate: `${year}-${String(month).padStart(2, '0')}-05`, ...fields } as AccountStatementDto
}

const PRE_TRACKING_SEPTEMBER = statement(2026, 9, { closedBeforeTracking: true, isPaid: true, amountPaid: 40 })
const COVERED_OCTOBER = statement(2026, 10, { standardBalance: 20, requiredAmount: 20, amountPaid: 20, remainingRequired: 0 })
const SHORT_NOVEMBER = statement(2026, 11, { status: 'Unpaid', standardBalance: 52.93, requiredAmount: 52.93, amountPaid: 0, remainingRequired: 52.93 })
const COVERED_NOVEMBER = statement(2026, 11, { standardBalance: 52.93, requiredAmount: 52.93, amountPaid: 52.93, remainingRequired: 0 })
const OPEN_DECEMBER = statement(2026, 12, { status: 'Open', standardBalance: 113.24, amountPaid: 0, remainingRequired: null })

const PAYMENT: AccountTransferDto = {
  id: 'pay-1',
  date: '2026-11-17',
  sourceAccountId: 'barclays',
  sourceAccountName: 'Barclays',
  sourceCurrency: 'GBP',
  destinationAccountId: 'paypal',
  destinationAccountName: 'PayPal Credit',
  destinationCurrency: 'GBP',
  amount: 78.01,
  destinationAmount: 78.01,
  note: 'Part payment',
}

const RESULT: CardPaymentResult = {
  transferId: 'pay-1',
  amount: 78.01,
  lines: [
    { kind: 'Statement', year: 2026, month: 11, amount: 52.93 },
    { kind: 'Offer', expenseId: 'e1', description: 'Robert Dyas', offerEndDate: '2027-02-05', offerOwedAfter: 77.86, amount: 25.08 },
  ],
}

const accountsWithOffersOwed = (zeroPercentOffersOwed: number | null) => [
  account({ id: 'barclays', name: 'Barclays' }),
  account({ id: 'itau', name: 'Itaú', currency: 'BRL' }),
  savingsAccount({ id: 'chase', name: 'Chase Save' }),
  cardAccount({ id: 'paypal', name: 'PayPal Credit', tracksZeroPercentOffers: true, zeroPercentOffersOwed }),
]

type Rendered = { current: ReturnType<typeof useRecordCardPaymentForm> }

function renderForm(offersOwed: number | null = 102.94) {
  const accounts = accountsWithOffersOwed(offersOwed)
  const onSaved = vi.fn<(message: string) => void>()
  return { ...renderHook(() => useRecordCardPaymentForm(PAYPAL, accounts, onSaved)), onSaved }
}

async function openLoaded(result: Rendered) {
  act(() => result.current.open())
  await waitFor(() => expect(result.current.isLoading).toBe(false))
}

async function openEditLoaded(result: Rendered, transfer = PAYMENT) {
  act(() => result.current.openEdit(transfer))
  await waitFor(() => expect(result.current.isLoading).toBe(false))
}

describe('useRecordCardPaymentForm', () => {
  beforeEach(() => {
    pinDate('2026-11-17T12:00:00Z')
    getAccountStatementsMock.mockReset().mockResolvedValue([OPEN_DECEMBER, SHORT_NOVEMBER, COVERED_OCTOBER, PRE_TRACKING_SEPTEMBER])
    createCardPaymentMock.mockReset().mockResolvedValue(RESULT)
    updateCardPaymentMock.mockReset().mockResolvedValue(RESULT)
  })

  it('loads nothing and stays closed without a card', () => {
    const { result } = renderHook(() => useRecordCardPaymentForm(undefined, [], vi.fn()))

    act(() => result.current.open())

    expect(result.current.isOpen).toBe(false)
    expect(getAccountStatementsMock).not.toHaveBeenCalled()
  })

  it('opens on today with the oldest short statement’s remaining amount and no bank chosen', async () => {
    const older = statement(2026, 10, { standardBalance: 30, remainingRequired: 12.5, amountPaid: 17.5 })
    getAccountStatementsMock.mockResolvedValue([OPEN_DECEMBER, SHORT_NOVEMBER, older])
    const { result } = renderForm()

    await openLoaded(result)

    expect(result.current.values).toEqual({ date: '2026-11-17', amount: '12.50', bankId: '', note: '' })
    expect(result.current).toMatchObject({ isOpen: true, isEditing: false, isDirty: false, cardName: 'PayPal Credit', currency: 'GBP' })
    expect(getAccountStatementsMock).toHaveBeenCalledWith('paypal')
  })

  it('leaves the amount empty when no closed statement is short', async () => {
    getAccountStatementsMock.mockResolvedValue([OPEN_DECEMBER, COVERED_NOVEMBER])
    const { result } = renderForm()

    await openLoaded(result)

    expect(result.current.values.amount).toBe('')
  })

  it('keeps an amount typed before the statements load', async () => {
    const load = deferred<AccountStatementDto[]>()
    getAccountStatementsMock.mockReturnValue(load.promise)
    const { result } = renderForm()
    act(() => result.current.open())
    act(() => result.current.setField('amount', '30'))

    await act(async () => load.resolve([SHORT_NOVEMBER]))

    expect(result.current.values.amount).toBe('30')
    expect(result.current.isDirty).toBe(true)
  })

  it('offers only the banks that can pay, in the card’s currency', async () => {
    const { result } = renderForm()

    await openLoaded(result)

    expect(result.current.banks.map((bank) => bank.id)).toEqual(['barclays'])
  })

  it.each([
    ['a closed statement still owes its standard balance', [OPEN_DECEMBER, SHORT_NOVEMBER], 102.94, null],
    ['every closed statement is covered and an offer is owed', [OPEN_DECEMBER, COVERED_NOVEMBER, PRE_TRACKING_SEPTEMBER], 102.94, '2026-12-05'],
    ['no offer is owed', [OPEN_DECEMBER, COVERED_NOVEMBER], 0, null],
    ['the card has no offer figures', [OPEN_DECEMBER, COVERED_NOVEMBER], null, null],
  ])('warns that the payment goes to the offers first only when it does: %s', async (_, statements, offersOwed, expected) => {
    getAccountStatementsMock.mockResolvedValue(statements)
    const { result } = renderForm(offersOwed)

    await openLoaded(result)

    expect(result.current.offersFirstUntil).toBe(expected)
  })

  it('follows the chosen date: the closing day names that statement, the day after names the next one', async () => {
    getAccountStatementsMock.mockResolvedValue([OPEN_DECEMBER, COVERED_NOVEMBER])
    const { result } = renderForm()
    await openLoaded(result)

    act(() => result.current.setField('date', '2026-11-05'))
    const onClosingDay = result.current.offersFirstUntil
    act(() => result.current.setField('date', '2026-11-06'))
    const dayAfter = result.current.offersFirstUntil
    act(() => result.current.setField('date', ''))

    expect([onClosingDay, dayAfter, result.current.offersFirstUntil]).toEqual(['2026-11-05', '2026-12-05', null])
  })

  it('[AC P74-F03-part-payments-03] records the payment from the chosen bank and says how it was applied', async () => {
    const { result, onSaved } = renderForm()
    await openLoaded(result)
    act(() => result.current.setField('amount', '78.01'))
    act(() => result.current.setField('bankId', 'barclays'))

    act(() => result.current.submit())

    expect(result.current.isSaving).toBe(true)
    await waitFor(() => expect(onSaved).toHaveBeenCalledTimes(1))
    expect(createCardPaymentMock).toHaveBeenCalledWith({ cardId: 'paypal', bankId: 'barclays', date: '2026-11-17', amount: 78.01, note: null })
    expect(onSaved).toHaveBeenCalledWith('£78.01 recorded: £52.93 to the November statement, £25.08 to Robert Dyas (0% until 5 Feb 2027).')
    await waitFor(() => expect(result.current).toMatchObject({ isOpen: false, isSaving: false, isDirty: false }))
  })

  it('saves once while a save is running', async () => {
    createCardPaymentMock.mockReturnValue(never())
    const { result } = renderForm()
    await openLoaded(result)
    act(() => result.current.setField('bankId', 'barclays'))
    act(() => result.current.submit())

    act(() => result.current.submit())

    expect(createCardPaymentMock).toHaveBeenCalledTimes(1)
  })

  it('[AC P74-F03-part-payments-17] refuses an amount of 0, a future date and a missing bank without calling the API', async () => {
    const { result } = renderForm()
    await openLoaded(result)
    act(() => result.current.setField('amount', '0'))

    act(() => result.current.submit())
    expect(result.current.fieldErrors).toMatchObject({ amount: 'Enter an amount greater than 0.', bankId: 'Select a bank.' })

    act(() => result.current.setField('date', '2026-11-18'))
    act(() => result.current.submit())
    expect(result.current.fieldErrors.date).toBe('Date must not be in the future.')

    act(() => result.current.setField('date', '2026-11-17'))
    expect(result.current.fieldErrors).toMatchObject({ date: undefined, amount: 'Enter an amount greater than 0.' })
    act(() => result.current.setField('amount', '5'))
    act(() => result.current.submit())
    expect(result.current.fieldErrors).toEqual({ date: undefined, amount: undefined, bankId: 'Select a bank.' })
    expect(createCardPaymentMock).not.toHaveBeenCalled()
  })

  it.each([
    ['the server’s message', new ApiError('Barclays is inactive.', 400), 'Barclays is inactive.'],
    ['the general message when there is none', 'down', "The payment couldn't be saved. Try again."],
  ])('keeps the form and its values with %s when the save fails', async (_, error, message) => {
    createCardPaymentMock.mockRejectedValue(error)
    const { result, onSaved } = renderForm()
    await openLoaded(result)
    act(() => result.current.setField('bankId', 'barclays'))

    act(() => result.current.submit())

    await waitFor(() => expect(result.current.saveError).toBe(message))
    await waitFor(() => expect(result.current.isSaving).toBe(false))
    expect(result.current.isOpen).toBe(true)
    expect(result.current.values.bankId).toBe('barclays')
    expect(onSaved).not.toHaveBeenCalled()

    act(() => result.current.setField('note', 'again'))
    expect(result.current.saveError).toBeNull()
  })

  it('reports statements that fail to load, and loads them again on retry', async () => {
    getAccountStatementsMock.mockRejectedValueOnce(new Error('offline'))
    const { result } = renderForm()
    await openLoaded(result)
    expect(result.current.loadError).toBe('offline')

    act(() => result.current.retry())

    await waitFor(() => expect(result.current.values.amount).toBe('52.93'))
    expect(result.current.loadError).toBeNull()
  })

  it('starts over when cancelled and opened again', async () => {
    const { result } = renderForm()
    await openLoaded(result)
    act(() => result.current.setField('note', 'x'))
    expect(result.current.isDirty).toBe(true)

    act(() => result.current.cancel())
    expect(result.current).toMatchObject({ isOpen: false, isDirty: false })
    await openLoaded(result)

    expect(result.current.values.note).toBe('')
  })

  describe('editing a recorded payment', () => {
    it('opens with the payment’s own values and saves the change to it', async () => {
      const { result, onSaved } = renderForm()
      await openEditLoaded(result)
      expect(result.current).toMatchObject({ isEditing: true, isDirty: false, openedBankId: 'barclays', cardName: 'PayPal Credit' })
      expect(result.current.values).toEqual({ date: '2026-11-17', amount: '78.01', bankId: 'barclays', note: 'Part payment' })

      act(() => result.current.setField('note', '  '))
      expect(result.current.isDirty).toBe(true)
      act(() => result.current.submit())

      await waitFor(() => expect(onSaved).toHaveBeenCalledTimes(1))
      expect(updateCardPaymentMock).toHaveBeenCalledWith('pay-1', { cardId: 'paypal', bankId: 'barclays', date: '2026-11-17', amount: 78.01, note: null })
      expect(createCardPaymentMock).not.toHaveBeenCalled()
    })

    it('opens from the bank’s screen, where no card is given', async () => {
      const { result } = renderHook(() => useRecordCardPaymentForm(undefined, accountsWithOffersOwed(0), vi.fn()))

      await openEditLoaded(result, { ...PAYMENT, note: null })

      expect(getAccountStatementsMock).toHaveBeenCalledWith('paypal')
      expect(result.current.values.note).toBe('')
    })

    it('does not count a statement another payment covers to the penny as owed', async () => {
      getAccountStatementsMock.mockResolvedValue([OPEN_DECEMBER, { ...COVERED_NOVEMBER, amountPaid: 130.94 }])
      const { result } = renderForm()

      await openEditLoaded(result)

      expect(130.94 - PAYMENT.amount).toBeLessThan(52.93)
      expect(result.current.offersFirstUntil).toBe('2026-12-05')
    })

    it('counts towards only the last statement closed before it, so an older covered one stays covered', async () => {
      pinDate('2026-12-15T12:00:00Z')
      const coveredDecember = { ...OPEN_DECEMBER, status: 'Paid', standardBalance: 0, amountPaid: 78.01, remainingRequired: 0 }
      getAccountStatementsMock.mockResolvedValue([statement(2027, 1, { status: 'Open' }), coveredDecember, COVERED_NOVEMBER])
      const { result } = renderForm()

      await openEditLoaded(result, { ...PAYMENT, date: '2026-12-10' })

      expect(result.current.offersFirstUntil).toBe('2027-01-05')
    })

    it('counts the statement this payment covers as owed again, unless the payment came before it closed', async () => {
      getAccountStatementsMock.mockResolvedValue([OPEN_DECEMBER, COVERED_NOVEMBER])
      const { result } = renderForm()
      await openEditLoaded(result, { ...PAYMENT, amount: 52.93 })
      const coveredByIt = result.current.offersFirstUntil

      await openEditLoaded(result, { ...PAYMENT, id: 'pay-2', date: '2026-11-05' })
      act(() => result.current.setField('date', '2026-11-17'))

      expect([coveredByIt, result.current.offersFirstUntil]).toEqual([null, '2026-12-05'])
    })
  })
})

describe('paymentSavedMessage', () => {
  const CLOSING = [
    { ...COVERED_NOVEMBER, closingDate: '2026-11-05' },
    { ...OPEN_DECEMBER, closingDate: '2026-12-05' },
  ]
  const messageFor = (lines: CardPaymentResult['lines'], date = '2026-11-17') => paymentSavedMessage({ transferId: 't', amount: 100, lines }, date, CLOSING, 'GBP')

  it('names purchases by the last closing date before the payment, whichever later statements they are on', () => {
    expect(
      messageFor([
        { kind: 'NewPurchases', year: 2026, month: 12, amount: 60.1 },
        { kind: 'NewPurchases', year: 2027, month: 1, amount: 39.9 },
      ]),
    ).toBe('£100.00 recorded: £100.00 to purchases since 5 Nov 2026.')
  })

  it('calls them new purchases when nothing closed before them', () => {
    expect(messageFor([{ kind: 'NewPurchases', year: 2026, month: 11, amount: 100 }], '2026-11-05')).toBe('£100.00 recorded: £100.00 to new purchases.')
  })

  it('[AC P74-F03-part-payments-06] says what is left as card credit', () => {
    expect(
      messageFor([
        { kind: 'Statement', year: 2026, month: 11, amount: 90 },
        { kind: 'Credit', amount: 10 },
      ]),
    ).toBe('£100.00 recorded: £90.00 to the November statement. £10.00 is more than the card owes; it is kept as card credit.')
  })

  it('[AC P74-F03-part-payments-23] says what went to earlier statements', () => {
    expect(
      messageFor([
        { kind: 'NewPurchases', year: 2026, month: 12, amount: 75 },
        { kind: 'EarlierStatements', amount: 15 },
        { kind: 'Credit', amount: 10 },
      ]),
    ).toBe(
      '£100.00 recorded: £75.00 to purchases since 5 Nov 2026, £15.00 to earlier statements. £10.00 is more than the card owes; it is kept as card credit.',
    )
  })

  it('says only the credit when the card owes nothing', () => {
    expect(messageFor([{ kind: 'Credit', amount: 100 }])).toBe('£100.00 recorded. £100.00 is more than the card owes; it is kept as card credit.')
  })
})
