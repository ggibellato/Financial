import type { AssetPriceSnapshotDto } from '../api/types'
import { hasAtMostTwoDecimals, parseValidatedNumber, toInputDate } from './formatters'

export type HistoryMode = 'price' | 'balance'

export const MAX_NOTE_LENGTH = 100

export interface HistoryCopy {
  tabTitle: string
  addButton: string
  newFormTitle: string
  editFormTitle: string
  addSubmit: string
  valueLabel: string
  emptyText: string
  entryNoun: string
  saveFallback: string
  loadFallback: string
}

export const HISTORY_COPY: Record<HistoryMode, HistoryCopy> = {
  price: {
    tabTitle: 'Price history',
    addButton: 'New price',
    newFormTitle: 'New price',
    editFormTitle: 'Edit price',
    addSubmit: 'Add price',
    valueLabel: 'Price',
    emptyText: 'No prices yet — add the first price for this holding.',
    entryNoun: 'price',
    saveFallback: 'Failed to save price.',
    loadFallback: 'Unable to load price history.',
  },
  balance: {
    tabTitle: 'Balance history',
    addButton: 'Add balance',
    newFormTitle: 'New balance',
    editFormTitle: 'Edit balance',
    addSubmit: 'Add balance',
    valueLabel: 'Balance',
    emptyText: "No balance recorded yet. Add the balance XP shows to see this holding's value.",
    entryNoun: 'balance',
    saveFallback: "Couldn't save the balance. Try again.",
    loadFallback: 'Unable to load balance history.',
  },
}

export function historyModeOf(isTrackedByBalance: boolean | undefined): HistoryMode {
  return isTrackedByBalance ? 'balance' : 'price'
}

export interface HistoryEntryInput {
  date: string
  value: string
  note: string
}

export type HistoryEntryField = 'date' | 'value' | 'note'

export function validateHistoryEntry(
  mode: HistoryMode,
  { date, value, note }: HistoryEntryInput,
  today: string,
): Partial<Record<HistoryEntryField, string>> {
  const errors: Partial<Record<HistoryEntryField, string>> = {}
  const amount = parseValidatedNumber(value)

  if (!date.trim()) {
    errors.date = 'Date is required.'
  } else if (mode === 'balance' && date > today) {
    errors.date = "Date can't be in the future."
  }

  if (mode === 'price') {
    if (amount === null || amount <= 0) errors.value = 'Price must be a positive number.'
    return errors
  }

  if (amount === null || amount < 0) {
    errors.value = 'Enter a balance of 0 or more.'
  } else if (!hasAtMostTwoDecimals(value)) {
    errors.value = 'Enter a balance with up to 2 decimals.'
  }

  if (note.trim().length > MAX_NOTE_LENGTH) {
    errors.note = `Keep the note to ${MAX_NOTE_LENGTH} characters or fewer.`
  }

  return errors
}

export function isReplacingAnotherEntry(
  entries: readonly AssetPriceSnapshotDto[],
  date: string,
  editingDate: string | null,
): boolean {
  if (editingDate !== null && toInputDate(editingDate) === date) return false
  return entries.some((entry) => toInputDate(entry.date) === date)
}

export interface BalanceChange {
  change: number
  changePercent: number | null
}

export function changesSincePrevious(entries: readonly AssetPriceSnapshotDto[]): Map<string, BalanceChange> {
  const chronological = [...entries].sort((a, b) => toInputDate(a.date).localeCompare(toInputDate(b.date)))
  const changes = new Map<string, BalanceChange>()
  chronological.forEach((entry, index) => {
    if (index === 0) return
    const previous = chronological[index - 1].price
    const change = entry.price - previous
    changes.set(entry.date, { change, changePercent: previous === 0 ? null : (change / previous) * 100 })
  })
  return changes
}
