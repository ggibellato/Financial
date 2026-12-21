import { forwardRef, useEffect, useImperativeHandle, useRef, useState } from 'react'
import {
  Accordion,
  AccordionHeader,
  AccordionItem,
  AccordionPanel,
  Button,
  MessageBar,
  MessageBarActions,
  MessageBarBody,
} from '@fluentui/react-components'
import type { AccordionToggleData, AccordionToggleEvent } from '@fluentui/react-components'
import { DismissRegular } from '@fluentui/react-icons'
import ErrorState from '../ErrorState'
import LoadingState from '../LoadingState'
import { useHoldingNavigation } from '../../hooks/useHoldingNavigation'
import { formatN2, formatShortDate, formatShortDateUtc } from '../../utils/formatters'
import type { DataQualityReportDto } from '../../api/types'
import './DataQualityWarningsPanel.css'

export type WarningCategoryId =
  | 'salesExceedPurchases'
  | 'missingPrice'
  | 'missingCostBasis'
  | 'staleValuation'
  | 'unresolvedTaxClassification'

interface WarningRow {
  key: string
  brokerName: string
  portfolioName: string
  assetName: string
  secondary: string
}

interface WarningCategory {
  id: WarningCategoryId
  label: string
  rows: (report: DataQualityReportDto) => WarningRow[]
}

function holdingLocationText(brokerName: string, portfolioName: string): string {
  return `${portfolioName} · ${brokerName}`
}

const CATEGORIES: WarningCategory[] = [
  {
    id: 'salesExceedPurchases',
    label: 'Impossible cash-flow sequence',
    rows: (report) =>
      report.salesExceedPurchases.map((finding, index) => ({
        key: `sales-${index}-${finding.assetName}`,
        brokerName: finding.brokerName,
        portfolioName: finding.portfolioName,
        assetName: finding.assetName,
        secondary: `${holdingLocationText(finding.brokerName, finding.portfolioName)} — sold ${formatN2(
          finding.shortfall,
        )} more than held on ${formatShortDate(finding.offendingSaleDate)} (held ${formatN2(finding.quantityHeld)})`,
      })),
  },
  {
    id: 'missingPrice',
    label: 'Missing price',
    rows: (report) =>
      report.unpricedOpenHoldings.map((finding, index) => ({
        key: `price-${index}-${finding.assetName}`,
        brokerName: finding.brokerName,
        portfolioName: finding.portfolioName,
        assetName: finding.assetName,
        secondary: holdingLocationText(finding.brokerName, finding.portfolioName),
      })),
  },
  {
    id: 'missingCostBasis',
    label: 'Missing cost basis',
    rows: (report) =>
      report.openHoldingsMissingCostBasis.map((finding, index) => ({
        key: `cost-${index}-${finding.assetName}`,
        brokerName: finding.brokerName,
        portfolioName: finding.portfolioName,
        assetName: finding.assetName,
        secondary: holdingLocationText(finding.brokerName, finding.portfolioName),
      })),
  },
  {
    id: 'staleValuation',
    label: 'Stale valuation',
    rows: (report) =>
      report.staleValuations.map((finding, index) => ({
        key: `stale-${index}-${finding.assetName}`,
        brokerName: finding.brokerName,
        portfolioName: finding.portfolioName,
        assetName: finding.assetName,
        secondary: `${holdingLocationText(finding.brokerName, finding.portfolioName)} — ${
          finding.isTrackedByBalance ? 'balance' : 'price'
        } as of ${formatShortDateUtc(finding.priceAsOfDate)}`,
      })),
  },
  {
    id: 'unresolvedTaxClassification',
    label: 'Unresolved tax classification',
    rows: (report) =>
      report.unresolvedTaxClassifications.map((finding, index) => ({
        key: `tax-${index}-${finding.assetName}`,
        brokerName: finding.brokerName,
        portfolioName: finding.portfolioName,
        assetName: finding.assetName,
        secondary: `${holdingLocationText(finding.brokerName, finding.portfolioName)} — unrecognized category, tax year ${finding.taxYear}`,
      })),
  },
]

export interface DataQualityWarningsPanelHandle {
  expandCategory: (categoryId: WarningCategoryId) => void
}

interface DataQualityWarningsPanelProps {
  report: DataQualityReportDto | null
  isLoading: boolean
  error: string | null
  retry: () => void
}

interface PopulatedCategory {
  category: WarningCategory
  rows: WarningRow[]
}

