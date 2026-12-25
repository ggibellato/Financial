import { useState } from 'react'

export function useEntityForm<T extends object>(values: T) {
  const [initialValues] = useState(() => JSON.stringify(values))
  const [isValidationShown, setIsValidationShown] = useState(false)
  const [revealedFields, setRevealedFields] = useState<Partial<Record<keyof T, true>>>({})
  const shown = (message: string, key?: keyof T) => (isValidationShown || (key !== undefined && revealedFields[key]) ? message : '')

  return {
    isDirty: JSON.stringify(values) !== initialValues,
    shown,
    fieldValidation: (message: string, key?: keyof T) => ({
      validationState: shown(message, key) ? ('error' as const) : ('none' as const),
      validationMessage: shown(message, key),
    }),
    revealValidation: () => setIsValidationShown(true),
    revealField: (key: keyof T) => setRevealedFields((current) => (current[key] ? current : { ...current, [key]: true })),
  }
}
