import { useId, useRef } from 'react'
import { Button, Field, InfoLabel, Input, makeStyles, Text, tokens, type LabelProps } from '@fluentui/react-components'
import { DeleteRegular } from '@fluentui/react-icons'
import type { AssetRecordDto, AssetRecordLineDto } from '../api/types'
import { useFieldErrorSummary } from '../hooks/useFieldErrorSummary'
import { typedTotal, type AssetRecordFormErrors, type AssetRecordFormValues } from '../utils/assetRecordForm'
import { ASSET_SECTIONS } from '../utils/assetSections'
import { formatCurrency, formatDayMonthYearUtc, inCurrency } from '../utils/formatters'
import { orMissing } from '../utils/orMissing'
import { inactiveMarked } from '../utils/selectableBanks'
import ActionErrorAlert from './ActionErrorAlert'
import FieldErrorSummary from './FieldErrorSummary'
import FormSaveActions from './FormSaveActions'
import { useFormPanelStyles } from './formPanelStyles'
import NumberField from './NumberField'

const useStyles = makeStyles({
  section: {
    display: 'flex',
    flexDirection: 'column',
    gap: tokens.spacingVerticalS,
    marginTop: tokens.spacingVerticalM,
  },
  sectionTitle: { margin: 0 },
  amount: { textAlign: 'right' },
})

interface AssetRecordFormProps {
  record: AssetRecordDto
  values: AssetRecordFormValues
  errors: AssetRecordFormErrors
  isSaving: boolean
  saveError: string | null
  onDateChange: (date: string) => void
  onAmountChange: (lineId: string, amount: string) => void
  onSave: () => void
  onCancel: () => void
  onDelete: () => void
}

function lineLabel(line: AssetRecordLineDto) {
  const text = inactiveMarked({ name: inCurrency(line.name, line.currency), isActive: line.isActive })
  const { note } = line
  if (!note) return text
  return {
    children: (_: unknown, props: LabelProps) => (
      <InfoLabel {...props} info={note}>
        {text}
      </InfoLabel>
    ),
  }
}

export default function AssetRecordForm({
  record,
  values,
  errors,
  isSaving,
  saveError,
  onDateChange,
  onAmountChange,
  onSave,
  onCancel,
  onDelete,
}: AssetRecordFormProps) {
  const panel = useFormPanelStyles()
  const styles = useStyles()
  const titleId = useId()
  const formRef = useRef<HTMLFormElement | null>(null)
  const { summaryRef, summarizedErrors, submitWithSummary } = useFieldErrorSummary(formRef)
  const isNew = record.id === null

  return (
    <form
      ref={formRef}
      className={panel.panel}
      noValidate
      aria-labelledby={titleId}
      onSubmit={(event) => {
        event.preventDefault()
        submitWithSummary(onSave)
      }}
    >
      <fieldset disabled={isSaving} className={panel.savingFieldset} role="presentation">
        <Text as="h2" id={titleId} weight="semibold" size={400}>
          {record.date === null ? 'New record' : `Record for ${formatDayMonthYearUtc(record.date)}`}
        </Text>
        {summarizedErrors.length > 0 && <FieldErrorSummary ref={summaryRef} errors={summarizedErrors} />}
        <ActionErrorAlert message={errors.record ?? saveError} />
        <div className={panel.grid}>
          <Field label="Date" required validationState={errors.date ? 'error' : 'none'} validationMessage={errors.date}>
            <Input type="date" value={values.date} onChange={(event) => onDateChange(event.target.value)} />
          </Field>
        </div>
        {ASSET_SECTIONS.map((section) => {
          const lines = record.lines.filter((line) => line.section === section.value)
          const total = record.totals.find((candidate) => candidate.section === section.value)
          if (lines.length === 0) return null
          return (
            <div key={section.value} role="group" aria-label={section.label} className={styles.section}>
              <Text as="h3" weight="semibold" className={styles.sectionTitle}>
                {section.label}
              </Text>
              <div className={panel.grid}>
                {lines.map((line) => (
                  <NumberField
                    key={line.assetLineId}
                    label={lineLabel(line)}
                    input={{ className: styles.amount }}
                    inputMode="text"
                    value={values.amounts[line.assetLineId]}
                    onValueChange={(amount) => onAmountChange(line.assetLineId, amount)}
                    validationState={errors.amounts[line.assetLineId] ? 'error' : 'none'}
                    validationMessage={errors.amounts[line.assetLineId]}
                  />
                ))}
              </div>
              {total && (
                <Text>
                  Total: <strong>{orMissing(typedTotal(lines, values.amounts), (amount) => formatCurrency(amount, total.currency), 'No values')}</strong>
                </Text>
              )}
            </div>
          )
        })}
      </fieldset>
      <FormSaveActions saveLabel={isNew ? 'Add record' : 'Save'} isSaving={isSaving} onCancel={onCancel}>
        {!isNew && (
          <Button className={panel.deleteAction} appearance="primary" icon={<DeleteRegular />} disabled={isSaving} onClick={onDelete}>
            Delete record
          </Button>
        )}
      </FormSaveActions>
    </form>
  )
}
