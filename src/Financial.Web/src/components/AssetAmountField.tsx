import type { Ref } from 'react'
import { Button, InfoLabel, makeStyles, tokens, type LabelProps } from '@fluentui/react-components'
import type { AssetRecordLineDto, AssetSuggestionDto } from '../api/types'
import { formatCurrency, inCurrency } from '../utils/formatters'
import { inactiveMarked } from '../utils/selectableBanks'
import NumberField from './NumberField'

const useStyles = makeStyles({
  field: {
    display: 'flex',
    flexDirection: 'column',
    alignItems: 'flex-start',
    gap: tokens.spacingVerticalS,
  },
  fullWidth: { width: '100%' },
  amount: { width: '100%', minWidth: 0, textAlign: 'right' },
})

interface AssetAmountFieldProps {
  line: AssetRecordLineDto
  amount: string
  error: string | undefined
  suggestion: AssetSuggestionDto | undefined
  noSuggestionReason: string | undefined
  inputRef: Ref<HTMLInputElement>
  onAmountChange: (amount: string) => void
  onUseSuggestion: (suggestion: AssetSuggestionDto) => void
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

function suggestionHint(currency: string, suggestion: AssetSuggestionDto | undefined, noSuggestionReason: string | undefined) {
  if (suggestion) {
    return (
      <>
        Suggested: <strong>{formatCurrency(suggestion.suggestedValue, currency)}</strong> — {suggestion.sourceDescription}
      </>
    )
  }
  return noSuggestionReason && `No suggestion: ${noSuggestionReason}`
}

export default function AssetAmountField({
  line,
  amount,
  error,
  suggestion,
  noSuggestionReason,
  inputRef,
  onAmountChange,
  onUseSuggestion,
}: AssetAmountFieldProps) {
  const styles = useStyles()

  return (
    <div className={styles.field}>
      <NumberField
        ref={inputRef}
        fieldClassName={styles.fullWidth}
        label={lineLabel(line)}
        hint={suggestionHint(line.currency, suggestion, noSuggestionReason)}
        input={{ className: styles.amount }}
        inputMode="text"
        value={amount}
        onValueChange={onAmountChange}
        validationState={error ? 'error' : 'none'}
        validationMessage={error}
      />
      {suggestion && (
        <Button appearance="primary" aria-label={`Use the suggestion for ${line.name}`} onClick={() => onUseSuggestion(suggestion)}>
          Use
        </Button>
      )}
    </div>
  )
}
