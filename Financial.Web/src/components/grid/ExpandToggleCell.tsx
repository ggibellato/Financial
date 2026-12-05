import { Button, TableCell, Tooltip } from '@fluentui/react-components'
import { ChevronDownRegular, ChevronRightRegular } from '@fluentui/react-icons'

interface ExpandToggleCellProps {
  detailLabel: string
  detailId: string
  isExpanded: boolean
  onToggle: () => void
  hasDetail?: boolean
}

export default function ExpandToggleCell({ detailLabel, detailId, isExpanded, onToggle, hasDetail = true }: ExpandToggleCellProps) {
  const label = `${isExpanded ? 'Hide' : 'Show'} ${detailLabel}`

  return (
    <TableCell className="data-table__col--expand">
      {hasDetail && (
        <Tooltip content={label} relationship="inaccessible" withArrow>
          <Button
            appearance="subtle"
            size="small"
            icon={isExpanded ? <ChevronDownRegular /> : <ChevronRightRegular />}
            aria-label={label}
            aria-expanded={isExpanded}
            aria-controls={detailId}
            onClick={onToggle}
          />
        </Tooltip>
      )}
    </TableCell>
  )
}
