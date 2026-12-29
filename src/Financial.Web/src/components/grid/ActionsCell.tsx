import type { ReactNode } from 'react'
import { TableCell } from '@fluentui/react-components'

interface ActionsCellProps {
  className?: string
  children: ReactNode
}

export default function ActionsCell({ className = 'data-table__col--action', children }: ActionsCellProps) {
  return (
    <TableCell className={className}>
      <div className="data-table__actions-cell">{children}</div>
    </TableCell>
  )
}
