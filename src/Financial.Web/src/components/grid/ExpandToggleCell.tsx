import { TableCell } from '@fluentui/react-components'
import { ChevronDownRegular, ChevronRightRegular } from '@fluentui/react-icons'
import DataTableCell from './DataTableCell'
import { EXPAND_COLUMN_LABEL } from './ExpandColumnHeader'
import { IconAction } from './RowActionsCell'

interface ExpandToggleCellProps {
  detailLabel: string
  detailId: string
  isExpanded: boolean
  onToggle: () => void
  hasDetail?: boolean
}

export default function ExpandToggleCell({ detailLabel, detailId, isExpanded, onToggle, hasDetail = true }: ExpandToggleCellProps) {
  if (!hasDetail) {
    return <TableCell className="data-table__col--expand data-table__cell--no-total" />
  }

  return (
    <DataTableCell label={EXPAND_COLUMN_LABEL} className="data-table__col--expand">
      <IconAction
        label={`${isExpanded ? 'Hide' : 'Show'} ${detailLabel}`}
        icon={isExpanded ? <ChevronDownRegular /> : <ChevronRightRegular />}
        aria-expanded={isExpanded}
        aria-controls={detailId}
        onClick={onToggle}
      />
    </DataTableCell>
  )
}
