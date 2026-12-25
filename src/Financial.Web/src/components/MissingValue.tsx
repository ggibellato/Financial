import { MISSING_VALUE_PLACEHOLDER } from '../utils/formatters'

export const NOT_AVAILABLE = 'Not available'

interface MissingValueProps {
  label?: string
}

export default function MissingValue({ label = NOT_AVAILABLE }: MissingValueProps) {
  return (
    <span role="img" aria-label={label}>
      {MISSING_VALUE_PLACEHOLDER}
    </span>
  )
}
