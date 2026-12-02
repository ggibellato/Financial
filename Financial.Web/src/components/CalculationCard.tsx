import { Text } from '@fluentui/react-components'
import { type ReactNode, useId } from 'react'
import type { SectionTotalItem } from '../utils/currencyFooterItems'
import './CalculationCard.css'

export interface CalculationResult extends SectionTotalItem {
  tone?: 'positive' | 'negative'
}

interface CalculationCardProps {
  heading: string
  headingLevel?: 'h2' | 'h3'
  lines: SectionTotalItem[]
  result: CalculationResult
  className?: string
  children?: ReactNode
}

export default function CalculationCard({ heading, headingLevel = 'h2', lines, result, className, children }: CalculationCardProps) {
  const headingId = useId()

  return (
    <div className={className ? `calculation-card ${className}` : 'calculation-card'}>
      <Text as={headingLevel} id={headingId} weight="semibold" size={400}>
        {heading}
      </Text>
      <table className="calculation-card__sum" aria-labelledby={headingId}>
        <tbody>
          {lines.map((line) => (
            <tr key={line.label}>
              <th scope="row">{line.label}</th>
              <td>{line.value}</td>
            </tr>
          ))}
        </tbody>
        <tfoot>
          <tr>
            <th scope="row">{result.label}</th>
            <td className={result.tone ? `calculation-card__value--${result.tone}` : undefined}>
              <strong>{result.value}</strong>
            </td>
          </tr>
        </tfoot>
      </table>
      {children}
    </div>
  )
}
