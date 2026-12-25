import ColumnFilterChecklist from './ColumnFilterChecklist'

interface ColumnFilterMenuProps {
  columnKey: string
  label: string
  availableValues: string[]
  selectedValues: Set<string> | undefined
  onToggleValue: (columnKey: string, value: string) => void
  onToggleAll: (columnKey: string) => void
  isFiltered: boolean
}

function containsSearch(value: string, searchText: string): boolean {
  return value.toLowerCase().includes(searchText.toLowerCase())
}

export default function ColumnFilterMenu({
  columnKey,
  label,
  availableValues,
  selectedValues,
  onToggleValue,
  onToggleAll,
  isFiltered,
}: ColumnFilterMenuProps) {
  return (
    <ColumnFilterChecklist
      label={label}
      options={availableValues.map((value) => ({ label: value, values: [value] }))}
      selectedValues={selectedValues}
      matchesSearch={containsSearch}
      onSetValues={([value]) => onToggleValue(columnKey, value)}
      onToggleAll={() => onToggleAll(columnKey)}
      isFiltered={isFiltered}
    />
  )
}
