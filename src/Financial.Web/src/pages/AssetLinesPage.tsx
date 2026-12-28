import { useId, useState } from 'react'
import { Table, TableBody, TableHeader, TableHeaderCell, TableRow } from '@fluentui/react-components'
import { ArrowDownRegular, ArrowUpRegular } from '@fluentui/react-icons'
import type { AssetLineDto, AssetLineUpdateDto } from '../api/types'
import AdminEntityPage from '../components/AdminEntityPage'
import AssetLineFormDialog from '../components/AssetLineFormDialog'
import ConfirmDeleteDialog from '../components/ConfirmDeleteDialog'
import EmptyState from '../components/EmptyState'
import MissingValue from '../components/MissingValue'
import StatusAnnouncement from '../components/StatusAnnouncement'
import TruncatedText from '../components/TruncatedText'
import ActionsColumnHeader from '../components/grid/ActionsColumnHeader'
import DataTableCell from '../components/grid/DataTableCell'
import RowActionsCell, { IconAction } from '../components/grid/RowActionsCell'
import { rowDeleteState } from '../components/grid/rowDeleteState'
import { useAssetLines, type MoveDirection } from '../hooks/useAssetLines'
import { usePendingDelete } from '../hooks/usePendingDelete'
import { ASSET_SECTIONS, assetSection, type AssetSection } from '../utils/assetSections'
import './AssetLinesPage.css'

const ACTIONS_COLUMN = 'data-table__col--action data-table__col--action-quadruple'
const MOVE_RUNNING = 'A move is in progress.'

interface MoveActionProps {
  lineName: string
  direction: MoveDirection
  isAtEdge: boolean
  isMoving: boolean
  onMove: () => void
}

function MoveAction({ lineName, direction, isAtEdge, isMoving, onMove }: MoveActionProps) {
  const isUp = direction === 'Up'
  const edgeReason = isUp ? 'Already first in its section.' : 'Already last in its section.'
  const blockedReason = isMoving ? MOVE_RUNNING : isAtEdge ? edgeReason : undefined
  return (
    <IconAction
      label={`Move ${lineName} ${isUp ? 'up' : 'down'}`}
      icon={isUp ? <ArrowUpRegular /> : <ArrowDownRegular />}
      blockedReason={blockedReason}
      disabledFocusable={blockedReason !== undefined}
      onClick={onMove}
    />
  )
}

interface AssetSectionTableProps {
  section: AssetSection
  lines: AssetLineDto[]
  isMoving: boolean
  deletingId: string | null
  onMove: (line: AssetLineDto, direction: MoveDirection) => void
  onEdit: (line: AssetLineDto) => void
  onDelete: (line: AssetLineDto) => void
}

