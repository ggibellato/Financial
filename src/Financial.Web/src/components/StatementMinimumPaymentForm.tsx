import { useEffect, useRef } from 'react'
import { Button, Spinner, Text } from '@fluentui/react-components'
import { isTypedMinimum, minimumPaymentHint, type MinimumPaymentFormState, type StatementMinimumPaymentFormHandle } from '../hooks/useStatementMinimumPaymentForm'
import { formatLongMonthYear } from '../utils/formatters'
import ActionErrorAlert from './ActionErrorAlert'
import FormSaveActions from './FormSaveActions'
import { useFormPanelStyles } from './formPanelStyles'
import NumberField from './NumberField'

interface StatementMinimumPaymentFormProps {
  form: MinimumPaymentFormState
  minimumPaymentForm: StatementMinimumPaymentFormHandle
  currency: string
  onCancel: () => void
}

export default function StatementMinimumPaymentForm({ form, minimumPaymentForm, currency, onCancel }: StatementMinimumPaymentFormProps) {
  const styles = useFormPanelStyles()
  const amountRef = useRef<HTMLInputElement | null>(null)
  const { failedValidations, setAmount, save, clear } = minimumPaymentForm
  const { statement, amount, pendingAction, error, amountError } = form

  useEffect(() => {
    amountRef.current?.focus()
  }, [failedValidations])

  return (
    <form
      className={styles.panel}
      noValidate
      aria-labelledby="statement-minimum-payment-title"
      onSubmit={(event) => {
        event.preventDefault()
        save()
      }}
    >
      <fieldset disabled={pendingAction !== null} className={styles.savingFieldset} role="presentation">
        <Text as="h3" id="statement-minimum-payment-title" weight="semibold" size={400}>
          {formatLongMonthYear(statement.year, statement.month)} minimum payment
        </Text>
        <ActionErrorAlert message={error} />
        <div className={styles.grid}>
          <NumberField
            ref={amountRef}
            label={`Minimum payment (${currency})`}
            required
            hint={amountError ? undefined : minimumPaymentHint(statement)}
            validationState={amountError ? 'error' : 'none'}
            validationMessage={amountError}
            value={amount}
            onValueChange={setAmount}
          />
        </div>
      </fieldset>
      <FormSaveActions saveLabel="Save minimum" isSaving={pendingAction === 'save'} isBusy={pendingAction !== null} onCancel={onCancel}>
        {isTypedMinimum(statement) && (
          <Button
            className={styles.deleteAction}
            appearance="primary"
            disabled={pendingAction === 'save'}
            disabledFocusable={pendingAction === 'clear'}
            icon={pendingAction === 'clear' ? <Spinner size="tiny" /> : undefined}
            onClick={clear}
          >
            {pendingAction === 'clear' ? 'Clearing…' : 'Clear minimum'}
          </Button>
        )}
      </FormSaveActions>
    </form>
  )
}
