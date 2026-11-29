import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { pinDate } from '../../test-utils/pinDate'
import {
  balanceBeforeHint,
  validateBalanceTransaction,
  withdrawalPreviewFigures,
  withdrawalPreviewPrompt,
  type BalanceTransactionInput,
  type WithdrawalPreviewState,
} from '../balanceTransactions'

const DEPOSIT: BalanceTransactionInput = {
  formType: 'Deposit',
  formDate: '2026-11-05',
  formAmount: '1000',
  formFees: '',
  formWithheld: '',
  formBalanceBefore: '',
}

const WITHDRAWAL: BalanceTransactionInput = { ...DEPOSIT, formType: 'Withdrawal', formAmount: '3000', formBalanceBefore: '12000' }

describe('validateBalanceTransaction', () => {
  beforeEach(() => pinDate('2026-11-10T12:00:00Z'))
  afterEach(() => vi.useRealTimers())

  it('accepts a valid deposit and a valid withdrawal', () => {
    expect(validateBalanceTransaction(DEPOSIT)).toEqual({})
    expect(validateBalanceTransaction({ ...WITHDRAWAL, formWithheld: '75' })).toEqual({})
  })

  it.each([
    ['', 'Enter a date.'],
    ['2026-11-11', 'Date must not be in the future.'],
  ])('[AC P69-F02-deposits-and-withdrawals-15] rejects the date %j', (formDate, message) => {
    expect(validateBalanceTransaction({ ...DEPOSIT, formDate }).formDate).toBe(message)
  })

  it.each([
    ['', 'Enter an amount greater than 0.'],
    ['0', 'Enter an amount greater than 0.'],
    ['-5', 'Enter an amount greater than 0.'],
    ['10.005', 'Enter an amount with up to 2 decimals.'],
    ['1000000000.01', 'Enter an amount of 1,000,000,000 or less.'],
  ])('[AC P69-F02-deposits-and-withdrawals-15] rejects the amount %j', (formAmount, message) => {
    expect(validateBalanceTransaction({ ...DEPOSIT, formAmount }).formAmount).toBe(message)
  })

  it.each(['0.01', '1000000000'])('accepts the boundary amount %s', (formAmount) => {
    expect(validateBalanceTransaction({ ...DEPOSIT, formAmount }).formAmount).toBeUndefined()
  })

  it('rejects negative or over-precise fees on a deposit', () => {
    expect(validateBalanceTransaction({ ...DEPOSIT, formFees: '-1' }).formFees).toBe('Enter fees of 0 or more.')
    expect(validateBalanceTransaction({ ...DEPOSIT, formFees: '1.234' }).formFees).toBe('Enter an amount with up to 2 decimals.')
  })

  it.each([
    ['-1', 'Enter IR withheld of 0 or more.'],
    ['3000', 'IR withheld must be less than the amount.'],
  ])('[AC P69-F02-deposits-and-withdrawals-15] rejects IR withheld %s on a 3,000 withdrawal', (formWithheld, message) => {
    expect(validateBalanceTransaction({ ...WITHDRAWAL, formWithheld }).formWithheld).toBe(message)
  })

  it.each([
    ['', 'Enter the balance just before the withdrawal.'],
    ['2999.99', 'Balance before withdrawal must be at least the amount withdrawn.'],
    ['12000.001', 'Enter the balance just before the withdrawal, with up to 2 decimals.'],
  ])('[AC P69-F02-deposits-and-withdrawals-15] rejects the balance before %j', (formBalanceBefore, message) => {
    expect(validateBalanceTransaction({ ...WITHDRAWAL, formBalanceBefore }).formBalanceBefore).toBe(message)
  })

  it('accepts a balance before equal to the amount', () => {
    expect(validateBalanceTransaction({ ...WITHDRAWAL, formBalanceBefore: '3000' })).toEqual({})
  })
})

const FIGURES = { balanceOnDate: 12000, balanceEntryDate: '2026-11-01', costRemoved: 2500, realisedGain: -50, realisedGainNet: -75 }

function previewState(overrides: Partial<WithdrawalPreviewState>): WithdrawalPreviewState {
  return { preview: null, isBalanceLoading: false, isUpdating: false, error: null, ...overrides }
}

describe('balanceBeforeHint', () => {
  it.each([
    ['a typed value', true, previewState({ isBalanceLoading: true, error: 'x' }), 'The balance XP showed just before this withdrawal.'],
    ['a lookup for a new date in progress', false, previewState({ isBalanceLoading: true }), 'Getting your balance on this date…'],
    ['a refresh of the figures only', false, previewState({ isUpdating: true, preview: FIGURES }), 'From your balance on 01/11/2026. Change it if XP shows a different balance just before this withdrawal.'],
    ['a failed refresh of the figures with the balance known', false, previewState({ error: 'x', preview: FIGURES }), 'From your balance on 01/11/2026. Change it if XP shows a different balance just before this withdrawal.'],
    ['a failed lookup', false, previewState({ error: 'x' }), "Couldn't get your balance for this date. Enter the balance just before the withdrawal."],
    ['no lookup yet', false, previewState({}), 'The balance XP showed just before this withdrawal.'],
    ['no entry before the date', false, previewState({ preview: { ...FIGURES, balanceOnDate: null, balanceEntryDate: null } }), 'No balance recorded before this date. Enter the balance just before the withdrawal.'],
  ])('describes %s', (_, isTyped, state, expected) => {
    expect(balanceBeforeHint(isTyped, state)).toBe(expected)
  })
})

describe('withdrawal preview line', () => {
  it('gives the figures once the server returns them', () => {
    expect(withdrawalPreviewFigures(previewState({ preview: FIGURES }))).toEqual({ costRemoved: 2500, realisedGain: -50, realisedGainNet: -75 })
  })

  it('asks for the amount and balance until the figures are available', () => {
    const state = previewState({ preview: { ...FIGURES, costRemoved: null } })
    expect(withdrawalPreviewFigures(state)).toBeNull()
    expect(withdrawalPreviewPrompt(state)).toBe('Enter the amount and the balance before to see the realised gain.')
  })

  it('says the preview failed instead of showing older figures', () => {
    const state = previewState({ preview: FIGURES, error: 'x' })
    expect(withdrawalPreviewFigures(state)).toBeNull()
    expect(withdrawalPreviewPrompt(state)).toBe("Couldn't work out the realised gain. You can still save.")
  })
})
