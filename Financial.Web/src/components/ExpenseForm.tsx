import { useId, useRef, useState } from 'react'
import { Checkbox, Field, Input, Select, Text } from '@fluentui/react-components'
import type { BankOption, CategoryDto } from '../api/types'
import type { LockedBank, LockedCard } from '../hooks/formSettings'
import type { ExpenseOffer, PaymentMode } from '../hooks/useExpenseForm'
import { useFieldError } from '../hooks/useFieldError'
import { useFieldErrorSummary } from '../hooks/useFieldErrorSummary'
import FieldErrorSummary from './FieldErrorSummary'
import { computeDefaultInvoiceMonth } from '../utils/expenseDefaults'
import { formatPercentN2, formatStatementMonthLabel, todayIsoDate } from '../utils/formatters'
import { roundsUp } from '../utils/roundUp'
import { selectableBanks } from '../utils/selectableBanks'
import ActionErrorAlert from './ActionErrorAlert'
import CategoryCombobox from './CategoryCombobox'
import FormSaveActions from './FormSaveActions'
import { useFormPanelStyles } from './formPanelStyles'
import StatusAnnouncement from './StatusAnnouncement'
import LockedValue from './LockedValue'
import NumberField from './NumberField'

const SETTLED_FIELD_HINT = 'Locked: its card statement is paid'

export type ExpenseFormField =
  | 'date'
  | 'description'
  | 'value'
  | 'categoryId'
  | 'paymentSource'
  | 'creditCardId'
  | 'invoiceDate'
  | 'roundUpAmount'
  | 'cashbackAmount'
  | 'countsAsTithe'
  | 'isPending'
  | 'hasOffer'
  | 'offerEndDate'

interface ExpenseFormProps {
  isEditing: boolean
  date: string
  description: string
  value: string
  categoryId: string
  paymentSource: string
  creditCardId: string
  creditCardName: string
  invoiceDate: string
  invoiceMonthMovedFrom: string | null
  roundUpAmount: string
  cashbackAmount: string
  cashbackRate: number | null
  showsCashbackField: boolean
  countsAsTithe: boolean
  isPending: boolean
  showsPendingCheckbox: boolean
  offer: ExpenseOffer
  paymentMode: PaymentMode
  banks: BankOption[]
  categories: CategoryDto[]
  savedCategory?: CategoryDto
  isRefund?: boolean
  isSettled: boolean
  isSaving: boolean
  lockedBank?: LockedBank
  lockedCard?: LockedCard
  saveError: string | null
  saveErrorFields: Partial<Record<ExpenseFormField, string>>
  onFieldChange: (field: ExpenseFormField, value: string) => void
  onSave: () => void
  onCancel: () => void
}

