import { useState } from 'react'

export function useEntityForm(values: object) {
  const [initialValues] = useState(() => JSON.stringify(values))
  const [isValidationShown, setIsValidationShown] = useState(false)
  const [revealedFields, setRevealedFields] = useState<ReadonlySet<string>>(() => new Set())
  const shown = (message: string, key?: string) =>
    isValidationShown || (key !== undefined && revealedFields.has(key)) ? message : ''

  return {
    isDirty: JSON.stringify(values) !== initialValues,
    shown,
    fieldValidation: (message: string, key?: string) => ({
      validationState: shown(message, key) ? ('error' as const) : ('none' as const),
      validationMessage: shown(message, key),
    }),
    revealValidation: () => setIsValidationShown(true),
    revealField: (key: string) => setRevealedFields((current) => (current.has(key) ? current : new Set(current).add(key))),
  }
}
