import { Field, InfoLabel, Input, type LabelProps } from '@fluentui/react-components'

interface CnpjFieldProps {
  value: string
  info: string
  validationState: 'error' | 'none'
  validationMessage: string
  onChange: (value: string) => void
  onBlur: () => void
}

export default function CnpjField({ value, info, validationState, validationMessage, onChange, onBlur }: CnpjFieldProps) {
  return (
    <Field
      label={{
        children: (_: unknown, props: LabelProps) => (
          <InfoLabel {...props} info={info}>
            CNPJ
          </InfoLabel>
        ),
      }}
      validationState={validationState}
      validationMessage={validationMessage}
    >
      <Input
        value={value}
        inputMode="numeric"
        autoComplete="off"
        input={{ size: 18 }}
        onChange={(e) => onChange(e.target.value)}
        onBlur={onBlur}
      />
    </Field>
  )
}
