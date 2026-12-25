import { useId, useRef, type MouseEvent } from 'react'
import {
  Button,
  Link,
  makeStyles,
  mergeClasses,
  MessageBar,
  MessageBarActions,
  MessageBarBody,
  Skeleton,
  SkeletonItem,
  Text,
  tokens,
} from '@fluentui/react-components'
import { useHref } from 'react-router-dom'
import type { CardBreakdownDto, CardBreakdownLineDto } from '../api/types'
import { BREAKDOWN_LOAD_ERROR, breakdownDate, breakdownStatementName, type CardBreakdownResource } from '../hooks/useCardBreakdown'
import { formatCurrency, formatDayMonthYearUtc, formatLongMonthYear } from '../utils/formatters'
import { chargePath, statementPath, transactionsPath } from './accountActions'
import CardWarningBars from './CardWarningBars'
import ErrorState from './ErrorState'

const HEADING_ID = 'card-breakdown-title'
const STALE_BREAKDOWN_MESSAGE = 'Couldn’t refresh these figures, so they may be out of date.'
const DOES_NOT_ADD_UP_MESSAGE = "These figures don't add up — please report this"

const useStyles = makeStyles({
  section: {
    flexShrink: 0,
    maxWidth: '800px',
  },
  panel: {
    display: 'flex',
    flexDirection: 'column',
    gap: tokens.spacingVerticalS,
    padding: `${tokens.spacingVerticalM} ${tokens.spacingHorizontalL}`,
    border: `${tokens.strokeWidthThin} solid ${tokens.colorNeutralStroke2}`,
    borderRadius: tokens.borderRadiusMedium,
  },
  heading: {
    margin: 0,
  },
  lines: {
    display: 'flex',
    flexDirection: 'column',
    gap: tokens.spacingVerticalXS,
    margin: 0,
    padding: 0,
    listStyleType: 'none',
    '@media (max-width: 599px)': {
      gap: tokens.spacingVerticalS,
    },
  },
  line: {
    display: 'flex',
    alignItems: 'baseline',
    justifyContent: 'space-between',
    columnGap: tokens.spacingHorizontalL,
    '@media (max-width: 599px)': {
      flexDirection: 'column',
      alignItems: 'stretch',
    },
  },
  total: {
    paddingTop: tokens.spacingVerticalS,
    borderTop: `${tokens.strokeWidthThin} solid ${tokens.colorNeutralStroke2}`,
  },
  label: {
    display: 'flex',
    flexWrap: 'wrap',
    alignItems: 'baseline',
    columnGap: tokens.spacingHorizontalS,
    minWidth: 0,
    overflowWrap: 'anywhere',
    '@media (max-width: 599px)': {
      flexDirection: 'column',
    },
  },
  details: {
    color: tokens.colorNeutralForeground2,
  },
  amount: {
    flexShrink: 0,
    textAlign: 'right',
    fontVariantNumeric: 'tabular-nums',
  },
})

function daysLeftText(daysLeft: number): string {
  if (daysLeft === 0) return 'ends today'
  const days = Math.abs(daysLeft)
  const count = `${days} day${days === 1 ? '' : 's'}`
  return daysLeft > 0 ? `${count} left` : `ended ${count} ago`
}

function offerDetails({ offerEndDate, daysLeft, purchaseDate }: CardBreakdownLineDto): string {
  return [
    offerEndDate && `0% until ${formatDayMonthYearUtc(offerEndDate)}`,
    daysLeft != null && daysLeftText(daysLeft),
    purchaseDate && `bought ${formatDayMonthYearUtc(purchaseDate)}`,
  ]
    .filter(Boolean)
    .join(' · ')
}

function lineText(line: CardBreakdownLineDto): { label: string; details?: string } {
  switch (line.kind) {
    case 'Statement':
      return {
        label: line.year != null && line.month != null ? breakdownStatementName(line.year, line.month) : 'Statement',
        details: line.dueDate ? `due ${breakdownDate(line.dueDate)}` : undefined,
      }
    case 'Offer':
      return { label: line.description ?? '0% offer', details: offerDetails(line) }
    case 'NewPurchases':
      return { label: 'Not yet on a statement' }
    case 'EarlierStatements':
      return { label: 'Earlier statements' }
    case 'Credit':
      return { label: 'Card credit' }
    default:
      return { label: 'Other' }
  }
}

interface LineLink {
  path: string
  destination: string
}

function lineLink({ kind, year, month, expenseId, purchaseDate }: CardBreakdownLineDto, accountId: string): LineLink | null {
  if (year == null || month == null) return null
  const transactions = `${formatLongMonthYear(year, month)} transactions`
  switch (kind) {
    case 'Statement':
      return { path: statementPath({ accountId, year, month }), destination: 'show it in the Statements tab' }
    case 'Offer': {
      const charge = purchaseDate ? `${formatDayMonthYearUtc(purchaseDate)} charge` : 'charge'
      return expenseId ? { path: chargePath(accountId, year, month, expenseId), destination: `show the ${charge} in the ${transactions}` } : null
    }
    case 'NewPurchases':
      return { path: transactionsPath(accountId, year, month), destination: `show the ${transactions}` }
    default:
      return null
  }
}

