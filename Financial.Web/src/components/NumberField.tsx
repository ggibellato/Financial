import { forwardRef, useState, type FocusEvent } from 'react'
import { Field, Input, type FieldProps, type InputProps } from '@fluentui/react-components'
import { formatNumberInput } from '../utils/formatters'
import { INVALID_NUMBER_MESSAGE, parseNumberInput, toNumberInputValue } from '../utils/numberInput'

export interface NumberFieldProps
  extends Omit<InputProps, 'value' | 'defaultValue' | 'onChange' | 'type'>,
    Pick<FieldProps, 'label' | 'hint' | 'validationState' | 'validationMessage'> {
  value: string
  onValueChange: (value: string) => void
  decimals?: number
  fieldClassName?: string
  showsInvalidNumberMessage?: boolean
}

function isInvalidNumber(text: string): boolean {
  return text.trim() !== '' && parseNumberInput(text) === null
}

const NumberField = forwardRef<HTMLInputElement, NumberFieldProps>(function NumberField(
  { value, onValueChange, decimals = 2, inputMode = 'decimal', label, hint, required, validationState, validationMessage, fieldClassName, showsInvalidNumberMessage = true, onFocus, onBlur, ...inputProps },
  ref,
) {
  const [draft, setDraft] = useState<string | null>(null)
  const [hasBlurred, setHasBlurred] = useState(false)
  const isDraftCurrent = draft !== null && toNumberInputValue(draft) === value
  const text = isDraftCurrent ? draft : formatNumberInput(value, decimals)
  const showsOwnError = showsInvalidNumberMessage && !validationMessage && hasBlurred && isInvalidNumber(value)
  const shownMessage = showsOwnError ? INVALID_NUMBER_MESSAGE : validationMessage
  const shownState = showsOwnError ? 'error' : validationState

  const handleFocus = (event: FocusEvent<HTMLInputElement>) => {
    setDraft(text)
    setHasBlurred(false)
    event.currentTarget.select()
    onFocus?.(event)
  }
  const handleBlur = (event: FocusEvent<HTMLInputElement>) => {
    setDraft(null)
    setHasBlurred(true)
    onBlur?.(event)
  }

  return (
    <Field
      className={fieldClassName}
      label={label}
      hint={hint}
      required={required}
      validationState={shownState}
      validationMessage={shownMessage}
    >
      <Input
        {...inputProps}
        ref={ref}
        type="text"
        inputMode={inputMode}
        autoComplete="off"
        value={text}
        onFocus={handleFocus}
        onBlur={handleBlur}
        onChange={(_, data) => {
          setDraft(data.value)
          onValueChange(toNumberInputValue(data.value))
        }}
      />
    </Field>
  )
})

export default NumberField
