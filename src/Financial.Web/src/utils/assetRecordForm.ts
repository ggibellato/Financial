import type { AssetRecordDto, AssetRecordLineDto, AssetRecordSaveDto, AssetRecordSummaryDto } from '../api/types'
import { formatDayMonthYearUtc, hasAtMostTwoDecimals, sumPence, todayIsoDate } from './formatters'
import { INVALID_NUMBER_MESSAGE, parseNumberInput } from './numberInput'

export interface AssetRecordFormValues {
  date: string
  amounts: Record<string, string>
}

export interface AssetRecordFormErrors {
  date?: string
  amounts: Record<string, string>
  record?: string
}

export function assetRecordFormValues(record: AssetRecordDto): AssetRecordFormValues {
  return {
    date: record.date ?? todayIsoDate(),
    amounts: Object.fromEntries(record.lines.map((line) => [line.assetLineId, line.value === null ? '' : String(line.value)])),
  }
}

function amountProblem(amount: string): string | null {
  if (amount.trim() === '') return null
  if (parseNumberInput(amount) === null) return INVALID_NUMBER_MESSAGE
  return hasAtMostTwoDecimals(amount) ? null : 'Enter an amount with at most 2 decimal places.'
}

function hasRecordOn(records: AssetRecordSummaryDto[], date: string): boolean {
  return records.some((record) => record.date === date)
}

function dateProblem(date: string, otherRecords: AssetRecordSummaryDto[]): string | undefined {
  if (!date) return 'Enter a date.'
  return hasRecordOn(otherRecords, date)
    ? `There is already a record for ${formatDayMonthYearUtc(date)}. Open it or choose another date.`
    : undefined
}

export function assetRecordFormErrors({ date, amounts }: AssetRecordFormValues, otherRecords: AssetRecordSummaryDto[]): AssetRecordFormErrors {
  const problems = Object.entries(amounts).flatMap(([lineId, amount]) => {
    const problem = amountProblem(amount)
    return problem ? [[lineId, problem]] : []
  })
  return {
    date: dateProblem(date, otherRecords),
    amounts: Object.fromEntries(problems),
    record: Object.values(amounts).every((amount) => amount.trim() === '') ? 'Enter at least one value.' : undefined,
  }
}

export function hasAssetRecordErrors({ date, amounts, record }: AssetRecordFormErrors): boolean {
  return date !== undefined || record !== undefined || Object.keys(amounts).length > 0
}

export function newRecordDate(record: AssetRecordDto, date: string, records: AssetRecordSummaryDto[]): string | null {
  const candidate = date === record.date ? todayIsoDate() : date
  return hasRecordOn(records, candidate) ? null : candidate
}

export function activeAmounts(lines: AssetRecordLineDto[], amounts: Record<string, string>): Record<string, string> {
  return Object.fromEntries(lines.filter(({ isActive }) => isActive).map(({ assetLineId }) => [assetLineId, amounts[assetLineId]]))
}

export function toAssetRecordSave({ date, amounts }: AssetRecordFormValues): AssetRecordSaveDto {
  return {
    date,
    values: Object.entries(amounts).flatMap(([assetLineId, amount]) => {
      const value = parseNumberInput(amount)
      return value === null ? [] : [{ assetLineId, value }]
    }),
  }
}

export function typedTotal(lines: AssetRecordLineDto[], amounts: Record<string, string>): number | null {
  const typed = lines.map((line) => parseNumberInput(amounts[line.assetLineId])).filter((amount) => amount !== null)
  return typed.length > 0 ? sumPence(typed, (amount) => amount) / 100 : null
}
