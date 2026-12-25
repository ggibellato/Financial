import type { MonthStartColumnDto, MonthStartValueDto } from '../api/types'
import { useVisuallyHiddenStyles } from '../styles/visuallyHidden'
import { formatAmount, formatDayMonthUtc, formatN2 } from '../utils/formatters'
import MissingValue from './MissingValue'

interface MonthStartValueProps {
  value: MonthStartValueDto
  column: MonthStartColumnDto
  isTrackedByBalance: boolean
}

export default function MonthStartValue({ value, column, isTrackedByBalance }: MonthStartValueProps) {
  const hidden = useVisuallyHiddenStyles()

  if (value.value == null || value.unitPrice == null || value.priceDate == null) {
    const detail = `No saved ${isTrackedByBalance ? 'balance' : 'price'} between ${formatDayMonthUtc(column.earliestPriceDate)} and ${formatDayMonthUtc(column.latestPriceDate)}`
    return (
      <span title={detail}>
        <MissingValue label={detail} />
      </span>
    )
  }

  const saved = `${formatAmount(value.unitPrice, value.currency)} saved ${formatDayMonthUtc(value.priceDate)}`
  const detail = isTrackedByBalance ? `Balance ${saved}` : saved
  return (
    <span title={detail}>
      {formatN2(value.value)}
      <span className={hidden.visuallyHidden}>, {detail}</span>
    </span>
  )
}
