import { Text } from '@fluentui/react-components'
import CalculationCard from './CalculationCard'
import { formatAmount } from '../utils/formatters'
import { cashTotal, firstMissingPart, type CashPart } from '../utils/transactionTotal'

interface CashTotalSummaryProps {
  heading: string
  cashEffect: 'In' | 'Out'
  gross: CashPart | null
  deductions: CashPart[]
  currency: string | null | undefined
}

export default function CashTotalSummary({ heading, cashEffect, gross, deductions, currency }: CashTotalSummaryProps) {
  const total = cashTotal(cashEffect, gross, deductions)
  if (!total) {
    const missing = firstMissingPart(gross ? [gross, ...deductions] : deductions)
    return <Text>Enter {missing?.missing} to see the total.</Text>
  }

  return (
    <CalculationCard
      heading={heading}
      headingLevel="h3"
      lines={total.lines.map((line) => ({ label: line.label, value: formatAmount(line.value, currency) }))}
      result={{ label: total.resultLabel, value: formatAmount(total.net, currency) }}
    />
  )
}
