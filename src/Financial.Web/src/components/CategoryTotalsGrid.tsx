import { useMemo } from 'react'
import type { CategoryTotalDto } from '../api/types'
import {
  breakdownAmount,
  breakdownKey,
  breakdownName,
  breakdownPath,
  rowsBelow,
  topLevelRows,
  type CategoryBreakdownRow,
} from '../utils/categoryBreakdown'
import { formatN2 } from '../utils/formatters'
import CategoryNameCell from './CategoryNameCell'
import TotalsGrid from './TotalsGrid'
import ColumnFilterMenu from './grid/ColumnFilterMenu'
import { useColumnFilters } from '../hooks/useColumnFilters'

interface CategoryTotalsGridProps {
  categoryTotals: CategoryTotalDto[]
  categoryTotalsSum: number
  expandedIds: ReadonlySet<string>
  onToggleExpanded: (categoryId: string) => void
}

const FILTER_ACCESSORS = { category: breakdownName }
const hasDirect = (total: CategoryTotalDto) => total.directValue !== 0

export default function CategoryTotalsGrid({ categoryTotals, categoryTotalsSum, expandedIds, onToggleExpanded }: CategoryTotalsGridProps) {
  const rows = useMemo(() => topLevelRows(categoryTotals), [categoryTotals])
  const { filteredRows, availableValues, selectedValues, toggleValue, toggleAll, isColumnFiltered, filterSummary } =
    useColumnFilters(rows, FILTER_ACCESSORS)
  const reservesArrow = rows.some((row) => row.canExpand)

  return (
    <TotalsGrid
      label="Category totals"
      totalsLabel="Totals for categories"
      columns={[
        {
          key: 'category',
          header: 'Category',
          render: (row: CategoryBreakdownRow<CategoryTotalDto>) => (
            <CategoryNameCell
              name={breakdownName(row)}
              path={breakdownPath(row)}
              depth={row.depth}
              isExpanded={row.canExpand ? expandedIds.has(row.source.categoryId) : undefined}
              onToggle={() => onToggleExpanded(row.source.categoryId)}
              reservesArrow={reservesArrow}
            />
          ),
          sortAccessor: breakdownName,
          filterSlot: (
            <ColumnFilterMenu
              columnKey="category"
              label="Category"
              availableValues={availableValues.category}
              selectedValues={selectedValues.category}
              onToggleValue={toggleValue}
              onToggleAll={toggleAll}
              isFiltered={isColumnFiltered('category')}
            />
          ),
        },
        {
          key: 'total',
          header: 'Total',
          numeric: true,
          render: (row: CategoryBreakdownRow<CategoryTotalDto>) => formatN2(breakdownAmount(row)),
          sortAccessor: breakdownAmount,
        },
      ]}
      rows={filteredRows}
      rowsBelow={(row) => rowsBelow(categoryTotals, row, expandedIds, hasDirect)}
      filter={{ ...filterSummary, itemsNoun: 'categories' }}
      rowKey={breakdownKey}
      rowLabel={breakdownPath}
      emptyMessage="No expenses recorded for this month."
      footerItems={[{ label: 'Total', value: formatN2(categoryTotalsSum) }]}
    />
  )
}
