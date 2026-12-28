import { useId, useState } from 'react'
import { Spinner, Table, TableBody, TableHeader, TableHeaderCell, TableRow } from '@fluentui/react-components'
import { ArrowDownRegular, ArrowUpRegular } from '@fluentui/react-icons'
import type { AssetLineDto, AssetLineUpdateDto } from '../api/types'
import AdminEntityPage from '../components/AdminEntityPage'
import AssetLineFormDialog from '../components/AssetLineFormDialog'
import ConfirmDeleteDialog from '../components/ConfirmDeleteDialog'
import ConfirmDialog from '../components/ConfirmDialog'
import EmptyState from '../components/EmptyState'
import MissingValue from '../components/MissingValue'
import StatusAnnouncement from '../components/StatusAnnouncement'
import TruncatedText from '../components/TruncatedText'
import ActionsColumnHeader from '../components/grid/ActionsColumnHeader'
import DataTableCell from '../components/grid/DataTableCell'
import RowActionsCell, { IconAction } from '../components/grid/RowActionsCell'
import { rowDeleteState } from '../components/grid/rowDeleteState'
import { useAssetLines, type AssetLineMove, type MoveDirection } from '../hooks/useAssetLines'
import { usePendingDelete } from '../hooks/usePendingDelete'
import { useSuccessToast } from '../hooks/useSuccessToast'
import { ASSET_SECTIONS, assetSection, type AssetSection } from '../utils/assetSections'
import { getSaveErrorMessage } from '../utils/formatters'
import './AssetLinesPage.css'

const ACTIONS_COLUMN = 'data-table__col--action data-table__col--action-quadruple'
const MOVE_RUNNING = 'A move is in progress.'

interface MoveActionProps {
  line: AssetLineDto
  direction: MoveDirection
  isAtEdge: boolean
  runningMove: AssetLineMove | null
  onMove: () => void
}

function MoveAction({ line, direction, isAtEdge, runningMove, onMove }: MoveActionProps) {
  const isUp = direction === 'Up'
  const isRunning = runningMove?.id === line.id && runningMove.direction === direction
  const arrow = isUp ? <ArrowUpRegular /> : <ArrowDownRegular />
  const edgeReason = isUp ? 'Already first in its section.' : 'Already last in its section.'
  const blockedReason = runningMove ? MOVE_RUNNING : isAtEdge ? edgeReason : undefined
  return (
    <IconAction
      label={`Move ${line.name} ${isUp ? 'up' : 'down'}`}
      icon={isRunning ? <Spinner size="tiny" /> : arrow}
      blockedReason={blockedReason}
      disabledFocusable={blockedReason !== undefined}
      onClick={onMove}
    />
  )
}

interface AssetSectionTableProps {
  section: AssetSection
  lines: AssetLineDto[]
  runningMove: AssetLineMove | null
  deletingId: string | null
  onMove: (line: AssetLineDto, direction: MoveDirection) => void
  onEdit: (line: AssetLineDto) => void
  onDelete: (line: AssetLineDto) => void
}