interface CategoryListProps {
  populated: PopulatedCategory[]
  openItems: WarningCategoryId[]
  onOpenChange: (openIds: WarningCategoryId[]) => void
  onSelectRow: (row: WarningRow) => void
}

function CategoryList({ populated, openItems, onOpenChange, onSelectRow }: CategoryListProps) {
  return (
    <Accordion
      multiple
      collapsible
      openItems={openItems}
      onToggle={(_event: AccordionToggleEvent, data: AccordionToggleData<WarningCategoryId>) =>
        onOpenChange(data.openItems)
      }
    >
      {populated.map(({ category, rows }) => (
        <AccordionItem key={category.id} value={category.id}>
          <AccordionHeader as="h4" button={{ id: `warning-category-header-${category.id}` }}>
            {category.label} ({rows.length})
          </AccordionHeader>
          <AccordionPanel>
            <ul className="data-quality-warnings__rows">
              {rows.map((row) => (
                <li key={row.key}>
                  <button
                    type="button"
                    className="data-quality-warnings__row"
                    onClick={() => onSelectRow(row)}
                  >
                    <span className="data-quality-warnings__row-asset">{row.assetName}</span>
                    <span className="data-quality-warnings__row-secondary">{row.secondary}</span>
                  </button>
                </li>
              ))}
            </ul>
          </AccordionPanel>
        </AccordionItem>
      ))}
    </Accordion>
  )
}

const DataQualityWarningsPanel = forwardRef<DataQualityWarningsPanelHandle, DataQualityWarningsPanelProps>(
  function DataQualityWarningsPanel({ report, isLoading, error, retry }, ref) {
    const containerRef = useRef<HTMLDivElement>(null)
    const [openItems, setOpenItems] = useState<WarningCategoryId[]>([])
    const [navigationError, setNavigationError] = useState<string | null>(null)
    const focusCategoryRef = useRef<WarningCategoryId | null>(null)
    const [focusToken, setFocusToken] = useState(0)
    const { navigateToHolding } = useHoldingNavigation()

    useImperativeHandle(ref, () => ({
      expandCategory: (categoryId) => {
        setOpenItems((current) => (current.includes(categoryId) ? current : [...current, categoryId]))
        containerRef.current?.scrollIntoView({ behavior: 'smooth', block: 'start' })
        focusCategoryRef.current = categoryId
        setFocusToken((token) => token + 1)
      },
    }))

    // The accordion header a cross-panel link opens isn't in the DOM yet when expandCategory runs -
    // move focus once its own render lands, not scroll alone, so keyboard/screen-reader users get
    // the same "you're here now" signal a sighted mouse user gets from the scroll.
    useEffect(() => {
      if (focusToken === 0) return
      containerRef.current?.querySelector<HTMLElement>(`#warning-category-header-${focusCategoryRef.current}`)?.focus()
    }, [focusToken, openItems])

    const handleSelectRow = (row: WarningRow) => {
      void navigateToHolding(row.brokerName, row.portfolioName, row.assetName).then((navigated) => {
        setNavigationError(
          navigated
            ? null
            : `Unable to locate ${row.assetName} — it may have moved or been archived since this report was generated.`,
        )
      })
    }

    if (isLoading) {
      return <LoadingState />
    }

    if (error) {
      return <ErrorState message={error} onRetry={retry} />
    }

    if (!report) {
      return null
    }

    const populated = CATEGORIES.map((category) => ({ category, rows: category.rows(report) })).filter(
      ({ rows }) => rows.length > 0,
    )

    return (
      <div className="data-quality-warnings" ref={containerRef}>
        {navigationError && (
          <MessageBar intent="warning" role="alert">
            <MessageBarBody>{navigationError}</MessageBarBody>
            <MessageBarActions
              containerAction={
                <Button
                  appearance="transparent"
                  icon={<DismissRegular />}
                  aria-label="Dismiss"
                  onClick={() => setNavigationError(null)}
                />
              }
            />
          </MessageBar>
        )}

        {populated.length === 0 ? (
          <MessageBar intent="success">
            <MessageBarBody>No data-quality issues detected</MessageBarBody>
          </MessageBar>
        ) : (
          <CategoryList
            populated={populated}
            openItems={openItems}
            onOpenChange={setOpenItems}
            onSelectRow={handleSelectRow}
          />
        )}
      </div>
    )
  },
)

export default DataQualityWarningsPanel
