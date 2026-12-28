import { useId } from 'react'
import { Checkbox, Field, FieldContextProvider } from '@fluentui/react-components'

export interface CheckboxOption {
  value: string
  label: string
}

interface CheckboxGroupFieldProps {
  label: string
  hint: string
  options: CheckboxOption[]
  selected: readonly string[]
  message: string | undefined
  onToggle: (value: string, ticked: boolean) => void
}

export default function CheckboxGroupField({ label, hint, options, selected, message, onToggle }: CheckboxGroupFieldProps) {
  const labelId = useId()
  const hintId = useId()
  const messageId = useId()

  return (
    <Field
      label={{ children: label, id: labelId, htmlFor: undefined }}
      required
      hint={{ children: hint, id: hintId }}
      validationState={message ? 'error' : 'none'}
      validationMessage={message && { children: message, id: messageId }}
    >
      <FieldContextProvider value={undefined}>
        <div role="group" aria-labelledby={labelId} aria-describedby={message ? `${messageId} ${hintId}` : hintId}>
          {options.map((option, index) => (
            <Checkbox
              key={option.value}
              aria-invalid={index === 0 && message ? true : undefined}
              aria-describedby={index === 0 && message ? messageId : undefined}
              label={option.label}
              checked={selected.includes(option.value)}
              onChange={(_, data) => onToggle(option.value, data.checked === true)}
            />
          ))}
        </div>
      </FieldContextProvider>
    </Field>
  )
}