interface BreakdownLineLinkProps extends LineLink {
  label: string
  onFollowLink: (path: string) => void
}

function BreakdownLineLink({ path, destination, label, onFollowLink }: BreakdownLineLinkProps) {
  const href = useHref(path)
  const follow = (event: MouseEvent) => {
    const opensElsewhere = event.ctrlKey || event.metaKey || event.shiftKey || event.altKey
    if (opensElsewhere) return
    event.preventDefault()
    onFollowLink(path)
  }
  return (
    <Link inline href={href} aria-label={`${label}, ${destination}`} onClick={follow}>
      {label}
    </Link>
  )
}

function toPayLabel({ dueDate, year, month }: NonNullable<CardBreakdownDto['toPay']>): string {
  return dueDate ? `To pay by ${breakdownDate(dueDate)}` : `To pay on the ${breakdownStatementName(year, month)}`
}

function owesNothing({ addsUp, toPay, lines }: CardBreakdownDto): boolean {
  return addsUp && !toPay && lines.every((line) => line.kind === 'Credit')
}

interface BreakdownLinks {
  accountId: string
  onFollowLink: (path: string) => void
}

function BreakdownFigures({ breakdown, accountId, onFollowLink }: BreakdownLinks & { breakdown: CardBreakdownDto }) {
  const styles = useStyles()
  const totalLabelId = useId()
  const { toPay, lines, totalOwed, addsUp, currency } = breakdown
  const money = (amount: number) => formatCurrency(amount, currency)
  const isNothingOwed = owesNothing(breakdown)

  return (
    <>
      {toPay && (
        <Text size={400}>
          {toPayLabel(toPay)}: <strong>{money(toPay.amount)}</strong>
          {toPay.minimumPayment > 0 && ` (minimum ${money(toPay.minimumPayment)})`}
        </Text>
      )}
      {isNothingOwed && <Text>Nothing owed on this card.</Text>}
      {lines.length > 0 && (
        <ul className={styles.lines} aria-labelledby={HEADING_ID}>
          {lines.map((line, index) => {
            const { label, details } = lineText(line)
            const link = lineLink(line, accountId)
            return (
              <li key={line.expenseId ?? `${line.kind}-${index}`} className={styles.line}>
                <span className={styles.label}>
                  {link ? <BreakdownLineLink {...link} label={label} onFollowLink={onFollowLink} /> : <Text>{label}</Text>}
                  {details && <Text className={styles.details}>{details}</Text>}
                </span>
                <Text className={styles.amount}>{money(line.amount)}</Text>
              </li>
            )
          })}
        </ul>
      )}
      {!addsUp && (
        <MessageBar role="alert" intent="error" layout="multiline">
          <MessageBarBody>{DOES_NOT_ADD_UP_MESSAGE}</MessageBarBody>
        </MessageBar>
      )}
      {addsUp && !isNothingOwed && (
        <div role="group" aria-labelledby={totalLabelId} className={mergeClasses(styles.line, styles.total)}>
          <Text id={totalLabelId} weight="semibold">Total owed</Text>
          <Text weight="semibold" className={styles.amount}>
            {totalOwed < 0 ? `Credit ${money(-totalOwed)}` : money(totalOwed)}
          </Text>
        </div>
      )}
    </>
  )
}

interface CardBreakdownPanelProps extends BreakdownLinks {
  resource: CardBreakdownResource
}

export default function CardBreakdownPanel({ resource, accountId, onFollowLink }: CardBreakdownPanelProps) {
  const styles = useStyles()
  const headingRef = useRef<HTMLHeadingElement | null>(null)
  const { breakdown, isLoading, isRetrying, error, retry } = resource

  const retryKeepingFocus = () => {
    headingRef.current?.focus()
    retry()
  }

  return (
    <section aria-labelledby={HEADING_ID} className={styles.section}>
      <CardWarningBars warnings={breakdown?.warnings ?? []} currency={breakdown?.currency ?? 'GBP'} />
      <div className={styles.panel}>
        <Text as="h2" id={HEADING_ID} ref={headingRef} tabIndex={-1} size={400} weight="semibold" className={styles.heading}>
          What you owe today
        </Text>
        {isLoading && (
          <Skeleton aria-label="Loading what you owe today" className={styles.lines}>
            <SkeletonItem />
            <SkeletonItem />
            <SkeletonItem />
          </Skeleton>
        )}
        {error && !breakdown && <ErrorState message={BREAKDOWN_LOAD_ERROR} onRetry={retryKeepingFocus} />}
        {(error || isRetrying) && breakdown && (
          <MessageBar role="alert" intent="error" layout="multiline">
            <MessageBarBody>{STALE_BREAKDOWN_MESSAGE}</MessageBarBody>
            <MessageBarActions>
              <Button appearance="primary" aria-label={isRetrying ? undefined : 'Try again to load what you owe today'} disabled={isRetrying} onClick={retryKeepingFocus}>
                {isRetrying ? 'Trying again…' : 'Try again'}
              </Button>
            </MessageBarActions>
          </MessageBar>
        )}
        {breakdown && <BreakdownFigures breakdown={breakdown} accountId={accountId} onFollowLink={onFollowLink} />}
      </div>
    </section>
  )
}
