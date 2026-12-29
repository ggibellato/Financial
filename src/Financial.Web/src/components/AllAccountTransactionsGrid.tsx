import { useEffect, useEffectEvent, useRef } from 'react'
import { Spinner, Text, makeStyles } from '@fluentui/react-components'
import type { AllAccountTransactions } from '../hooks/useAllAccountTransactions'
import { NO_FILTER_MATCH_MESSAGE } from '../hooks/useColumnFilters'
import { useFocusReloadedContent } from '../hooks/useFocusReloadedContent'
import { DATE_DESC_SORT } from '../hooks/useSortableRows'
import { AccountTransactionsTable, type TransactionColumnsAndActions } from './AccountTransactionsGrid'
import ErrorState from './ErrorState'

const LOAD_AHEAD_DISTANCE = '600px'
const ANY_SIDEWAYS_POSITION = '0px 10000px'

const useStyles = makeStyles({
  region: { display: 'contents' },
  loadAhead: { position: 'absolute', bottom: 0, left: 0, right: 0, height: LOAD_AHEAD_DISTANCE, maxHeight: '100vh', pointerEvents: 'none' },
})

function scrollingGridOf(marker: HTMLElement): Element | null {
  const grid = marker.closest('.account-screen__grid-scroll')
  return grid && getComputedStyle(grid).overflowY === 'auto' ? grid : null
}

function LoadAheadMarker({ onReached }: { onReached: () => void }) {
  const styles = useStyles()
  const markerRef = useRef<HTMLDivElement>(null)
  const reached = useEffectEvent(onReached)

  useEffect(() => {
    const marker = markerRef.current
    if (!marker) return
    const observer = new IntersectionObserver(
      (entries) => {
        if (!entries.some((entry) => entry.isIntersecting)) return
        observer.disconnect()
        reached()
      },
      { root: scrollingGridOf(marker), rootMargin: ANY_SIDEWAYS_POSITION },
    )
    observer.observe(marker)
    return () => observer.disconnect()
  }, [])

  return <div ref={markerRef} className={styles.loadAhead} aria-hidden="true" data-testid="load-ahead-marker" />
}

type AllAccountTransactionsGridProps = TransactionColumnsAndActions & { allTransactions: AllAccountTransactions; emptyMessage: string }

export default function AllAccountTransactionsGrid({ allTransactions, emptyMessage, ...table }: AllAccountTransactionsGridProps) {
  const { rows, filters, hasMore, isLoading, isLoadingMore, isRefreshing, error, loadMoreError, loadMore, retry } = allTransactions
  const styles = useStyles()
  const regionRef = useRef<HTMLDivElement>(null)
  useFocusReloadedContent(regionRef, isLoading || isRefreshing)

  const retryLoadMore = () => {
    const lastRowControls = regionRef.current?.querySelectorAll<HTMLElement>('tbody tr:last-child button:not(:disabled)')
    const lastControl = Array.from(lastRowControls ?? []).at(-1) ?? regionRef.current?.querySelector('table')
    lastControl?.focus({ preventScroll: true })
    loadMore()
  }

  return (
    <div ref={regionRef} className={styles.region}>
      {error && <ErrorState message={error} onRetry={retry} />}
      <AccountTransactionsTable
        {...table}
        label="All transactions"
        rows={rows}
        emptyMessage={error ? null : filters.filterSummary.isFiltered ? NO_FILTER_MATCH_MESSAGE : emptyMessage}
        filters={filters}
        sortState={DATE_DESC_SORT}
        isLoading={isLoading}
      >
        <div className="account-screen__grid-end">
          {hasMore && !isLoadingMore && !isRefreshing && !error && !loadMoreError && <LoadAheadMarker key={rows.length} onReached={loadMore} />}
          {loadMoreError && <ErrorState message={loadMoreError} onRetry={retryLoadMore} />}
          <div role="status">
            {isLoadingMore && <Spinner size="tiny" labelPosition="after" label="Loading more transactions…" />}
            {!hasMore && rows.length > 0 && <Text>No more transactions</Text>}
          </div>
        </div>
      </AccountTransactionsTable>
    </div>
  )
}
