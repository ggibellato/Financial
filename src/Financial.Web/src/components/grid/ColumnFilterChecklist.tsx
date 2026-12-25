import { useState } from 'react'
import { Checkbox, SearchBox, Tooltip } from '@fluentui/react-components'
import ColumnFilterPopover from './ColumnFilterPopover'

const SEARCH_BOX_THRESHOLD = 10
const NO_MATCH = 'No matches'

export interface ColumnFilterOption {
  label: string
  values: string[]
}

interface ColumnFilterChecklistProps {
  label: string
  options: ColumnFilterOption[]
  selectedValues: Set<string> | undefined
  matchesSearch: (optionLabel: string, searchText: string) => boolean
  onSetValues: (values: string[], isSelected: boolean) => void
  onToggleAll: () => void
  isFiltered: boolean
}

export default function ColumnFilterChecklist({
  label,
  options,
  selectedValues,
  matchesSearch,
  onSetValues,
  onToggleAll,
  isFiltered,
}: ColumnFilterChecklistProps) {
  const [searchText, setSearchText] = useState('')

  const isSelected = (value: string) => selectedValues === undefined || selectedValues.has(value)
  const checkedState = ({ values }: ColumnFilterOption) => values.every(isSelected) || (values.some(isSelected) && 'mixed')
  const allCheckedState = !isFiltered || (options.some((option) => checkedState(option) !== false) && 'mixed')
  const visibleOptions = options.filter((option) => matchesSearch(option.label, searchText))

  return (
    <ColumnFilterPopover label={label} isFiltered={isFiltered}>
      {options.length > SEARCH_BOX_THRESHOLD && (
        <SearchBox
          className="column-filter-menu__search"
          placeholder={`Search ${label}`}
          value={searchText}
          onChange={(_, data) => setSearchText(data.value)}
        />
      )}
      <div className="column-filter-menu__list">
        <Checkbox label="(All)" checked={allCheckedState} onChange={onToggleAll} />
        {visibleOptions.map((option) => {
          const checked = checkedState(option)
          return (
            <Tooltip key={option.label} content={option.label} relationship="inaccessible" positioning="after" withArrow>
              <div className="column-filter-menu__option">
                <Checkbox
                  label={{ children: option.label, className: 'truncated-text' }}
                  checked={checked}
                  onChange={() => onSetValues(option.values, checked !== true)}
                />
              </div>
            </Tooltip>
          )
        })}
        {searchText && visibleOptions.length === 0 && <span role="status">{NO_MATCH}</span>}
      </div>
    </ColumnFilterPopover>
  )
}
