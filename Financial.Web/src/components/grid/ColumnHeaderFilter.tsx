import type { UseColumnFiltersResult } from '../../hooks/useColumnFilters'
import { categoryFilterOptions } from '../../utils/categoryFilterOptions'
import { matchesCategoryQuery } from '../../utils/categoryTree'
import ColumnFilterChecklist from './ColumnFilterChecklist'
import ColumnFilterMenu from './ColumnFilterMenu'
import TextFilterMenu from './TextFilterMenu'

export type ColumnFilterKind = 'values' | 'categories' | 'text'

interface ColumnHeaderFilterProps<T> {
  columnKey: string
  label: string
  kind: ColumnFilterKind | undefined
  filters: UseColumnFiltersResult<T>
}

export default function ColumnHeaderFilter<T>({ columnKey, label, kind, filters }: ColumnHeaderFilterProps<T>) {
  if (kind === 'text') {
    return (
      <TextFilterMenu
        columnKey={columnKey}
        label={label}
        text={filters.searchText(columnKey)}
        onTextChange={filters.setSearchText}
        isFiltered={filters.isColumnFiltered(columnKey)}
      />
    )
  }
  if (kind === 'values') {
    return (
      <ColumnFilterMenu
        columnKey={columnKey}
        label={label}
        availableValues={filters.availableValues[columnKey]}
        selectedValues={filters.selectedValues[columnKey]}
        onToggleValue={filters.toggleValue}
        onToggleAll={filters.toggleAll}
        isFiltered={filters.isColumnFiltered(columnKey)}
      />
    )
  }
  if (kind === 'categories') {
    return (
      <ColumnFilterChecklist
        label={label}
        options={categoryFilterOptions(filters.availableValues[columnKey])}
        selectedValues={filters.selectedValues[columnKey]}
        matchesSearch={matchesCategoryQuery}
        onSetValues={(values, isSelected) => filters.setValues(columnKey, values, isSelected)}
        onToggleAll={() => filters.toggleAll(columnKey)}
        isFiltered={filters.isColumnFiltered(columnKey)}
      />
    )
  }
  return null
}
