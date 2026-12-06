import { useState } from 'react'
import { Select, Table, TableBody, TableHeader, TableHeaderCell, TableRow } from '@fluentui/react-components'
import AdminEntityPage from '../components/AdminEntityPage'
import AssetFormDialog, { type AssetFormValues } from '../components/AssetFormDialog'
import { distinctSegments } from '../utils/assetSegments'
import { NOT_APPLICABLE_TRACKED_BY_BALANCE, initialTrackingMode, valuationMethodForCreate, valuationMethodForUpdate } from '../utils/trackingMode'
import ConfirmDeleteDialog from '../components/ConfirmDeleteDialog'
import MissingValue from '../components/MissingValue'
import NotApplicableLegend from '../components/NotApplicableLegend'
import TruncatedText from '../components/TruncatedText'
import DataTableCell from '../components/grid/DataTableCell'
import RowActionsCell from '../components/grid/RowActionsCell'
import { rowDeleteState } from '../components/grid/rowDeleteState'
import { useBrokers } from '../hooks/useBrokers'
import { usePortfolios } from '../hooks/usePortfolios'
import { assetKey, useAssets } from '../hooks/useAssets'
import { usePendingDelete } from '../hooks/usePendingDelete'
import type { AssetAdminDto } from '../api/types'
import ActionsColumnHeader from '../components/grid/ActionsColumnHeader'
import { formatN8 } from '../utils/formatters'

function deleteMessage(asset: AssetAdminDto): string {
  if (asset.positionType === 'Flat') {
    return asset.isTrackedByBalance
      ? 'has no money invested and will be archived into historic investments.'
      : 'holds zero quantity and will be archived into historic investments.'
  }
  return asset.isTrackedByBalance
    ? 'still has money invested and cannot be deleted. Withdraw the remaining balance first.'
    : `still holds a position of ${formatN8(asset.quantity)} and cannot be deleted. Close the position first.`
}

