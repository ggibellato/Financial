import { useState } from 'react'
import { apiClient, type CardPaymentResult } from '../api/financialApiClient'
import type { AccountDto, AccountStatementDto, AccountTransferDto, TransferAccountOptionDto } from '../api/types'
import { APP_LOCALE, formatCurrency, formatDayMonthYearUtc, getSaveErrorMessage, sumPence, todayIsoDate, toPence } from '../utils/formatters'
import { amountError, MAX_AMOUNT, paymentDateError } from '../utils/validators'
import { billPayingAccounts } from './useAccountFormOptions'
import { hasChangedFields, type FieldErrors } from './inlineFormSlice'
import { useAsyncResource } from './useAsyncResource'
import { STATEMENTS_LOAD_ERROR } from './useCardStatements'

const SAVE_ERROR = "The payment couldn't be saved. Try again."
const FIELDS = ['date', 'amount', 'bankId', 'note'] as const

export type RecordCardPaymentField = (typeof FIELDS)[number]

type PaymentLineKind = 'Statement' | 'Offer' | 'NewPurchases' | 'EarlierStatements' | 'Credit'

type PaymentValues = Record<RecordCardPaymentField, string>

interface OpenPayment {
  card: TransferAccountOptionDto
  edited: AccountTransferDto | null
  changes: Partial<PaymentValues>
}

type ClosingStatement = AccountStatementDto & { closingDate: string }

const monthName = (month: number) => new Date(2000, month - 1, 1).toLocaleDateString(APP_LOCALE, { month: 'long' })

const hasClosingDate = (statement: AccountStatementDto): statement is ClosingStatement => statement.closingDate != null

function oldestFirst(statements: readonly AccountStatementDto[]): ClosingStatement[] {
  return statements.filter(hasClosingDate).sort((a, b) => a.closingDate.localeCompare(b.closingDate))
}

function defaultAmount(statements: readonly ClosingStatement[]): string {
  const next = statements.find((statement) => (statement.remainingRequired ?? 0) > 0)
  return next?.remainingRequired?.toFixed(2) ?? ''
}

function lastClosedBefore(statements: readonly ClosingStatement[], date: string): ClosingStatement | undefined {
  return statements.filter((statement) => statement.closingDate < date).at(-1)
}

function offersFirstClosingDate(statements: readonly ClosingStatement[], date: string, edited: AccountTransferDto | null): string | null {
  const countedTowards = edited && lastClosedBefore(statements, edited.date)
  const penceWithoutEdited = (statement: ClosingStatement) =>
    toPence(statement.amountPaid ?? 0) - (edited && statement === countedTowards ? toPence(edited.amount) : 0)
  const isStandardOwed = statements.some(
    (statement) => statement.closingDate < date && toPence(statement.standardBalance ?? 0) > penceWithoutEdited(statement),
  )
  if (!date || isStandardOwed) return null
  return statements.find((statement) => statement.closingDate >= date)?.closingDate ?? null
}

export function paymentSavedMessage({ amount, lines }: CardPaymentResult, date: string, statements: readonly ClosingStatement[], currency: string): string {
  const money = (value: number) => formatCurrency(value, currency)
  const linesOf = (kind: PaymentLineKind) => lines.filter((line) => line.kind === kind)
  const totalOf = (kind: PaymentLineKind) => sumPence(linesOf(kind), (line) => line.amount) / 100

  const toStatements = linesOf('Statement').map((line) => `${money(line.amount)} to the ${monthName(line.month ?? 1)} statement`)
  const toOffers = linesOf('Offer').map(
    (line) => `${money(line.amount)} to ${line.description}${line.offerEndDate ? ` (0% until ${formatDayMonthYearUtc(line.offerEndDate)})` : ''}`,
  )
  const newPurchases = totalOf('NewPurchases')
  const lastClosed = lastClosedBefore(statements, date)
  const purchases = lastClosed ? `purchases since ${formatDayMonthYearUtc(lastClosed.closingDate)}` : 'new purchases'

  const applied = [...toStatements, ...toOffers]
  if (newPurchases > 0) applied.push(`${money(newPurchases)} to ${purchases}`)
  const earlierStatements = totalOf('EarlierStatements')
  if (earlierStatements > 0) applied.push(`${money(earlierStatements)} to earlier statements`)
  const recorded = applied.length > 0 ? `${money(amount)} recorded: ${applied.join(', ')}.` : `${money(amount)} recorded.`
  const credit = totalOf('Credit')
  return credit > 0 ? `${recorded} ${money(credit)} is more than the card owes; it is kept as card credit.` : recorded
}

