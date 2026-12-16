import { Badge, makeStyles, mergeClasses, tokens } from '@fluentui/react-components'
import type { AccountTransactionDto } from '../api/types'
import { formatDayMonthYearUtc } from '../utils/formatters'
import TruncatedText from './TruncatedText'

const useStyles = makeStyles({
  cell: {
    display: 'flex',
    flexWrap: 'wrap',
    alignItems: 'center',
    columnGap: tokens.spacingHorizontalS,
    rowGap: tokens.spacingVerticalXXS,
    minWidth: 0,
  },
  text: { minWidth: 0 },
  badge: { maxWidth: '100%', height: 'auto', whiteSpace: 'normal' },
  pending: { color: tokens.colorStatusWarningForeground1 },
})

interface ChargeDescriptionProps {
  text: string | null | undefined
  expense: AccountTransactionDto['expense']
}

export default function ChargeDescription({ text, expense }: ChargeDescriptionProps) {
  const styles = useStyles()
  if (!expense?.isPending && !expense?.offerEndDate) return <TruncatedText text={text} />
  return (
    <span className={styles.cell}>
      <TruncatedText text={text} className={styles.text} />
      {expense.isPending && (
        <Badge appearance="outline" color="warning" className={mergeClasses(styles.badge, styles.pending)}>
          Pending
        </Badge>
      )}
      {expense.offerEndDate && (
        <Badge appearance="outline" color="informative" className={styles.badge}>
          0% until {formatDayMonthYearUtc(expense.offerEndDate)}
        </Badge>
      )}
    </span>
  )
}
