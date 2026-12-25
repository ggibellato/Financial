import { useState } from 'react'
import { Button, Spinner, Text, makeStyles, tokens } from '@fluentui/react-components'
import type { BankOption, CategoryDto, RecurringBillDto } from '../api/types'
import { hasChangedFields } from '../hooks/inlineFormSlice'
import type { ExpensePromptValues } from '../hooks/useMensais'
import { CASHFLOW_DATE_KEY, getCreateFormDate } from '../utils/createFormDefaults'
import { SAVING_LABEL } from '../utils/formatters'
import BillExpenseFields from './BillExpenseFields'
import {
  BILL_EXPENSE_FIELDS,
  billExpenseValuesFor,
  billLabel,
  parseBillExpense,
  rememberedCategoryId,
  type BillExpenseErrors,
  type BillExpenseField,
} from './billExpenseValues'
import EntityFormDialog from './EntityFormDialog'

// formPanelStyles' shared grid is 4 columns, sized for pages with more fields
// than this dialog has. At 4 columns, native <input type="date"> renders wider
// than a quarter of even a widened DialogSurface, overflowing its grid cell and
// forcing DialogContent into its own horizontal scrollbar. 3 columns gives each field enough room,
// and the widened surface gives that a comfortable margin.
const useDialogStyles = makeStyles({
  surface: {
    maxWidth: '640px',
  },
  grid: {
    display: 'grid',
    gridTemplateColumns: 'repeat(3, minmax(0, 1fr))',
    gap: tokens.spacingVerticalM,
    alignItems: 'start',
    '@container (25rem <= width < 36rem)': {
      gridTemplateColumns: 'repeat(2, minmax(0, 1fr))',
    },
    '@container (width < 25rem)': {
      gridTemplateColumns: '1fr',
    },
  },
  billSummary: {
    display: 'block',
    marginBottom: tokens.spacingVerticalM,
  },
})

type PendingAction = 'generate' | 'skip'

interface UkExpensePromptDialogProps {
  bill: RecurringBillDto
  banks: BankOption[]
  categories: CategoryDto[]
  isSaving: boolean
  error: string | null
  onConfirm: (values: ExpensePromptValues) => void
  onSkip: () => void
  onCancel: () => void
}

export default function UkExpensePromptDialog({
  bill,
  banks,
  categories,
  isSaving,
  error,
  onConfirm,
  onSkip,
  onCancel,
}: UkExpensePromptDialogProps) {
  const dialogStyles = useDialogStyles()
  const [initialValues] = useState(() =>
    billExpenseValuesFor(bill, getCreateFormDate(CASHFLOW_DATE_KEY), { categoryId: rememberedCategoryId(bill, categories) }),
  )
  const [values, setValues] = useState(initialValues)
  const [fieldErrors, setFieldErrors] = useState<BillExpenseErrors>({})
  const [pendingAction, setPendingAction] = useState<PendingAction>('generate')
  const isSkipping = isSaving && pendingAction === 'skip'

  const setField = (field: BillExpenseField, value: string) => {
    setValues((current) => ({ ...current, [field]: value }))
    setFieldErrors((current) => ({ ...current, [field]: undefined }))
  }

  const generateExpense = () => {
    const { errors, expense } = parseBillExpense(values)
    setFieldErrors(errors)
    if (!expense) return
    setPendingAction('generate')
    onConfirm(expense)
  }

  const skip = () => {
    if (isSaving) return
    setPendingAction('skip')
    onSkip()
  }

  return (
    <EntityFormDialog
      title="Generate expense for this payment?"
      saveLabel="Generate expense"
      error={error}
      isSaving={isSaving && !isSkipping}
      isBusy={isSaving}
      isDirty={hasChangedFields(values, initialValues, BILL_EXPENSE_FIELDS)}
      surfaceClassName={dialogStyles.surface}
      onSave={generateExpense}
      onCancel={onCancel}
      extraActions={
        <Button
          appearance="primary"
          onClick={skip}
          disabled={isSaving && !isSkipping}
          disabledFocusable={isSkipping}
          icon={isSkipping ? <Spinner size="tiny" /> : undefined}
        >
          {isSkipping ? SAVING_LABEL : 'Mark paid without expense'}
        </Button>
      }
    >
      <Text className={dialogStyles.billSummary}>{billLabel(bill)}</Text>
      <div className={dialogStyles.grid}>
        <BillExpenseFields values={values} banks={banks} categories={categories} errors={fieldErrors} disabled={isSaving} onFieldChange={setField} />
      </div>
    </EntityFormDialog>
  )
}
