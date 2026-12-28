export interface FieldError {
  fieldId: string
  message: string
}

const INVALID_FIELD = '[aria-invalid="true"]:not(:disabled)'

function textOf(ids: string | null): string {
  const elements = (ids ?? '')
    .split(' ')
    .map((id) => (id ? document.getElementById(id) : null))
    .filter((element): element is HTMLElement => !!element?.textContent?.trim())
  const chosen = elements.find((element) => element.getAttribute('role') === 'alert') ?? elements[0]
  return chosen?.textContent?.trim() ?? ''
}

function labelOf(field: HTMLElement): string {
  const labelledBy = textOf(field.getAttribute('aria-labelledby'))
  return labelledBy || (field as HTMLInputElement).labels?.[0]?.textContent?.trim() || field.getAttribute('aria-label') || ''
}

interface DescribedField {
  field: HTMLElement
  group: string | null | undefined
  message: string
}

function describe(field: HTMLElement): DescribedField {
  return {
    field,
    group: field.closest('[role="group"][aria-label]')?.getAttribute('aria-label'),
    message: textOf(field.getAttribute('aria-describedby')) || `${labelOf(field)}: check this field.`,
  }
}

function summaryMessage({ field, group, message }: DescribedField, all: DescribedField[]): string {
  const isRepeated = all.filter((other) => other.group === group && other.message === message).length > 1
  const place = [group, isRepeated && labelOf(field)].filter(Boolean).join(', ')
  return place ? `${place}: ${message}` : message
}

export function generalErrorOf(message: string | null, fieldErrors: object): string | null {
  return Object.keys(fieldErrors).length === 0 ? message : null
}

export function collectFieldErrors(container: HTMLElement | null): FieldError[] {
  return Array.from(container?.querySelectorAll<HTMLElement>(INVALID_FIELD) ?? [])
    .filter((field) => field.id)
    .map(describe)
    .map((described, _, all) => ({ fieldId: described.field.id, message: summaryMessage(described, all) }))
}
