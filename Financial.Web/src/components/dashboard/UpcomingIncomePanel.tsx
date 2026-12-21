import { useState } from 'react'
import { Table, TableBody, TableHeader, TableHeaderCell, TableRow } from '@fluentui/react-components'
import DataTableCell from '../grid/DataTableCell'
import ErrorState from '../ErrorState'
import FilterTabList from '../FilterTabList'
import LoadingState from '../LoadingState'
import { formatN2, formatShortDate } from '../../utils/formatters'
import {
  DEFAULT_UPCOMING_INCOME_WINDOW,
  UPCOMING_INCOME_WINDOW_OPTIONS,
  isWithinUpcomingIncomeWindow,
} from '../../utils/upcomingIncomeWindow'
import type { UpcomingIncomeWindowDays } from '../../utils/upcomingIncomeWindow'
import type { UpcomingIncomeDto } from '../../api/types'
import './UpcomingIncomePanel.css'
import TruncatedText from '../TruncatedText'

interface UpcomingIncomePanelProps {
  entries: UpcomingIncomeDto[] | null
  isLoading: boolean
  error: string | null
  retry: () => void
}

export default function UpcomingIncomePanel({ entries, isLoading, error, retry }: UpcomingIncomePanelProps) {
  const [windowDays, setWindowDays] = useState<UpcomingIncomeWindowDays>(DEFAULT_UPCOMING_INCOME_WINDOW)

  if (isLoading) {
    return <LoadingState />
  }

  if (error) {
    return <ErrorState message={error} onRetry={retry} />
  }

  if (!entries) {
    return null
  }

  const visibleEntries = entries.filter((entry) => isWithinUpcomingIncomeWindow(entry.projectedNextDate, windowDays))

  return (
    <div className="upcoming-income">
      <FilterTabList
        label="Window"
        options={UPCOMING_INCOME_WINDOW_OPTIONS}
        selected={windowDays}
        onSelect={setWindowDays}
      />

      {visibleEntries.length === 0 ? (
        <p className="upcoming-income__empty">No upcoming payments detected in the next {windowDays} days</p>
      ) : (
        <div className="upcoming-income__table-wrapper" role="region" aria-label="Upcoming income payments" tabIndex={0}>
          <Table className="data-table upcoming-income__table" aria-label="Upcoming income">
            <TableHeader>
              <TableRow>
                <TableHeaderCell className="upcoming-income__asset-header">Asset</TableHeaderCell>
                <TableHeaderCell>Broker</TableHeaderCell>
                <TableHeaderCell>Projected date</TableHeaderCell>
                <TableHeaderCell className="data-table__col--numeric">Projected amount</TableHeaderCell>
              </TableRow>
            </TableHeader>
            <TableBody>
              {visibleEntries.map((entry) => (
                <TableRow key={`${entry.brokerName}-${entry.assetName}-${entry.projectedNextDate}`}>
                  <DataTableCell label="Asset" className="upcoming-income__asset"><TruncatedText text={entry.assetName} /></DataTableCell>
                  <DataTableCell label="Broker"><TruncatedText text={entry.brokerName} /></DataTableCell>
                  <DataTableCell label="Projected date">{formatShortDate(entry.projectedNextDate)}</DataTableCell>
                  <DataTableCell label="Projected amount" className="data-table__col--numeric">
                    {formatN2(entry.projectedAmount)}
                  </DataTableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </div>
      )}
    </div>
  )
}