export default function AssetsPage() {
  const { assets, isLoading, error, retry, createAsset, updateAsset, deletingKey, deleteError, deleteAsset } =
    useAssets()
  const { brokers } = useBrokers()
  const { portfolios } = usePortfolios()
  const activeBrokers = brokers.filter((b) => b.status === 'Active')
  const activePortfolios = portfolios.filter((p) => p.brokerStatus === 'Active')

  const [brokerFilter, setBrokerFilter] = useState('')
  const [portfolioFilter, setPortfolioFilter] = useState('')
  const [classFilter, setClassFilter] = useState('')

  const [editingAsset, setEditingAsset] = useState<AssetAdminDto | null>(null)
  const [isCreating, setIsCreating] = useState(false)
  const deletion = usePendingDelete((row: AssetAdminDto) => deleteAsset(row.brokerName, row.portfolioName, row.name))
  const pendingDelete = deletion.pendingRow

  const closeFormDialog = () => {
    setEditingAsset(null)
    setIsCreating(false)
  }

  const handleFormSubmit = async (values: AssetFormValues) => {
    const result = editingAsset
      ? await updateAsset(
          editingAsset.brokerName,
          editingAsset.portfolioName,
          editingAsset.name,
          {
            name: values.name,
            isin: values.isin,
            exchange: values.exchange,
            ticker: values.ticker,
            country: values.country as AssetAdminDto['country'],
            localTypeCode: values.localTypeCode,
            // Left at its default ('Unknown') means the user never touched the Class picker, so the
            // backend re-derives it from the (possibly just-corrected) Country/LocalTypeCode; any
            // other selection is an explicit override.
            class: values.assetClass === 'Unknown' ? null : (values.assetClass as AssetAdminDto['class']),
            valuationMethod: valuationMethodForUpdate(initialTrackingMode(editingAsset), values.trackingMode),
            incomePolicy: null,
            segment: values.segment || null,
            pickSource: values.pickSource || null,
            cnpj: values.cnpj || null,
            administratorCnpj: values.administratorCnpj || null,
          },
          editingAsset.brokerStatus === 'Active' ? 'active' : 'historic',
        )
      : await createAsset({
          brokerName: values.brokerName,
          portfolioName: values.portfolioName,
          name: values.name,
          isin: values.isin,
          exchange: values.exchange,
          ticker: values.ticker,
          country: values.country as AssetAdminDto['country'],
          localTypeCode: values.localTypeCode,
          // Left at its default ('Unknown') means the user never touched the Class picker, so the
          // backend auto-resolves it from Country/LocalTypeCode; any other selection is an explicit
          // override.
          class: values.assetClass === 'Unknown' ? null : (values.assetClass as AssetAdminDto['class']),
          valuationMethod: valuationMethodForCreate(values.trackingMode),
          incomePolicy: null,
          segment: values.segment || null,
          pickSource: values.pickSource || null,
          cnpj: values.cnpj || null,
          administratorCnpj: values.administratorCnpj || null,
        })
    closeFormDialog()
    return result
  }

  const assetClasses = Array.from(new Set(assets.map((a) => a.class))).sort()
  const segments = distinctSegments(assets.map((a) => a.segment))

  const filteredAssets = assets.filter(
    (a) =>
      (brokerFilter === '' || a.brokerName === brokerFilter) &&
      (portfolioFilter === '' || a.portfolioName === portfolioFilter) &&
      (classFilter === '' || a.class === classFilter),
  )

  return (
    <AdminEntityPage
      title="Assets"
      createLabel="New asset"
      onCreate={() => setIsCreating(true)}
      belowHeader={
        <>
          <div className="admin-entity-page__filters">
            <Select aria-label="Filter by broker" value={brokerFilter} onChange={(e) => setBrokerFilter(e.target.value)}>
              <option value="">All brokers</option>
              {Array.from(new Set(assets.map((a) => a.brokerName))).sort().map((name) => (
                <option key={name} value={name}>
                  {name}
                </option>
              ))}
            </Select>
            <Select
              aria-label="Filter by portfolio"
              value={portfolioFilter}
              onChange={(e) => setPortfolioFilter(e.target.value)}
            >
              <option value="">All portfolios</option>
              {Array.from(new Set(assets.map((a) => a.portfolioName))).sort().map((name) => (
                <option key={name} value={name}>
                  {name}
                </option>
              ))}
            </Select>
            <Select aria-label="Filter by class" value={classFilter} onChange={(e) => setClassFilter(e.target.value)}>
              <option value="">All classes</option>
              {assetClasses.map((c) => (
                <option key={c} value={c}>
                  {c}
                </option>
              ))}
            </Select>
          </div>
          {assets.some((asset) => asset.isTrackedByBalance) && <NotApplicableLegend />}
        </>
      }
      actionError={deleteError}
      isLoading={isLoading}
      loadError={error}
      onRetry={retry}
      isEmpty={filteredAssets.length === 0}
      emptyMessage="No assets yet — create one to get started."
      dialogs={
        <>
          {(isCreating || editingAsset) && (
            <AssetFormDialog
              asset={editingAsset}
              activeBrokers={activeBrokers}
              portfolios={activePortfolios}
              segments={segments}
              onCancel={closeFormDialog}
              onSubmit={handleFormSubmit}
            />
          )}
          {pendingDelete && (
            <ConfirmDeleteDialog
              entityLabel="asset"
              message={<>&ldquo;{pendingDelete.name}&rdquo; {deleteMessage(pendingDelete)}</>}
              confirmDisabled={pendingDelete.positionType !== 'Flat'}
              onConfirm={deletion.confirm}
              onCancel={deletion.cancel}
            />
          )}
        </>
      }
    >
      <Table aria-label="Assets" className="data-table">
        <TableHeader>
          <TableRow>
            <TableHeaderCell>Name</TableHeaderCell>
            <TableHeaderCell>Ticker</TableHeaderCell>
            <TableHeaderCell>Broker</TableHeaderCell>
            <TableHeaderCell>Portfolio</TableHeaderCell>
            <TableHeaderCell>Class</TableHeaderCell>
            <TableHeaderCell className="data-table__col--numeric">Quantity</TableHeaderCell>
            <ActionsColumnHeader />
          </TableRow>
        </TableHeader>
        <TableBody>
          {filteredAssets.map((asset) => {
            const key = assetKey(asset.brokerName, asset.portfolioName, asset.name)
            return (
              <TableRow key={key}>
                <DataTableCell label="Name">
                  <TruncatedText text={asset.name} />
                </DataTableCell>
                <DataTableCell label="Ticker">{asset.ticker}</DataTableCell>
                <DataTableCell label="Broker"><TruncatedText text={asset.brokerName} /></DataTableCell>
                <DataTableCell label="Portfolio"><TruncatedText text={asset.portfolioName} /></DataTableCell>
                <DataTableCell label="Class">{asset.class}</DataTableCell>
                <DataTableCell label="Quantity" className="data-table__col--numeric">
                  {asset.isTrackedByBalance ? <MissingValue label={NOT_APPLICABLE_TRACKED_BY_BALANCE} /> : formatN8(asset.quantity)}
                </DataTableCell>
                <RowActionsCell
                  itemName={asset.name}
                  {...rowDeleteState(deletingKey, key)}
                  onEdit={() => setEditingAsset(asset)}
                  onDelete={() => deletion.request(asset)}
                />
              </TableRow>
            )
          })}
        </TableBody>
      </Table>
    </AdminEntityPage>
  )
}
