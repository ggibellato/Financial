import { TableHeaderCell } from '@fluentui/react-components'
import { useCanSave } from '../../context/AccessContext'

interface ActionsColumnHeaderProps {
  className?: string
}

export default function ActionsColumnHeader({ className = 'data-table__col--action' }: ActionsColumnHeaderProps) {
  const canSave = useCanSave()
  if (!canSave) return null

  return <TableHeaderCell className={className} aria-label="Actions" />
}
