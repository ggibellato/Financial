import type { WithdrawalPreviewDto } from '../api/types'
import { formatAmount, formatShortDateUtc, hasAtMostTwoDecimals, parseValidatedNumber } from './formatters'
import { amountError, paymentDateError } from './validators'

export type BalanceTransactionType = 'Deposit' | 'Withdrawal'

export const BALANCE_TRANSACTION_TYPES: readonly { value: BalanceTransactionType; label: string }[] = [
  { value: 'Deposit', label: 'Deposit' },
  { value: 'Withdrawal', label: 'Withdrawal' },
]

export function isBalanceTransactionType(type: string): type is BalanceTransactionType {
  return type === 'Deposit' || type === 'Withdrawal'
}

export const MAX_AMOUNT = 1_000_000_000

export interface WithdrawalPreviewState {
  preview: WithdrawalPreviewDto | null
  isLoading: boolean
  error: string | null
}

export const BALANCE_TRANSACTION_COPY = {
  newFormTitle: 'New transaction',
  editFormTitle: { Deposit: 'Edit deposit', Withdrawal: 'Edit withdrawal' },
  addSubmit: { Deposit: 'Add deposit', Withdrawal: 'Add withdrawal' },
  savedToast: { Deposit: 'Deposit saved', Withdrawal: 'Withdrawal saved' },
  noun: { Deposit: 'deposit', Withdrawal: 'withdrawal' },
  amountHint: {
    Deposit: "Only new money you add. Reinvested payouts that stay in the balance aren't recorded.",
    Withdrawal: 'The gross amount taken out. If XP shows only the net amount received, enter it here with IR withheld 0.',
  },
  balanceBeforeHint: 'The balance XP showed just before this withdrawal.',
  balanceLoadingHint: 'Getting your balance on this date…',
  balanceFailedHint: "Couldn't get your balance for this date. Enter the balance just before the withdrawal.",
  noBalanceHint: 'No balance recorded before this date. Enter the balance just before the withdrawal.',
  previewIncomplete: 'Enter the amount and the balance before to see the realised gain.',
  previewFailed: "Couldn't work out the realised gain. You can still save.",
  previewUpdating: 'Updating…',
  emptyText: "No deposits or withdrawals yet. Add the money you've put into this holding.",
  loadFallback: 'Unable to load transactions.',
  saveFallback: "Couldn't save the transaction. Your entry is still in the form.",
  deleteFailedNoun: 'transaction',
} as const

export function balanceBeforeHint(isTyped: boolean, { preview, isLoading, error }: WithdrawalPreviewState): string {
  const copy = BALANCE_TRANSACTION_COPY
  if (isTyped) return copy.balanceBeforeHint
  if (isLoading) return copy.balanceLoadingHint
  if (error) return copy.balanceFailedHint
  if (!preview) return copy.balanceBeforeHint
  return preview.balanceEntryDate
    ? `From your balance on ${formatShortDateUtc(preview.balanceEntryDate)}. Change it if XP shows a different balance just before this withdrawal.`
    : copy.noBalanceHint
}

function signedAmount(value: number, currency: string): string {
  return `${value > 0 ? '+' : ''}${formatAmount(value, currency)}`
}

export function withdrawalPreviewLine({ preview, isLoading, error }: WithdrawalPreviewState, currency: string): string {
  const copy = BALANCE_TRANSACTION_COPY
  if (error) return copy.previewFailed
  const { costRemoved = null, realisedGain = null, realisedGainNet = null } = preview ?? {}
  const line =
    costRemoved === null || realisedGain === null || realisedGainNet === null
      ? copy.previewIncomplete
      : `Cost removed ${formatAmount(costRemoved, currency)} · Realised gain ${signedAmount(realisedGain, currency)} (net ${signedAmount(realisedGainNet, currency)})`
  return isLoading ? `${line} ${copy.previewUpdating}` : line
}

export function deleteMessage(type: BalanceTransactionType): string {
  const noun = BALANCE_TRANSACTION_COPY.noun[type]
  return `Delete this ${noun}? Realised gains of later withdrawals will be recalculated.`
}

export type BalanceTransactionField = 'formDate' | 'formAmount' | 'formFees' | 'formWithheld' | 'formBalanceBefore'

export const BALANCE_TRANSACTION_FIELDS: readonly BalanceTransactionField[] = [
  'formDate',
  'formAmount',
  'formFees',
  'formWithheld',
  'formBalanceBefore',
]

export type BalanceTransactionInput = Record<BalanceTransactionField, string> & { formType: BalanceTransactionType }

function optionalMoneyError(value: string, negativeMessage: string): string | undefined {
  if (!value.trim()) return undefined
  if (parseValidatedNumber(value, { min: 0 }) === null) return negativeMessage
  if (!hasAtMostTwoDecimals(value)) return 'Enter an amount with up to 2 decimals.'
  return undefined
}

export function validateBalanceTransaction(input: BalanceTransactionInput): Partial<Record<BalanceTransactionField, string>> {
  const errors: Partial<Record<BalanceTransactionField, string>> = {}
  const dateError = paymentDateError(input.formDate)
  if (dateError) errors.formDate = dateError

  const amountProblem = amountError(input.formAmount, { max: MAX_AMOUNT })
  if (amountProblem) errors.formAmount = amountProblem
  const amount = amountProblem ? null : Number(input.formAmount)

  if (input.formType === 'Deposit') {
    const feesProblem = optionalMoneyError(input.formFees, 'Enter fees of 0 or more.')
    if (feesProblem) errors.formFees = feesProblem
    return errors
  }

  const withheldProblem = optionalMoneyError(input.formWithheld, 'Enter IR withheld of 0 or more.')
  if (withheldProblem) {
    errors.formWithheld = withheldProblem
  } else if (amount !== null && Number(input.formWithheld || 0) >= amount) {
    errors.formWithheld = 'IR withheld must be less than the amount.'
  }

  if (!input.formBalanceBefore.trim()) {
    errors.formBalanceBefore = 'Enter the balance just before the withdrawal.'
  } else if (parseValidatedNumber(input.formBalanceBefore, { min: 0 }) === null || !hasAtMostTwoDecimals(input.formBalanceBefore)) {
    errors.formBalanceBefore = 'Enter the balance just before the withdrawal, with up to 2 decimals.'
  } else if (amount !== null && Number(input.formBalanceBefore) < amount) {
    errors.formBalanceBefore = 'Balance before withdrawal must be at least the amount withdrawn.'
  }

  return errors
}
