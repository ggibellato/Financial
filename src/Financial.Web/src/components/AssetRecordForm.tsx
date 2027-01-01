import { useId, useRef } from 'react'
import { Button, Field, Input, makeStyles, Text, tokens } from '@fluentui/react-components'
import { DeleteRegular } from '@fluentui/react-icons'
import type { AssetRecordDto, AssetSuggestionDto } from '../api/types'
import type { AssetSuggestions } from '../hooks/useAssetSuggestions'
import { useFieldErrorSummary } from '../hooks/useFieldErrorSummary'
import { assetRecordFormValues, typedTotal, type AssetRecordFormErrors, type AssetRecordFormValues } from '../utils/assetRecordForm'
import { ASSET_SECTIONS } from '../utils/assetSections'
import { suggestedAmounts, suggestionsForUntouchedLines, suggestionToShow } from '../utils/assetSuggestions'
import { formatCurrency, formatDayMonthYearUtc } from '../utils/formatters'
import { orMissing } from '../utils/orMissing'
import ActionErrorAlert from './ActionErrorAlert'
import AssetAmountField from './AssetAmountField'
import AssetSuggestionsBar from './AssetSuggestionsBar'
import FieldErrorSummary from './FieldErrorSummary'
import FormSaveActions from './FormSaveActions'
import { useFormPanelStyles } from './formPanelStyles'

const useStyles = makeStyles({
  section: {
    display: 'flex',
    flexDirection: 'column',
    gap: tokens.spacingVerticalS,
    marginTop: tokens.spacingVerticalM,
  },
  sectionTitle: { margin: 0 },
})

interface AssetRecordFormProps {
  record: AssetRecordDto
  values: AssetRecordFormValues
  errors: AssetRecordFormErrors
  startedFrom: string | null
  suggestions: AssetSuggestions
  isSaving: boolean
  saveError: string | null
  onDateChange: (date: string) => void
  onAmountsChange: (amounts: Record<string, string>) => void
  onSave: () => void
  onCancel: () => void
  onDelete: () => void
}

export default function AssetRecordForm({
  record,
  values,
  errors,
  startedFrom,
  suggestions,
  isSaving,
  saveError,
  onDateChange,
  onAmountsChange,
  onSave,
  onCancel,
  onDelete,
}: AssetRecordFormProps) {
  const panel = useFormPanelStyles()
  const styles = useStyles()
  const titleId = useId()
  const formRef = useRef<HTMLFormElement | null>(null)
  const { summaryRef, summarizedErrors, submitWithSummary } = useFieldErrorSummary(formRef)
  const amountInputs = useRef(new Map<string, HTMLInputElement | null>())
  const isNew = record.id === null
  const startingAmounts = isNew ? assetRecordFormValues(record).amounts : {}
  const usableSuggestions = suggestionsForUntouchedLines(suggestions.suggestions, values.amounts, startingAmounts)

  const fillIn = (used: AssetSuggestionDto[]) => {
    onAmountsChange(suggestedAmounts(used))
    amountInputs.current.get(used[0].assetLineId)?.focus()
  }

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
        {startedFrom && <Text>Starts with the values of {formatDayMonthYearUtc(startedFrom)}. Change what is different.</Text>}
        {summarizedErrors.length > 0 && <FieldErrorSummary ref={summaryRef} errors={summarizedErrors} />}
        <ActionErrorAlert message={errors.record ?? saveError} />
        <div className={panel.grid}>
          <Field label="Date" required validationState={errors.date ? 'error' : 'none'} validationMessage={errors.date}>
            <Input type="date" value={values.date} onChange={(event) => onDateChange(event.target.value)} />
          </Field>
          <AssetSuggestionsBar
            key={values.date}
            isLoading={suggestions.isLoading}
            hasFailed={suggestions.hasFailed}
            usableCount={usableSuggestions.length}
            onRetry={suggestions.retry}
            onUseAll={() => fillIn(usableSuggestions)}
          />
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
                  <AssetAmountField
                    key={line.assetLineId}
                    line={line}
                    amount={values.amounts[line.assetLineId]}
                    error={errors.amounts[line.assetLineId]}
                    suggestion={suggestionToShow(suggestions.suggestions, line.assetLineId, values.amounts[line.assetLineId])}
                    noSuggestionReason={suggestions.notSuggested.find(({ assetLineId }) => assetLineId === line.assetLineId)?.reason}
                    inputRef={(input) => {
                      amountInputs.current.set(line.assetLineId, input)
                    }}
                    onAmountChange={(amount) => onAmountsChange({ [line.assetLineId]: amount })}
                    onUseSuggestion={(suggestion) => fillIn([suggestion])}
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
