import { makeStyles, MessageBar, MessageBarBody, tokens } from '@fluentui/react-components'
import type { CardWarningDto } from '../api/types'
import { breakdownDate, breakdownStatementName } from '../hooks/useCardBreakdown'
import { formatCurrency, formatDayMonthYearUtc } from '../utils/formatters'

interface WarningLook {
  intent: 'error' | 'warning'
  text: (warning: CardWarningDto, amount: string) => string
}

const useStyles = makeStyles({
  bars: {
    display: 'flex',
    flexDirection: 'column',
    gap: tokens.spacingVerticalS,
    ':not(:empty)': {
      marginBottom: tokens.spacingVerticalM,
    },
  },
})

function overdueText({ date, minimumMissed, hasOpenOffer }: CardWarningDto, amount: string): string {
  const dueDate = breakdownDate(date)
  if (!minimumMissed) return `${amount} wasn't paid by ${dueDate}, so interest may be charged on it. Pay ${amount} now.`
  const risk = hasOpenOffer ? 'cancel your 0% offers and charge a late fee' : 'charge a late fee'
  return `Minimum not paid by ${dueDate}: the provider can ${risk}. Pay ${amount} now.`
}

function dueSoonText({ date, year, month }: CardWarningDto, amount: string): string {
  const statement = year != null && month != null ? ` for the ${breakdownStatementName(year, month)}` : ''
  return `${amount} is due by ${breakdownDate(date)}${statement}.`
}

const WARNING_LOOKS: Partial<Record<string, WarningLook>> = {
  Overdue: { intent: 'error', text: overdueText },
  MinimumAtRisk: {
    intent: 'error',
    text: ({ date }, amount) => `Pay at least ${amount} by ${breakdownDate(date)} to keep your 0% offers.`,
  },
  EndedUnpaid: {
    intent: 'error',
    text: ({ date, description }, amount) =>
      `Ended unpaid: the 0% offer on ${description} ended on ${formatDayMonthYearUtc(date)} with ${amount} owed. Interest may now be charged.`,
  },
  DueSoon: { intent: 'warning', text: dueSoonText },
  EndingSoon: {
    intent: 'warning',
    text: ({ date, description }, amount) =>
      `Ending soon: the 0% offer on ${description} ends on ${formatDayMonthYearUtc(date)} with ${amount} owed.`,
  },
}

interface CardWarningBarsProps {
  warnings: CardWarningDto[]
  currency: string
}

export default function CardWarningBars({ warnings, currency }: CardWarningBarsProps) {
  const styles = useStyles()
  return (
    <div role="status" className={styles.bars}>
      {warnings.map((warning, index) => {
        const look = WARNING_LOOKS[warning.kind]
        return (
          look && (
            <MessageBar key={`${warning.kind}-${index}`} intent={look.intent} layout="multiline">
              <MessageBarBody>{look.text(warning, formatCurrency(warning.amount, currency))}</MessageBarBody>
            </MessageBar>
          )
        )
      })}
    </div>
  )
}
