import { Text } from '@fluentui/react-components'
import { type ReactNode, useId } from 'react'
import type { SectionTotalItem } from '../utils/currencyFooterItems'
import './CalculationCard.css'

export interface CalculationResult extends SectionTotalItem {
  tone?: 'positive' | 'negative'
}

export interface CalculationLine extends SectionTotalItem {
  isSubtotal?: boolean
  startsGroup?: boolean
}

interface CalculationCardProps {
  heading: string
  headingLevel?: 'h2' | 'h3'
  lines: CalculationLine[]
  result: CalculationResult
  className?: string
  children?: ReactNode
}

function groupLines(lines: CalculationLine[]): CalculationLine[][] {
  return lines.reduce<CalculationLine[][]>((groups, line) => {
    if (groups.length === 0 || line.startsGroup) groups.push([line])
    else groups[groups.length - 1].push(line)
    return groups
  }, [])
}

export default function CalculationCard({ heading, headingLevel = 'h2', lines, result, className, children }: CalculationCardProps) {
  const headingId = useId()

  return (
    <div className={className ? `calculation-card ${className}` : 'calculation-card'}>
      <Text as={headingLevel} id={headingId} weight="semibold" size={400}>
        {heading}
      </Text>
      <table className="calculation-card__sum" aria-labelledby={headingId}>
        {groupLines(lines).map((group) => (
          <tbody key={group[0].label} className="calculation-card__group">
            {group.map((line) => (
              <tr key={line.label} className={line.isSubtotal ? 'calculation-card__line--subtotal' : undefined}>
                <th scope="row">{line.label}</th>
                <td>{line.isSubtotal ? <strong>{line.value}</strong> : line.value}</td>
              </tr>
            ))}
          </tbody>
        ))}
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