function AssetSectionTable({ section, lines, runningMove, deletingId, onMove, onEdit, onDelete }: AssetSectionTableProps) {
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
              <TableHeaderCell className="data-table__col--text">Note</TableHeaderCell>
              <TableHeaderCell>Active</TableHeaderCell>
              <ActionsColumnHeader className={ACTIONS_COLUMN} />
            </TableRow>
          </TableHeader>
          <TableBody>
            {lines.map((line, index) => (
              <TableRow key={line.id}>
                <DataTableCell label="Name" className="data-table__col--text"><TruncatedText text={line.name} /></DataTableCell>
                <DataTableCell label="Currency">{line.currency}</DataTableCell>
                <DataTableCell label="Note" className="data-table__col--text">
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
                    line={line}
                    direction="Up"
                    isAtEdge={index === 0}
                    runningMove={runningMove}
                    onMove={() => onMove(line, 'Up')}
                  />
                  <MoveAction
                    line={line}
                    direction="Down"
                    isAtEdge={index === lines.length - 1}
                    runningMove={runningMove}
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

interface LineWithValuesDialogProps {
  line: AssetLineDto
  onDeactivate: (line: AssetLineDto) => Promise<unknown>
  onClose: () => void
}

function LineWithValuesDialog({ line, onDeactivate, onClose }: LineWithValuesDialogProps) {
  const [isDeactivating, setIsDeactivating] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const canDeactivate = line.isActive
  const advice = canDeactivate ? 'Deactivate it instead.' : 'It is already inactive.'

  const deactivate = async () => {
    setIsDeactivating(true)
    setError(null)
    try {
      await onDeactivate(line)
      onClose()
    } catch (err: unknown) {
      setError(getSaveErrorMessage(err, 'The asset line could not be deactivated. Try again.'))
      setIsDeactivating(false)
    }
  }

  return (
    <ConfirmDialog
      open
      title={`Can't delete ${line.name}`}
      message={`${line.name} in ${assetSection(line.section).label} has values in saved records and cannot be deleted. ${advice}`}
      confirmLabel={canDeactivate ? 'Deactivate' : undefined}
      cancelLabel={canDeactivate ? 'Cancel' : 'Close'}
      isBusy={isDeactivating}
      error={error}
      onConfirm={() => void deactivate()}
      onCancel={onClose}
    />
  )
}

export default function AssetLinesPage() {
  const {
    assetLines,
    accounts,
    brokers,
    isLoading,
    error,
    retry,
    createAssetLine,
    updateAssetLine,
    moveAssetLine,
    runningMove,
    deleteAssetLine,
    deletingId,
    actionError,
  } = useAssetLines()
  const [editingLine, setEditingLine] = useState<AssetLineDto | null>(null)
  const [isCreating, setIsCreating] = useState(false)
  const [moveAnnouncement, setMoveAnnouncement] = useState('')
  const { showSuccess } = useSuccessToast()
  const deletion = usePendingDelete((line: AssetLineDto) => {
    setMoveAnnouncement('')
    deleteAssetLine(line.id)
  })

  const closeFormDialog = () => {
    setEditingLine(null)
    setIsCreating(false)
  }

  const handleFormSubmit = async (values: AssetLineUpdateDto) => {
    const result = editingLine ? await updateAssetLine(editingLine.id, values) : await createAssetLine(values)
    setMoveAnnouncement('')
    closeFormDialog()
    return result
  }

  const deactivateLine = async ({ id, name, section, currency, note, sourceAccountId, sourceBroker }: AssetLineDto) => {
    await updateAssetLine(id, { name, section, currency, note, sourceAccountId, sourceBroker, isActive: false })
    setMoveAnnouncement('')
    showSuccess('Asset line deactivated')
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
            <AssetLineFormDialog
              assetLine={editingLine}
              accounts={accounts}
              brokers={brokers}
              onCancel={closeFormDialog}
              onSubmit={handleFormSubmit}
            />
          )}
          {deletion.pendingRow?.hasValues && (
            <LineWithValuesDialog line={deletion.pendingRow} onDeactivate={deactivateLine} onClose={deletion.cancel} />
          )}
          {deletion.pendingRow && !deletion.pendingRow.hasValues && (
            <ConfirmDeleteDialog
              entityLabel="asset line"
              message={
                <>
                  &ldquo;{deletion.pendingRow.name}&rdquo; in {assetSection(deletion.pendingRow.section).label} will be permanently removed.
                </>
              }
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
          runningMove={runningMove}
          deletingId={deletingId}
          onMove={(line, direction) => void handleMove(line, direction)}
          onEdit={setEditingLine}
          onDelete={deletion.request}
        />
      ))}
    </AdminEntityPage>
  )
}
