import { Tooltip, makeStyles, tokens } from '@fluentui/react-components'
import { useVisuallyHiddenStyles } from '../styles/visuallyHidden'

const useStyles = makeStyles({
  trigger: {
    borderRadius: tokens.borderRadiusSmall,
    ':focus-visible': {
      outline: `${tokens.strokeWidthThick} solid ${tokens.colorStrokeFocus2}`,
      outlineOffset: '1px',
    },
  },
})

interface PriceBadgeProps {
  abbreviation: string
  meaning: string
  className: string
}

export default function PriceBadge({ abbreviation, meaning, className }: PriceBadgeProps) {
  const hidden = useVisuallyHiddenStyles()
  const styles = useStyles()
  return (
    <span className={className}>
      {' '}
      <Tooltip content={meaning} relationship="inaccessible" withArrow>
        <span className={styles.trigger} tabIndex={0}>
          <span aria-hidden="true">({abbreviation})</span>
          <span className={hidden.visuallyHidden}> {meaning}</span>
        </span>
      </Tooltip>
    </span>
  )
}