export default function ExpenseForm({
  isEditing,
  date,
  description,
  value,
  categoryId,
  paymentSource,
  creditCardId,
  creditCardName,
  invoiceDate,
  invoiceMonthMovedFrom,
  roundUpAmount,
  cashbackAmount,
  cashbackRate,
  showsCashbackField,
  countsAsTithe,
  isPending,
  showsPendingCheckbox,
  offer,
  paymentMode,
  banks,
  categories,
  savedCategory,
  isRefund = false,
  isSettled,
  isSaving,
  lockedBank,
  lockedCard,
  saveError,
  saveErrorFields,
  onFieldChange,
  onSave,
  onCancel,
}: ExpenseFormProps) {
  const styles = useFormPanelStyles()
  const [openedPaymentSource] = useState(paymentSource)
  const fieldError = useFieldError(saveErrorFields)
  const hasFieldErrors = Object.keys(saveErrorFields).length > 0
  const formRef = useRef<HTMLFormElement | null>(null)
  const { summaryRef, summarizedErrors, submitWithSummary } = useFieldErrorSummary(formRef)
  const selectedBank = banks.find((b) => b.id === paymentSource)
  const showRoundUpField = paymentMode === 'bank' && roundsUp(banks, paymentSource)
  const selectedCategory = categories.find((c) => c.id === categoryId) ?? savedCategory
  const showCountsAsTitheField = selectedCategory?.isTithe === true
  const cardName = lockedCard?.name || creditCardName || creditCardId
  const invoiceDateDisplay = invoiceDate || computeDefaultInvoiceMonth(date)
  const invoiceMonthFieldLabel = lockedCard ? 'Statement month' : 'Invoice month'
  const invoiceMonthMovedHint = invoiceMonthMovedFrom
    ? `${invoiceMonthFieldLabel} moved to ${formatStatementMonthLabel(invoiceDateDisplay)} with the date (was ${formatStatementMonthLabel(invoiceMonthMovedFrom)}).`
    : undefined
  const paidBy = paymentSource
    ? { lead: `Paid by ${selectedBank?.name ?? paymentSource} via card ${cardName}`, payment: 'payment source', statement: 'its card statement' }
    : { lead: `Paid through ${cardName}'s statement`, payment: 'card', statement: 'the statement' }
  const settledLockMessage =
    `${paidBy.lead}. Date, value, ${paidBy.payment} and ${invoiceMonthFieldLabel.toLowerCase()} are locked while ${paidBy.statement} is paid` +
    ' — unmark the statement to change them. You can still change the description and category.'
  const noun = isRefund ? 'refund' : lockedCard ? 'charge' : 'expense'
  const titleId = useId()

  return (
    <form
      ref={formRef}
      aria-labelledby={titleId}
      className={styles.panel}
      noValidate
      onSubmit={(event) => {
        event.preventDefault()
        submitWithSummary(onSave)
      }}
    >
      <fieldset disabled={isSaving} className={styles.savingFieldset} role="presentation">
        <Text as="h2" id={titleId} weight="semibold" size={400}>
          {isEditing ? `Edit ${noun}` : `New ${noun}`}
        </Text>
        {summarizedErrors.length > 0 && <FieldErrorSummary ref={summaryRef} errors={summarizedErrors} />}
        <ActionErrorAlert message={hasFieldErrors ? null : saveError} />

        <div className={styles.grid}>
          <Field
            label="Date"
            required={!isSettled}
            hint={isSettled ? SETTLED_FIELD_HINT : undefined}
            validationState={fieldError('date') ? 'error' : 'none'}
            validationMessage={fieldError('date')}
          >
            <Input
              type="date"
              value={date}
              max={isRefund ? todayIsoDate() : undefined}
              readOnly={isSettled}
              appearance={isSettled ? 'filled-darker' : undefined}
              onChange={(e) => onFieldChange('date', e.target.value)}
            />
          </Field>

          {isSettled ? (
            <div className={styles.spanTwo}>
              <Text as="p" size={200}>
                {settledLockMessage}
              </Text>
            </div>
          ) : lockedBank ? (
            <LockedValue label="Payment source" value={lockedBank.name} />
          ) : paymentMode === 'bank' && !lockedCard ? (
            <Field
              label="Payment source"
              required
              validationState={fieldError('paymentSource') ? 'error' : 'none'}
              validationMessage={fieldError('paymentSource')}
            >
              <Select value={paymentSource} onChange={(e) => onFieldChange('paymentSource', e.target.value)}>
                {selectableBanks(banks, paymentSource, openedPaymentSource).map((b) => (
                  <option key={b.id} value={b.id}>
                    {b.name}
                  </option>
                ))}
              </Select>
            </Field>
          ) : (
            <Field
              label="Card"
              validationState={fieldError('creditCardId') ? 'error' : 'none'}
              validationMessage={fieldError('creditCardId')}
            >
              <Text weight="semibold">{cardName}</Text>
            </Field>
          )}

          <CategoryCombobox
            categories={categories}
            savedCategory={savedCategory}
            value={categoryId}
            disabled={isSaving}
            onChange={(id) => onFieldChange('categoryId', id)}
          />

          <Field
            label="Description"
            required
            className={styles.spanTwo}
            validationState={fieldError('description') ? 'error' : 'none'}
            validationMessage={fieldError('description')}
          >
            <Input name="description" value={description} onChange={(e) => onFieldChange('description', e.target.value)} />
          </Field>

          <NumberField
            label={isRefund ? 'Amount' : 'Value'}
            required={!isSettled}
            hint={isSettled ? SETTLED_FIELD_HINT : (offer.hint ?? undefined)}
            validationState={fieldError('value') ? 'error' : 'none'}
            validationMessage={fieldError('value')}
            value={value}
            readOnly={isSettled}
            appearance={isSettled ? 'filled-darker' : undefined}
            onValueChange={(value) => onFieldChange('value', value)}
          />

          {!isSettled && paymentMode === 'bank' && showRoundUpField && (
            <NumberField
              label="Round-up"
              validationState={fieldError('roundUpAmount') ? 'error' : 'none'}
              validationMessage={fieldError('roundUpAmount')}
              value={roundUpAmount}
              onValueChange={(value) => onFieldChange('roundUpAmount', value)}
            />
          )}

          {showsCashbackField && (
            <NumberField
              label="Cashback"
              hint={
                cashbackRate === null
                  ? 'Cashback is off for this bank. Keep or clear the saved amount.'
                  : `${formatPercentN2(cashbackRate)} of the value. Clear it if this purchase doesn't earn cashback.`
              }
              validationState={fieldError('cashbackAmount') ? 'error' : 'none'}
              validationMessage={fieldError('cashbackAmount')}
              value={cashbackAmount}
              onValueChange={(value) => onFieldChange('cashbackAmount', value)}
            />
          )}

          {(isSettled || paymentMode === 'card') && (
            <>
              <Field label={invoiceMonthFieldLabel} hint={invoiceMonthMovedHint}>
                <Input
                  type="month"
                  value={invoiceDateDisplay}
                  readOnly={isSettled}
                  appearance={isSettled ? 'filled-darker' : undefined}
                  onChange={(e) => onFieldChange('invoiceDate', e.target.value)}
                />
              </Field>
              <StatusAnnouncement message={invoiceMonthMovedHint} />
            </>
          )}

          {showsPendingCheckbox && (
            <div className={styles.spanTwo}>
              <Checkbox
                label="Pending"
                checked={isPending}
                onChange={(_, data) => onFieldChange('isPending', data.checked ? 'true' : 'false')}
              />
            </div>
          )}

          {offer.showsCheckbox && (
            <Field
              className={styles.spanTwo}
              validationState={offer.minimumError ? 'error' : 'none'}
              validationMessage={offer.minimumError ?? undefined}
            >
              <Checkbox
                label="0% offer"
                checked={offer.isTicked}
                onChange={(_, data) => onFieldChange('hasOffer', data.checked ? 'true' : 'false')}
              />
            </Field>
          )}

          {offer.isTicked && (
            <Field
              label="Offer ends on"
              required
              validationState={fieldError('offerEndDate') ? 'error' : 'none'}
              validationMessage={fieldError('offerEndDate')}
            >
              <Input type="date" value={offer.endDate} onChange={(e) => onFieldChange('offerEndDate', e.target.value)} />
            </Field>
          )}
          {showCountsAsTitheField && (
            <div className={styles.spanTwo}>
              <Checkbox
                label="Counts toward tithe"
                checked={countsAsTithe}
                onChange={(_, data) => onFieldChange('countsAsTithe', data.checked ? 'true' : 'false')}
              />
            </div>
          )}
        </div>
      </fieldset>
      <FormSaveActions saveLabel={isEditing ? 'Save' : `Add ${noun}`} isSaving={isSaving} onCancel={onCancel} />
    </form>
  )
}
