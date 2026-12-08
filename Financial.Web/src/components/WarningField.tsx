import { Field, type FieldProps } from '@fluentui/react-components'
import StatusAnnouncement from './StatusAnnouncement'

interface WarningFieldProps extends Omit<FieldProps, 'validationState' | 'validationMessage'> {
  warning: string | undefined
}

export default function WarningField({ warning, ...fieldProps }: WarningFieldProps) {

  return (
    <>
      <StatusAnnouncement message={warning} />
      <Field {...fieldProps} validationState={warning ? 'warning' : 'none'} validationMessage={warning} />
    </>
  )
}
