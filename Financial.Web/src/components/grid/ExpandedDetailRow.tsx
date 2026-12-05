import type { ReactNode } from 'react'
import { TableCell, TableRow } from '@fluentui/react-components'

interface ExpandedDetailRowProps {
  detailId: string
  title: string
  colSpan: number
  className?: string
  children: (titleId: string) => ReactNode
}

export default function ExpandedDetailRow({ detailId, title, colSpan, className, children }: ExpandedDetailRowProps) {
  const titleId = `${detailId}-title`

  return (
    <TableRow className="data-table__detail-row">
      <TableCell className="data-table__cell--message" colSpan={colSpan}>
        <div id={detailId} className={className}>
          <p id={titleId} className="data-table__detail-title">
            {title}
          </p>
          {children(titleId)}
        </div>
      </TableCell>
    </TableRow>
  )
}
