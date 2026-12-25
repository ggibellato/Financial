import { SUMMARY_LOAD_ERROR, useAccountsSummary } from '../hooks/useAccountsSummary'
import CategoryTotalsGrid from './CategoryTotalsGrid'
import ErrorState from './ErrorState'
import IncomingGrid from './IncomingGrid'
import LoadingState from './LoadingState'
import MonthResultPanel from './MonthResultPanel'
import SummarySection from './SummarySection'

interface AccountsSummaryTabProps {
  year: number
  month: number
  expandedCategoryIds: ReadonlySet<string>
  onToggleCategory: (categoryId: string) => void
}

export default function AccountsSummaryTab({ year, month, expandedCategoryIds, onToggleCategory }: AccountsSummaryTabProps) {
  const summary = useAccountsSummary(year, month)

  if (summary.isLoading) return <LoadingState />
  if (summary.error) return <ErrorState message={SUMMARY_LOAD_ERROR} onRetry={summary.retry} />

  return (
    <div className="monthly-page__summary-groups">
      <div className="monthly-page__grids-row">
        <SummarySection heading="Category totals">
          <CategoryTotalsGrid
            categoryTotals={summary.categoryTotals}
            categoryTotalsSum={summary.categoryTotalsSum}
            expandedIds={expandedCategoryIds}
            onToggleExpanded={onToggleCategory}
          />
        </SummarySection>
        <SummarySection heading="Income by source">
          <IncomingGrid incomeTotals={summary.incomeTotals} totalIncoming={summary.totalIncoming} />
          <MonthResultPanel totalIncoming={summary.totalIncoming} categoryTotalsSum={summary.categoryTotalsSum} result={summary.result} />
        </SummarySection>
      </div>
    </div>
  )
}
