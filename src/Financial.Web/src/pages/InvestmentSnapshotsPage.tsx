import { Button, Field, Table, TableBody, TableCell, TableHeader, TableRow, Text } from '@fluentui/react-components'
import ActionErrorAlert from '../components/ActionErrorAlert'
import type { InvestmentSnapshotDto } from '../api/types'
import ErrorState from '../components/ErrorState'
import { useCanSave } from '../context/AccessContext'
import LoadingState from '../components/LoadingState'
import ReadOnlyInput from '../components/ReadOnlyInput'
import DataTableCell from '../components/grid/DataTableCell'
import SortableColumnHeader from '../components/grid/SortableColumnHeader'
import SuggestedValuesPanel from '../components/SuggestedValuesPanel'
import { useFormPanelStyles } from '../components/formPanelStyles'
import { useSortableRows, type SortAccessor } from '../hooks/useSortableRows'
import { useFieldError } from '../hooks/useFieldError'
import { useInvestmentSnapshots } from '../hooks/useInvestmentSnapshots'
import { useSuggestedValues } from '../hooks/useSuggestedValues'
import { formatLongMonthYear, formatN2, SAVING_LABEL } from '../utils/formatters'
import ActionsColumnHeader from '../components/grid/ActionsColumnHeader'
import RowActionsCell from '../components/grid/RowActionsCell'
import { generalErrorOf } from '../utils/fieldErrors'
import './InvestmentSnapshotsPage.css'
import NumberField from '../components/NumberField'

function SnapshotColumns({ hasActions }: { hasActions: boolean }) {
  return (
    <colgroup>
      <col />
      <col className="investment-snapshots-page__col-value" />
      {hasActions && <col className="investment-snapshots-page__col-actions" />}
    </colgroup>
  )
}

function snapshotLabel(snapshot: InvestmentSnapshotDto) {
  return snapshot.isLiability ? `${snapshot.accountName} (liability)` : snapshot.accountName
}

interface SnapshotRowProps {
  snapshot: InvestmentSnapshotDto
  onEdit: (snapshot: InvestmentSnapshotDto) => void
}

function SnapshotRow({ snapshot, onEdit }: SnapshotRowProps) {
  return (
    <TableRow>
      <DataTableCell label="Account">{snapshotLabel(snapshot)}</DataTableCell>
      <DataTableCell label="Value" className="data-table__col--numeric">
        {formatN2(snapshot.value)}
      </DataTableCell>
      <RowActionsCell itemName={`snapshot ${snapshotLabel(snapshot)}`} onEdit={() => onEdit(snapshot)} />
    </TableRow>
  )
}

export default function InvestmentSnapshotsPage() {
  const canSave = useCanSave()
  const {
    year,
    month,
    monthInputValue,
    setMonthInputValue,
    snapshots,
    totalValue,
    isLoading,
    error,
    retry,
    refresh,
    editingSnapshot,
    editValue,
    isSaving,
    saveError,
    saveErrorFields,
    setEditValue,
    showEditForm,
    cancelEdit,
    saveEdit,
  } = useInvestmentSnapshots()

  const suggestedValues = useSuggestedValues(year, month, refresh)
  const styles = useFormPanelStyles()
  const fieldError = useFieldError(saveErrorFields)

  const openSuggestValues = () => {
    cancelEdit()
    suggestedValues.open()
  }

  const openEditForm = (snapshot: InvestmentSnapshotDto) => {
    suggestedValues.close()
    showEditForm(snapshot)
  }

  const snapshotAccessors: Record<string, SortAccessor<InvestmentSnapshotDto>> = {
    account: (snapshot) => snapshot.accountName,
    value: (snapshot) => snapshot.value,
  }
  const { sortedRows: sortedSnapshots, sortState, requestSort } = useSortableRows(snapshots, snapshotAccessors)

  return (
    <div className="investment-snapshots-page">
      <div className="investment-snapshots-page__month-picker">
        <label htmlFor="investment-snapshots-month">Month</label>
        <input
          id="investment-snapshots-month"
          type="month"
          value={monthInputValue}
          onChange={(e) => setMonthInputValue(e.target.value)}
        />
        {canSave && (
          <Button appearance="primary" onClick={openSuggestValues}>
            Suggest values
          </Button>
        )}
      </div>

      {suggestedValues.isOpen && (
        <SuggestedValuesPanel
          phase={suggestedValues.phase}
          fetchError={suggestedValues.fetchError}
          rows={suggestedValues.rows}
          notUpdated={suggestedValues.notUpdated}
          checkedCount={suggestedValues.checkedCount}
          applyProgress={suggestedValues.applyProgress}
          succeededCount={suggestedValues.succeededCount}
          failedRows={suggestedValues.failedRows}
          onToggleIncluded={suggestedValues.toggleIncluded}
          onSetValue={suggestedValues.setValue}
          onApply={() => void suggestedValues.apply()}
          onRetryFailed={() => void suggestedValues.retryFailed()}
          onRetryFetch={suggestedValues.retryFetch}
          onClose={suggestedValues.close}
        />
      )}

      {editingSnapshot && (
        <div className={styles.panel}>
          <Text as="h2" weight="semibold" size={400}>
            Edit snapshot – {formatLongMonthYear(editingSnapshot.year, editingSnapshot.month)}
          </Text>

          <div className={styles.grid}>
            <Field label="Account">
              <ReadOnlyInput value={snapshotLabel(editingSnapshot)} />
            </Field>
            <NumberField
              label="Value"
              required
              validationState={fieldError('editValue') ? 'error' : 'none'}
              validationMessage={fieldError('editValue')}
              inputMode="text"
              value={editValue}
              onValueChange={setEditValue}
            />
          </div>

          <div className={styles.actions}>
            <Button appearance="primary" disabled={isSaving} onClick={saveEdit}>
              {isSaving ? SAVING_LABEL : 'Save'}
            </Button>
            <Button appearance="secondary" onClick={cancelEdit}>
              Cancel
            </Button>
          </div>

          <ActionErrorAlert message={generalErrorOf(saveError, saveErrorFields)} />
        </div>
      )}

      {isLoading ? (
        <LoadingState />
      ) : error ? (
        <ErrorState message={error} onRetry={retry} />
      ) : (
        <div className="investment-snapshots-page__content">
          <section className="investment-snapshots-page__section">
            <Table className="investment-snapshots-page__table data-table" aria-label="Investment snapshots">
              <SnapshotColumns hasActions={canSave} />
              <TableHeader>
                <TableRow>
                  <SortableColumnHeader
                    label="Account"
                    columnKey="account"
                    sortDirection={sortState?.columnKey === 'account' ? sortState.direction : undefined}
                    onSort={requestSort}
                  />
                  <SortableColumnHeader
                    label="Value"
                    columnKey="value"
                    numeric
                    sortDirection={sortState?.columnKey === 'value' ? sortState.direction : undefined}
                    onSort={requestSort}
                  />
                  <ActionsColumnHeader />
                </TableRow>
              </TableHeader>
              <TableBody>
                {sortedSnapshots.map((snapshot) => (
                  <SnapshotRow key={snapshot.accountId} snapshot={snapshot} onEdit={openEditForm} />
                ))}
              </TableBody>
              <tfoot>
                <TableRow>
                  <DataTableCell label="Total">Total (net of liabilities)</DataTableCell>
                  <DataTableCell label="Value" className="data-table__col--numeric">
                    {formatN2(totalValue)}
                  </DataTableCell>
                  {canSave && <TableCell />}
                </TableRow>
              </tfoot>
            </Table>
          </section>
        </div>
      )}
    </div>
  )
}
