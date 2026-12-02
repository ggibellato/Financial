import { useEffect, useRef } from 'react'
import { Field, Input, Radio, RadioGroup, Text } from '@fluentui/react-components'
import ActionErrorAlert from './ActionErrorAlert'
import FormSaveActions from './FormSaveActions'
import { useFormPanelStyles } from './formPanelStyles'
import FieldErrorSummary from './FieldErrorSummary'
import { useFieldErrorSummary } from '../hooks/useFieldErrorSummary'
import type { BalanceTransactionsHook } from '../hooks/useBalanceTransactions'
import { formatAmount, formatSignedAmount, inCurrency, positiveAmount } from '../utils/formatters'
import { optionalAmount } from '../utils/transactionTotal'
import CashTotalSummary from './CashTotalSummary'
import { generalErrorOf } from '../utils/fieldErrors'
import {
  BALANCE_TRANSACTION_COPY,
  BALANCE_TRANSACTION_TYPES,
  balanceBeforeHint,
  isBalanceTransactionType,
  withdrawalPreviewFigures,
  withdrawalPreviewPrompt,
  type BalanceTransactionField,
} from '../utils/balanceTransactions'

type FormProps = Pick<
  BalanceTransactionsHook,
  | 'currency'
  | 'editingId'
  | 'editingType'
  | 'formType'
  | 'formDate'
  | 'formAmount'
  | 'formFees'
  | 'formWithheld'
  | 'formBalanceBefore'
  | 'isBalanceBeforeTyped'
  | 'preview'
  | 'isSaving'
  | 'saveError'
  | 'fieldErrors'
  | 'submitErrors'
  | 'setType'
  | 'setFormField'
  | 'touchField'
  | 'saveForm'
> & { onCancel: () => void }

interface MoneyFieldProps {
  field: BalanceTransactionField
  label: string
  value: string
  required?: boolean
  hint?: string
  error: string | undefined
  onChange: (field: BalanceTransactionField, value: string) => void
  onBlur: (field: BalanceTransactionField) => void
}

function MoneyField({ field, label, value, required = false, hint, error, onChange, onBlur }: MoneyFieldProps) {
  return (
    <Field label={label} required={required} hint={hint} validationState={error ? 'error' : 'none'} validationMessage={error}>
      <Input
        type="number"
        step="0.01"
        min="0"
        value={value}
        onChange={(event) => onChange(field, event.target.value)}
        onBlur={() => onBlur(field)}
      />
    </Field>
  )
}

export default function BalanceTransactionForm({
  currency,
  editingId,
  editingType,
  formType,
  formDate,
  formAmount,
  formFees,
  formWithheld,
  formBalanceBefore,
  isBalanceBeforeTyped,
  preview,
  isSaving,
  saveError,
  fieldErrors,
  submitErrors,
  setType,
  setFormField,
  touchField,
  saveForm,
  onCancel,
}: FormProps) {
  const styles = useFormPanelStyles()
  const formRef = useRef<HTMLFormElement | null>(null)
  const { summaryRef, summarizedErrors, submitWithSummary } = useFieldErrorSummary(formRef)
  const firstFieldRef = useRef<HTMLInputElement | null>(null)
  const copy = BALANCE_TRANSACTION_COPY
  const title = editingType ? copy.editFormTitle[editingType] : copy.newFormTitle
  const withCurrency = (label: string) => inCurrency(label, currency)
  const figures = withdrawalPreviewFigures(preview)
  const isWithdrawal = formType === 'Withdrawal'
  const amountPart = { label: 'Amount', value: positiveAmount(formAmount), missing: 'the amount' }
  const deduction = isWithdrawal
    ? { label: 'IR withheld', value: optionalAmount(formWithheld), missing: 'a valid IR withheld' }
    : { label: 'Fees', value: optionalAmount(formFees), missing: 'valid fees' }

  useEffect(() => {
    firstFieldRef.current?.focus()
  }, [])

  return (
    <form
      ref={formRef}
      className={styles.panel}
      noValidate
      onSubmit={(event) => {
        event.preventDefault()
        submitWithSummary(saveForm)
      }}
    >
      <Text as="h2" weight="semibold" size={400}>
        {title}
      </Text>

      {summarizedErrors.length > 0 && <FieldErrorSummary ref={summaryRef} errors={summarizedErrors} />}

      <div className={styles.grid}>
        <Field
          label="Date"
          required
          validationState={fieldErrors.formDate ? 'error' : 'none'}
          validationMessage={fieldErrors.formDate}
        >
          <Input
            ref={firstFieldRef}
            type="date"
            value={formDate}
            onChange={(event) => setFormField('formDate', event.target.value)}
            onBlur={() => touchField('formDate')}
          />
        </Field>

        <Field label="Type">
          <RadioGroup
            layout="horizontal"
            value={formType}
            onChange={(_event, data) => {
              if (isBalanceTransactionType(data.value)) setType(data.value)
            }}
          >
            {BALANCE_TRANSACTION_TYPES.map((option) => (
              <Radio key={option.value} value={option.value} label={option.label} />
            ))}
          </RadioGroup>
        </Field>

        <MoneyField
          field="formAmount"
          label={withCurrency('Amount')}
          required
          hint={copy.amountHint[formType]}
          value={formAmount}
          error={fieldErrors.formAmount}
          onChange={setFormField}
          onBlur={touchField}
        />

        {formType === 'Deposit' ? (
          <MoneyField
            field="formFees"
            label={withCurrency('Fees')}
            value={formFees}
            error={fieldErrors.formFees}
            onChange={setFormField}
            onBlur={touchField}
          />
        ) : (
          <>
            <MoneyField
              field="formWithheld"
              label={withCurrency('IR withheld')}
              value={formWithheld}
              error={fieldErrors.formWithheld}
              onChange={setFormField}
              onBlur={touchField}
            />
            <MoneyField
              field="formBalanceBefore"
              label={withCurrency('Balance before withdrawal')}
              required
              hint={balanceBeforeHint(isBalanceBeforeTyped, preview)}
              value={formBalanceBefore}
              error={fieldErrors.formBalanceBefore}
              onChange={setFormField}
              onBlur={touchField}
            />
          </>
        )}
      </div>

      <CashTotalSummary
        heading={copy.totalHeading[formType]}
        cashEffect={isWithdrawal ? 'In' : 'Out'}
        gross={amountPart}
        deductions={[deduction]}
        currency={currency}
      />

      {isWithdrawal && (
        <div>
          <Text aria-live="polite" aria-atomic="true">
            {figures ? (
              <>
                Cost removed <strong>{formatAmount(figures.costRemoved, currency)}</strong> · Realised gain{' '}
                <strong>{formatSignedAmount(figures.realisedGain, currency)}</strong> (net{' '}
                <strong>{formatSignedAmount(figures.realisedGainNet, currency)}</strong>)
              </>
            ) : (
              withdrawalPreviewPrompt(preview)
            )}
          </Text>
          {preview.isUpdating && <Text> {copy.previewUpdating}</Text>}
        </div>
      )}

      <FormSaveActions saveLabel={editingId ? 'Save' : copy.addSubmit[formType]} isSaving={isSaving} onCancel={onCancel} />

      <ActionErrorAlert message={generalErrorOf(saveError, submitErrors)} />
    </form>
  )
}