function openedValues(edited: AccountTransferDto | null, statements: readonly ClosingStatement[]): PaymentValues {
  return edited
    ? { date: edited.date, amount: edited.amount.toFixed(2), bankId: edited.sourceAccountId, note: edited.note ?? '' }
    : { date: todayIsoDate(), amount: defaultAmount(statements), bankId: '', note: '' }
}

function validate(values: PaymentValues): FieldErrors<RecordCardPaymentField> {
  return {
    date: paymentDateError(values.date),
    amount: amountError(values.amount, { max: MAX_AMOUNT }),
    bankId: values.bankId ? undefined : 'Select a bank.',
  }
}

export function useRecordCardPaymentForm(
  card: TransferAccountOptionDto | undefined,
  accounts: AccountDto[],
  onSaved: (message: string) => void,
) {
  const [payment, setPayment] = useState<OpenPayment | null>(null)
  const [isSaving, setIsSaving] = useState(false)
  const [saveError, setSaveError] = useState<string | null>(null)
  const [fieldErrors, setFieldErrors] = useState<FieldErrors<RecordCardPaymentField>>({})
  const cardId = payment?.card.id
  const loaded = useAsyncResource(() => (cardId ? apiClient.getAccountStatements(cardId) : null), [cardId], STATEMENTS_LOAD_ERROR)
  const statements = oldestFirst(loaded.data ?? [])
  const currency = payment?.card.currency ?? ''
  const edited = payment?.edited ?? null
  const opened = openedValues(edited, statements)
  const values = { ...opened, ...payment?.changes }
  const isOfferOwed = (accounts.find((account) => account.id === cardId)?.zeroPercentOffersOwed ?? 0) > 0

  const show = (next: OpenPayment | null) => {
    setPayment(next)
    setSaveError(null)
    setFieldErrors({})
  }

  const open = () => {
    if (card) show({ card, edited: null, changes: {} })
  }

  const openEdit = (transfer: AccountTransferDto) =>
    show({
      card: { id: transfer.destinationAccountId, name: transfer.destinationAccountName, currency: transfer.destinationCurrency },
      edited: transfer,
      changes: {},
    })

  const cancel = () => show(null)

  const setField = (field: RecordCardPaymentField, value: string) => {
    setPayment((current) => current && { ...current, changes: { ...current.changes, [field]: value } })
    setSaveError(null)
    setFieldErrors((current) => ({ ...current, [field]: undefined }))
  }

  const submit = () => {
    if (isSaving || !payment) return
    const errors = validate(values)
    if (FIELDS.some((field) => errors[field])) {
      setFieldErrors(errors)
      setSaveError(null)
      return
    }

    const request = {
      cardId: payment.card.id,
      bankId: values.bankId,
      date: values.date,
      amount: Number(values.amount),
      note: values.note.trim() || null,
    }
    setIsSaving(true)
    setSaveError(null)
    const save = edited ? apiClient.updateCardPayment(edited.id, request) : apiClient.createCardPayment(request)
    save
      .then((result) => {
        cancel()
        onSaved(paymentSavedMessage(result, request.date, statements, currency))
      })
      .catch((err: unknown) => setSaveError(getSaveErrorMessage(err, SAVE_ERROR)))
      .finally(() => setIsSaving(false))
  }

  return {
    isOpen: payment !== null,
    isEditing: edited !== null,
    cardName: payment?.card.name ?? '',
    currency,
    banks: billPayingAccounts(accounts).filter((bank) => bank.currency === currency),
    openedBankId: opened.bankId,
    values,
    offersFirstUntil: isOfferOwed ? offersFirstClosingDate(statements, values.date, edited) : null,
    isLoading: loaded.isLoading,
    loadError: loaded.error,
    retry: loaded.retry,
    isSaving,
    saveError,
    fieldErrors,
    isDirty: hasChangedFields(values, opened, FIELDS),
    open,
    openEdit,
    cancel,
    setField,
    submit,
  }
}

export type RecordCardPaymentForm = ReturnType<typeof useRecordCardPaymentForm>
