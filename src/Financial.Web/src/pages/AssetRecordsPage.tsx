import { Button, Field, Select } from '@fluentui/react-components'
import { AddRegular } from '@fluentui/react-icons'
import { Link } from 'react-router-dom'
import AssetRecordForm from '../components/AssetRecordForm'
import ConfirmDeleteDialog from '../components/ConfirmDeleteDialog'
import DiscardChangesDialog from '../components/DiscardChangesDialog'
import EmptyState from '../components/EmptyState'
import ErrorState from '../components/ErrorState'
import LoadingState from '../components/LoadingState'
import { NEW_RECORD, useAssetRecords } from '../hooks/useAssetRecords'
import { useLeaveGuard } from '../hooks/useLeaveGuard'
import { formatDayMonthYearUtc } from '../utils/formatters'
import './AssetRecordsPage.css'

export default function AssetRecordsPage() {
  const model = useAssetRecords()
  const { records, record, values, selectedId, isSaving, deletion } = model
  const { confirmDiscard, isPromptOpen, keepEditing, discard } = useLeaveGuard(model.isDirty)

  const content = () => {
    if (model.isLoading) return <LoadingState />
    if (model.error) return <ErrorState message={model.error} onRetry={model.retry} />
    if (!record || !values) return model.isEmpty ? <EmptyState>No records yet.</EmptyState> : null
    if (record.lines.length === 0) {
      return (
        <EmptyState>
          There are no active lines. Add them in <Link to="/admin/cashflow/asset-lines">Asset lines</Link>.
        </EmptyState>
      )
    }
    return (
      <AssetRecordForm
        record={record}
        values={values}
        errors={model.errors}
        isSaving={isSaving}
        saveError={model.saveError}
        onDateChange={model.setDate}
        onAmountChange={model.setAmount}
        onSave={() => void model.save()}
        onCancel={() => confirmDiscard(model.cancel)}
        onDelete={() => deletion.request({ id: record.id!, date: record.date! })}
      />
    )
  }

  return (
    <div className="asset-records-page">
      <div className="asset-records-page__picker">
        {records.length > 0 && (
          <Field label="Record">
            <Select value={selectedId} disabled={isSaving} onChange={(_, { value }) => confirmDiscard(() => model.open(value))}>
              {selectedId === NEW_RECORD && <option value={NEW_RECORD}>New record</option>}
              {records.map(({ id, date }) => (
                <option key={id} value={id}>
                  {formatDayMonthYearUtc(date)}
                </option>
              ))}
            </Select>
          </Field>
        )}
        <Button appearance="primary" icon={<AddRegular />} disabled={isSaving} onClick={() => confirmDiscard(() => model.open(NEW_RECORD))}>
          New record
        </Button>
      </div>

      {content()}

      <DiscardChangesDialog open={isPromptOpen} onKeepEditing={keepEditing} onDiscard={discard} />
      <ConfirmDeleteDialog
        open={deletion.isOpen}
        entityLabel="record"
        message={deletion.target && `The record for ${formatDayMonthYearUtc(deletion.target.date)} will be permanently removed.`}
        isBusy={deletion.isDeleting}
        error={deletion.error}
        onConfirm={deletion.confirm}
        onCancel={deletion.cancel}
      />
    </div>
  )
}
