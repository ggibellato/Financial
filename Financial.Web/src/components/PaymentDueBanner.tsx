import { Badge, Button, Text, makeStyles, tokens, type BadgeProps } from '@fluentui/react-components'
import { AlertFilled, CalendarRegular, ClockRegular, DismissRegular } from '@fluentui/react-icons'
import { usePaymentsDue } from '../hooks/usePaymentsDue'
import { formatAmount, formatDayMonthUtc, formatShortDateUtc } from '../utils/formatters'
import type { PaymentDueDto } from '../api/types'

const OFFER_TYPE = 'CreditCardOffer'
const TITLE_ID = 'payment-due-banner-title'

type UrgencyTier = 'urgent' | 'soon' | 'upcoming'

const TIER_BY_DAYS_REMAINING: Record<UrgencyTier, { color: BadgeProps['color']; icon: React.ReactElement; word: string }> = {
  urgent: { color: 'danger', icon: <AlertFilled />, word: 'urgent' },
  soon: { color: 'warning', icon: <ClockRegular />, word: 'soon' },
  upcoming: { color: 'informative', icon: <CalendarRegular />, word: 'upcoming' },
}

function urgencyTier(daysRemaining: number): UrgencyTier {
  if (daysRemaining <= 0) return 'urgent'
  if (daysRemaining <= 2) return 'soon'
  return 'upcoming'
}

function badgeText({ type, dueDate, daysRemaining }: PaymentDueDto): string {
  if (type === OFFER_TYPE) return `0% offer ${daysRemaining < 0 ? 'ended' : 'ends'} ${formatDayMonthUtc(dueDate)}`
  if (daysRemaining < 0) return `Overdue since ${formatDayMonthUtc(dueDate)}`
  if (daysRemaining === 0) return 'Due today'
  if (daysRemaining === 1) return 'Due in 1 day'
  return `Due in ${daysRemaining} days`
}

function typeLabel(type: string): string {
  return type === 'CreditCard' || type === OFFER_TYPE ? 'Credit card' : type
}

function offersEndingSoonText(count: number): string {
  return count === 1 ? '1 offer ends within 30 days' : `${count} offers end within 30 days`
}

const useStyles = makeStyles({
  banner: {
    position: 'fixed',
    bottom: 0,
    left: '50%',
    transform: 'translateX(-50%)',
    width: '50%',
    maxHeight: '50dvh',
    boxSizing: 'border-box',
    zIndex: 1000,
    display: 'flex',
    flexDirection: 'column',
    gap: tokens.spacingVerticalS,
    padding: tokens.spacingVerticalM,
    backgroundColor: tokens.colorNeutralBackground1,
    border: `${tokens.strokeWidthThin} solid ${tokens.colorNeutralStroke1}`,
    borderBottom: 'none',
    borderTopLeftRadius: tokens.borderRadiusMedium,
    borderTopRightRadius: tokens.borderRadiusMedium,
    boxShadow: tokens.shadow16,
    '@media (max-width: 599px)': {
      width: '100%',
    },
  },
  header: {
    display: 'flex',
    alignItems: 'center',
    justifyContent: 'space-between',
    flexShrink: 0,
  },
  scrollArea: {
    minHeight: 0,
    overflowY: 'auto',
    ':focus-visible': {
      outline: `${tokens.strokeWidthThick} solid ${tokens.colorStrokeFocus2}`,
      outlineOffset: '1px',
    },
  },
  list: {
    display: 'flex',
    flexDirection: 'column',
    gap: tokens.spacingVerticalS,
    margin: 0,
    padding: 0,
    listStyleType: 'none',
  },
  item: {
    display: 'flex',
    alignItems: 'center',
    columnGap: tokens.spacingHorizontalS,
    rowGap: tokens.spacingVerticalXXS,
    flexWrap: 'wrap',
  },
  amount: {
    fontVariantNumeric: 'tabular-nums',
  },
})

function PaymentRow({ payment }: { payment: PaymentDueDto }) {
  const styles = useStyles()
  const tier = urgencyTier(payment.daysRemaining)
  const { color, icon, word } = TIER_BY_DAYS_REMAINING[tier]
  const text = badgeText(payment)

  return (
    <li className={styles.item}>
      <Badge appearance="filled" color={color} icon={icon} aria-label={`${text} – ${word}`}>
        {text}
      </Badge>
      <Text>{typeLabel(payment.type)}</Text>
      <Text weight="semibold">{payment.name}</Text>
      {payment.offerDescription && <Text>{payment.offerDescription}</Text>}
      <Text>{formatShortDateUtc(payment.dueDate)}</Text>
      {payment.amount != null && (
        <Text weight="semibold" className={styles.amount}>
          {formatAmount(payment.amount, payment.currency)}
        </Text>
      )}
      {payment.offersEndingSoon > 0 && <Text>{offersEndingSoonText(payment.offersEndingSoon)}</Text>}
    </li>
  )
}

export default function PaymentDueBanner() {
  const styles = useStyles()
  const { payments, dismiss, activityHandlers } = usePaymentsDue()

  if (!payments || payments.length === 0) return null

  return (
    <div className={styles.banner} role="alert" {...activityHandlers}>
      <div className={styles.header}>
        <Text id={TITLE_ID} weight="semibold" size={400}>
          Payments due
        </Text>
        <Button
          appearance="subtle"
          size="small"
          icon={<DismissRegular />}
          onClick={dismiss}
          aria-label="Dismiss payments due"
        />
      </div>
      <div className={styles.scrollArea} role="region" aria-labelledby={TITLE_ID} tabIndex={0}>
        <ul className={styles.list}>
          {payments.map((payment, index) => (
            <PaymentRow key={`${payment.type}-${payment.name}-${index}`} payment={payment} />
          ))}
        </ul>
      </div>
    </div>
  )
}
