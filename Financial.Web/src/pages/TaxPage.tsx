import {
  Button,
  Field,
  Select,
  Table,
  TableBody,
  TableHeader,
  TableHeaderCell,
  TableRow,
} from '@fluentui/react-components'
import { DocumentArrowDownRegular, DocumentTextRegular, OpenRegular } from '@fluentui/react-icons'
import { memo, useCallback, useMemo, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import BensEDireitosDialog from '../components/BensEDireitosDialog'
import EmptyState from '../components/EmptyState'
import ErrorState from '../components/ErrorState'
import LoadingState from '../components/LoadingState'
import ActionsColumnHeader from '../components/grid/ActionsColumnHeader'
import DataTableCell from '../components/grid/DataTableCell'
import ExpandColumnHeader from '../components/grid/ExpandColumnHeader'
import ExpandedDetailRow from '../components/grid/ExpandedDetailRow'
import ExpandToggleCell from '../components/grid/ExpandToggleCell'
import RowActionsCell, { IconAction } from '../components/grid/RowActionsCell'
import SortableColumnHeader from '../components/grid/SortableColumnHeader'
import { DATE_DESC_SORT, useSortableRows, type SortAccessor } from '../hooks/useSortableRows'
import { assetGroupKey, useTaxWorkbook } from '../hooks/useTaxWorkbook'
import type { BensEDireitosRequest } from '../api/financialApiClient'
import type { TaxCategoryTotalDto, TaxWorkbookAssetDto, TaxWorkbookEntryDto } from '../api/types'
import { EVENT_CATEGORY_LABELS } from '../utils/eventCategory'
import { formatN2, formatShortDateUtc } from '../utils/formatters'
import { holdingRouteForScope } from '../utils/holdingNavigation'
import { orMissing } from '../utils/orMissing'
import './TaxPage.css'

const AMOUNT_LABELS = ['Proceeds', 'Cost basis', 'Gain/loss', 'Gross', 'Withheld', 'Net'] as const
const ASSET_COLUMNS_BESIDE_AMOUNTS = 6
const ASSET_TABLE_COLUMN_COUNT = AMOUNT_LABELS.length + ASSET_COLUMNS_BESIDE_AMOUNTS

const EVENT_SORT_ACCESSORS: Record<string, SortAccessor<TaxWorkbookEntryDto>> = {
  date: (entry) => new Date(entry.date),
}

type Amounts = readonly (number | null | undefined)[]

function entryAmounts(entry: TaxWorkbookEntryDto): Amounts {
  return [entry.proceeds, entry.costBasis, entry.gainLoss, entry.grossAmount, entry.withheldAmount, entry.netAmount]
}

function totalAmounts(totals: TaxCategoryTotalDto | TaxWorkbookAssetDto): Amounts {
  return [
    totals.totalProceeds,
    totals.totalCostBasis,
    totals.totalGainLoss,
    totals.totalGrossAmount,
    totals.totalWithheldAmount,
    totals.totalNetAmount,
  ]
}

function AmountCells({ values }: { values: Amounts }) {
  return AMOUNT_LABELS.map((label, index) => (
    <DataTableCell key={label} label={label} className="data-table__col--numeric">
      {orMissing(values[index], formatN2)}
    </DataTableCell>
  ))
}

function AmountHeaderCells() {
  return AMOUNT_LABELS.map((label) => (
    <TableHeaderCell key={label} className="data-table__col--numeric">
      {label}
    </TableHeaderCell>
  ))
}

function assetLabel(group: TaxWorkbookAssetDto): string {
  const { assetName, ticker } = group
  const tickerAddsInformation = ticker !== '' && ticker.toLocaleLowerCase() !== assetName.toLocaleLowerCase()
  return tickerAddsInformation ? `${assetName} (${ticker})` : assetName
}

function distinctCategories(entries: TaxWorkbookEntryDto[]): string {
  return [...new Set(entries.map((entry) => EVENT_CATEGORY_LABELS[entry.eventCategory]))].join(', ')
}

function EntryRow({ entry }: { entry: TaxWorkbookEntryDto }) {
  return (
    <TableRow>
      <DataTableCell label="Date">{formatShortDateUtc(entry.date)}</DataTableCell>
      <DataTableCell label="Category">{EVENT_CATEGORY_LABELS[entry.eventCategory]}</DataTableCell>
      <AmountCells values={entryAmounts(entry)} />
    </TableRow>
  )
}

function AssetEventsTable({ entries, titleId }: { entries: TaxWorkbookEntryDto[]; titleId: string }) {
  const { sortedRows, sortState, requestSort } = useSortableRows(entries, EVENT_SORT_ACCESSORS, DATE_DESC_SORT)

  return (
    <Table className="data-table" aria-labelledby={titleId}>
      <TableHeader>
        <TableRow>
          <SortableColumnHeader
            label="Date"
            columnKey="date"
            sortDirection={sortState?.columnKey === 'date' ? sortState.direction : undefined}
            onSort={requestSort}
          />
          <TableHeaderCell>Category</TableHeaderCell>
          <AmountHeaderCells />
        </TableRow>
      </TableHeader>
      <TableBody>
        {sortedRows.map((entry) => (
          <EntryRow key={entry.id} entry={entry} />
        ))}
      </TableBody>
    </Table>
  )
}

function CategoryTotalRow({ total }: { total: TaxCategoryTotalDto }) {
  return (
    <TableRow>
      <DataTableCell label="Category">{EVENT_CATEGORY_LABELS[total.eventCategory]}</DataTableCell>
      <AmountCells values={totalAmounts(total)} />
    </TableRow>
  )
}

interface AssetRowProps {
  group: TaxWorkbookAssetDto
  groupKey: string
  panelId: string
  isExpanded: boolean
  onToggle: (groupKey: string) => void
  onOpenBensEDireitos?: (opening: BensEDireitosOpening) => void
}

interface BensEDireitosOpening {
  group: TaxWorkbookAssetDto
  opener: HTMLElement
}

const AssetRow = memo(function AssetRow({ group, groupKey, panelId, isExpanded, onToggle, onOpenBensEDireitos }: AssetRowProps) {
  const navigate = useNavigate()
  const label = assetLabel(group)

  const openHolding = () =>
    navigate(holdingRouteForScope(group.scope), {
      state: {
        pendingSelection: {
          brokerName: group.brokerName,
          portfolioName: group.portfolioName,
          assetName: group.assetName,
        },
      },
    })

  return (
    <>
      <TableRow>
        <ExpandToggleCell
          detailLabel={`events for ${label}`}
          detailId={panelId}
          isExpanded={isExpanded}
          onToggle={() => onToggle(groupKey)}
        />
        <DataTableCell label="Asset">{label}</DataTableCell>
        <DataTableCell label="Broker">{group.brokerName}</DataTableCell>
        <DataTableCell label="Categories">{distinctCategories(group.entries)}</DataTableCell>
        <AmountCells values={totalAmounts(group)} />
        <DataTableCell label="Events" className="data-table__col--numeric">
          {group.entries.length}
        </DataTableCell>
        <RowActionsCell itemName={label}>
          <IconAction label={`Open holding ${label}`} icon={<OpenRegular />} onClick={openHolding} />
          {onOpenBensEDireitos && group.isFii && (
            <IconAction
              label={`Bens e Direitos for ${label}`}
              icon={<DocumentTextRegular />}
              onClick={(event) => onOpenBensEDireitos({ group, opener: event.currentTarget })}
            />
          )}
        </RowActionsCell>
      </TableRow>
      {isExpanded && (
        <ExpandedDetailRow
          detailId={panelId}
          title={`Events for ${label}`}
          colSpan={ASSET_TABLE_COLUMN_COUNT}
          className="tax-page__events-panel"
        >
          {(titleId) => <AssetEventsTable entries={group.entries} titleId={titleId} />}
        </ExpandedDetailRow>
      )}
    </>
  )
})

export default function TaxPage() {
  const {
    isLoadingOptions,
    optionsError,
    retryOptions,
    jurisdictions,
    taxYearsForJurisdiction,
    jurisdiction,
    taxYear,
    selectJurisdiction,
    selectTaxYear,
    workbook,
    isLoadingWorkbook,
    workbookError,
    retryWorkbook,
    hasAssets,
    exportCsv,
    expandedAssetKeys,
    toggleAsset,
    expandAllAssets,
    collapseAllAssets,
  } = useTaxWorkbook()
  const [bensEDireitosOpening, setBensEDireitosOpening] = useState<BensEDireitosOpening | null>(null)
  const bensEDireitosGroup = bensEDireitosOpening?.group ?? null
  const closeBensEDireitos = useCallback(() => setBensEDireitosOpening(null), [])
  const bensEDireitosRequest = useMemo<BensEDireitosRequest | null>(
    () =>
      bensEDireitosGroup && workbook
        ? {
            brokerName: bensEDireitosGroup.brokerName,
            portfolioName: bensEDireitosGroup.portfolioName,
            assetName: bensEDireitosGroup.assetName,
            scope: bensEDireitosGroup.scope,
            jurisdiction: workbook.jurisdiction,
            taxYear: workbook.taxYear,
          }
        : null,
    [bensEDireitosGroup, workbook],
  )

  return (
    <section className="tax-page">
      <header className="tax-page__header">
        <h2>Tax</h2>
        <p className="tax-page__description">
          Your sales and investment income for each tax year, for reference when filing. Nothing here needs action.
        </p>
      </header>

      {isLoadingOptions ? (
        <LoadingState />
      ) : optionsError ? (
        <ErrorState message={optionsError} onRetry={retryOptions} />
      ) : jurisdictions.length === 0 ? (
        <EmptyState>
          No classified realised gains or income events yet — once one is recorded, its jurisdiction and tax
          year will appear here.
        </EmptyState>
      ) : (
        <>
          <div className="tax-page__filters">
            <Field label="Jurisdiction">
              <Select value={jurisdiction ?? ''} onChange={(e) => selectJurisdiction(e.target.value)}>
                {jurisdictions.map((j) => (
                  <option key={j} value={j}>
                    {j}
                  </option>
                ))}
              </Select>
            </Field>
            <Field label="Tax year">
              <Select value={taxYear ?? ''} onChange={(e) => selectTaxYear(e.target.value)}>
                {taxYearsForJurisdiction.map((y) => (
                  <option key={y} value={y}>
                    {y}
                  </option>
                ))}
              </Select>
            </Field>
          </div>

          <div className="tax-page__toolbar">
            <Button appearance="primary" icon={<DocumentArrowDownRegular />} disabled={!hasAssets} onClick={exportCsv}>
              Export CSV
            </Button>
            <Button appearance="primary" disabled={!hasAssets} onClick={expandAllAssets}>
              Expand all
            </Button>
            <Button appearance="primary" disabled={!hasAssets} onClick={collapseAllAssets}>
              Collapse all
            </Button>
          </div>

          {isLoadingWorkbook ? (
            <LoadingState />
          ) : workbookError ? (
            <ErrorState message={workbookError} onRetry={retryWorkbook} />
          ) : workbook && workbook.assets.length === 0 ? (
            <EmptyState>
              No classified events for {jurisdiction} {taxYear} yet.
            </EmptyState>
          ) : workbook ? (
            <>
              <h3 id="tax-category-totals-title" className="tax-page__section-title">
                Category totals
              </h3>
              <div className="tax-page__table-scroll">
                <Table aria-labelledby="tax-category-totals-title" className="data-table tax-page__totals-table">
                  <TableHeader>
                    <TableRow>
                      <TableHeaderCell>Category</TableHeaderCell>
                      <AmountHeaderCells />
                    </TableRow>
                  </TableHeader>
                  <TableBody>
                    {workbook.categoryTotals.map((total) => (
                      <CategoryTotalRow key={total.eventCategory} total={total} />
                    ))}
                  </TableBody>
                </Table>
              </div>

              <h3 id="tax-assets-title" className="tax-page__section-title">
                Assets ({workbook.assets.length})
              </h3>
              <div className="tax-page__table-scroll">
                <Table aria-labelledby="tax-assets-title" className="data-table data-table--fit-content">
                  <TableHeader>
                    <TableRow>
                      <ExpandColumnHeader />
                      <TableHeaderCell>Asset</TableHeaderCell>
                      <TableHeaderCell>Broker</TableHeaderCell>
                      <TableHeaderCell>Categories</TableHeaderCell>
                      <AmountHeaderCells />
                      <TableHeaderCell className="data-table__col--numeric">Events</TableHeaderCell>
                      <ActionsColumnHeader />
                    </TableRow>
                  </TableHeader>
                  <TableBody>
                    {workbook.assets.map((group, index) => {
                      const key = assetGroupKey(group)
                      return (
                        <AssetRow
                          key={key}
                          group={group}
                          groupKey={key}
                          panelId={`tax-asset-events-${index}`}
                          isExpanded={expandedAssetKeys.has(key)}
                          onToggle={toggleAsset}
                          onOpenBensEDireitos={workbook.jurisdiction === 'BR' ? setBensEDireitosOpening : undefined}
                        />
                      )
                    })}
                  </TableBody>
                </Table>
              </div>
            </>
          ) : null}
        </>
      )}
      {bensEDireitosOpening && bensEDireitosRequest && (
        <BensEDireitosDialog
          request={bensEDireitosRequest}
          rowLabel={assetLabel(bensEDireitosOpening.group)}
          opener={bensEDireitosOpening.opener}
          onClose={closeBensEDireitos}
        />
      )}
    </section>
  )
}
