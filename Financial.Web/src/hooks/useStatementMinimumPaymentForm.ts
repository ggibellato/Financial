import { useState } from 'react'
import { apiClient } from '../api/financialApiClient'
import type { AccountStatementDto } from '../api/types'
import { getSaveErrorMessage, hasAtMostTwoDecimals, parseValidatedNumber } from '../utils/formatters'

const MAX_MINIMUM_PAYMENT = 10_000
const MINIMUM_PAYMENT_MESSAGE = 'Enter an amount from 0.00 to 10,000.00 with up to 2 decimal places.'

export interface MinimumPaymentFormState {
  statement: AccountStatementDto
  amount: string
  pendingAction: 'save' | 'clear' | null
  error: string | null
  amountError: string | undefined
}

export const isTypedMinimum = (statement: AccountStatementDto) => statement.minimumPaymentSource === 'FromStatement'

export const minimumPaymentHint = (statement: AccountStatementDto) =>
  isTypedMinimum(statement)
    ? 'Typed from the provider\'s statement. Use "Clear minimum" to go back to the estimate.'
    : "Type the minimum shown on the provider's statement. Saving keeps that amount for this statement instead of the estimate."

const shownMinimumOf = (statement: AccountStatementDto) => statement.minimumPayment?.toString() ?? ''

const minimumPaymentOf = (amount: string) =>
  hasAtMostTwoDecimals(amount) ? parseValidatedNumber(amount, { min: 0, max: MAX_MINIMUM_PAYMENT }) : null

export function useStatementMinimumPaymentForm(cardId: string | null, onSaved: (message: string) => void) {
  const [form, setForm] = useState<MinimumPaymentFormState | null>(null)
  const [failedValidations, setFailedValidations] = useState(0)

  const open = (statement: AccountStatementDto) => {
    if (form?.pendingAction) return
    setForm({ statement, amount: shownMinimumOf(statement), pendingAction: null, error: null, amountError: undefined })
  }

  const close = () => setForm(null)

  const setAmount = (amount: string) => setForm((current) => current && { ...current, amount, amountError: undefined })

  const send = (current: MinimumPaymentFormState, minimumPayment: number | null) => {
    if (!cardId) return
    setForm({ ...current, pendingAction: minimumPayment === null ? 'clear' : 'save', error: null, amountError: undefined })
    apiClient
      .setStatementMinimumPayment(cardId, current.statement.year, current.statement.month, minimumPayment)
      .then(() => {
        setForm((latest) => (latest?.statement === current.statement ? null : latest))
        onSaved(minimumPayment === null ? 'Minimum cleared' : 'Minimum saved')
      })
      .catch((err: unknown) => {
        const error = getSaveErrorMessage(err, `Couldn't ${minimumPayment === null ? 'clear' : 'save'} the minimum payment. Try again.`)
        setForm((latest) => (latest?.statement === current.statement ? { ...latest, pendingAction: null, error } : latest))
      })
  }

  const save = () => {
    if (!form || form.pendingAction) return
    const minimumPayment = minimumPaymentOf(form.amount)
    if (minimumPayment === null) {
      setForm({ ...form, amountError: MINIMUM_PAYMENT_MESSAGE, error: null })
      setFailedValidations((count) => count + 1)
      return
    }
    send(form, minimumPayment)
  }

  const clear = () => {
    if (!form || form.pendingAction) return
    send(form, null)
  }

  return {
    form,
    failedValidations,
    isDirty: form !== null && form.amount !== shownMinimumOf(form.statement),
    open,
    close,
    setAmount,
    save,
    clear,
  }
}

export type StatementMinimumPaymentFormHandle = ReturnType<typeof useStatementMinimumPaymentForm>
