import type { ReactNode } from 'react'
import MissingValue from '../components/MissingValue'
import { NOT_APPLICABLE_TRACKED_BY_BALANCE } from './trackingMode'

export function orMissing<T>(value: T | null | undefined, format: (value: T) => ReactNode, missingLabel?: string): ReactNode {
  return value == null ? <MissingValue label={missingLabel} /> : format(value)
}

export function orNotApplicable<T>(value: T | null | undefined, format: (value: T) => ReactNode): ReactNode {
  return value == null ? <MissingValue label={NOT_APPLICABLE_TRACKED_BY_BALANCE} /> : format(value)
}