function AssetSectionTable({ section, lines, isMoving, deletingId, onMove, onEdit, onDelete }: AssetSectionTableProps) {
  const headingId = useId()
  return (
    <>
      <h3 id={headingId} className="asset-lines__section-title">{section.label}</h3>
      {lines.length === 0 ? (
        <EmptyState>No lines in this section.</EmptyState>
      ) : (
        <Table aria-labelledby={headingId} className="data-table data-table--shared-text">
          <TableHeader>
            <TableRow>
              <TableHeaderCell className="data-table__col--text">Name</TableHeaderCell>
              <TableHeaderCell>Currency</TableHeaderCell>
              <TableHeaderCell className="data-table__col--text-long">Note</TableHeaderCell>
              <TableHeaderCell>Active</TableHeaderCell>
              <ActionsColumnHeader className={ACTIONS_COLUMN} />
            </TableRow>
          </TableHeader>
          <TableBody>
            {lines.map((line, index) => (
              <TableRow key={line.id}>
                <DataTableCell label="Name" className="data-table__col--text"><TruncatedText text={line.name} /></DataTableCell>
                <DataTableCell label="Currency">{line.currency}</DataTableCell>
                <DataTableCell label="Note" className="data-table__col--text-long">
                  {line.note ? <TruncatedText text={line.note} /> : <MissingValue label="None" />}
                </DataTableCell>
                <DataTableCell label="Active">{line.isActive ? 'Yes' : 'No'}</DataTableCell>
                <RowActionsCell
                  className={ACTIONS_COLUMN}
                  itemName={line.name}
                  {...rowDeleteState(deletingId, line.id)}
                  onEdit={() => onEdit(line)}
                  onDelete={() => onDelete(line)}
                >
                  <MoveAction
                    lineName={line.name}
                    direction="Up"
                    isAtEdge={index === 0}
                    isMoving={isMoving}
                    onMove={() => onMove(line, 'Up')}
                  />
                  <MoveAction
                    lineName={line.name}
                    direction="Down"
                    isAtEdge={index === lines.length - 1}
                    isMoving={isMoving}
                    onMove={() => onMove(line, 'Down')}
                  />
                </RowActionsCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      )}
    </>
  )
}

export default function AssetLinesPage() {
  const {
    assetLines,
    isLoading,
    error,
    retry,
    createAssetLine,
    updateAssetLine,
    moveAssetLine,
    isMoving,
    deleteAssetLine,
    deletingId,
    actionError,
  } = useAssetLines()
  const [editingLine, setEditingLine] = useState<AssetLineDto | null>(null)
  const [isCreating, setIsCreating] = useState(false)
  const [moveAnnouncement, setMoveAnnouncement] = useState('')
  const deletion = usePendingDelete((line: AssetLineDto) => deleteAssetLine(line.id))

  const closeFormDialog = () => {
    setEditingLine(null)
    setIsCreating(false)
  }

  const handleFormSubmit = async (values: AssetLineUpdateDto) => {
    const result = editingLine ? await updateAssetLine(editingLine.id, values) : await createAssetLine(values)
    closeFormDialog()
    return result
  }

  const linesOf = (section: string) => assetLines.filter((line) => line.section === section)

  const handleMove = async (line: AssetLineDto, direction: MoveDirection) => {
    const sectionLines = linesOf(line.section)
    const place = sectionLines.indexOf(line) + 1
    const newPlace = direction === 'Up' ? place - 1 : place + 1
    setMoveAnnouncement('')
    if (await moveAssetLine(line.id, direction)) {
      setMoveAnnouncement(
        `${line.name} moved ${direction.toLowerCase()}. Now ${newPlace} of ${sectionLines.length} in ${assetSection(line.section).label}.`,
      )
    }
  }

  return (
    <AdminEntityPage
      title="Asset lines"
      createLabel="New asset line"
      onCreate={() => setIsCreating(true)}
      actionError={actionError}
      belowActionError={<StatusAnnouncement message={moveAnnouncement} />}
      isLoading={isLoading}
      loadError={error}
      onRetry={retry}
      isEmpty={assetLines.length === 0}
      emptyMessage="No lines yet. Add the first one."
      dialogs={
        <>
          {(isCreating || editingLine) && (
            <AssetLineFormDialog assetLine={editingLine} onCancel={closeFormDialog} onSubmit={handleFormSubmit} />
          )}
          {deletion.pendingRow && (
            <ConfirmDeleteDialog
              entityLabel="asset line"
              message={<>&ldquo;{deletion.pendingRow.name}&rdquo; will be permanently removed.</>}
              onConfirm={deletion.confirm}
              onCancel={deletion.cancel}
            />
          )}
        </>
      }
    >
      {ASSET_SECTIONS.map((section) => (
        <AssetSectionTable
          key={section.value}
          section={section}
          lines={linesOf(section.value)}
          isMoving={isMoving}
          deletingId={deletingId}
          onMove={(line, direction) => void handleMove(line, direction)}
          onEdit={setEditingLine}
          onDelete={deletion.request}
        />
      ))}
    </AdminEntityPage>
  )
}
