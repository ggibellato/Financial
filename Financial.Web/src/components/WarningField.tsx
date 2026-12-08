import { Field, type FieldProps } from '@fluentui/react-components'
import { useVisuallyHiddenStyles } from '../styles/visuallyHidden'

interface WarningFieldProps extends Omit<FieldProps, 'validationState' | 'validationMessage'> {
  warning: string | undefined
}

export default function WarningField({ warning, ...fieldProps }: WarningFieldProps) {
  const hidden = useVisuallyHiddenStyles()

  return (
    <>
      <span role="status" className={hidden.visuallyHidden}>
        {warning}
      </span>
      <Field {...fieldProps} validationState={warning ? 'warning' : 'none'} validationMessage={warning} />
    </>
  )
}
