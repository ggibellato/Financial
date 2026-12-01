import { makeStyles, tokens } from '@fluentui/react-components'
import { MISSING_VALUE_PLACEHOLDER } from '../utils/formatters'

const useStyles = makeStyles({
  legend: {
    margin: 0,
    color: tokens.colorNeutralForeground3,
    fontSize: tokens.fontSizeBase200,
    lineHeight: tokens.lineHeightBase200,
  },
})

export default function NotApplicableLegend() {
  const styles = useStyles()
  return (
    <p className={styles.legend}>
      <span aria-hidden="true">{MISSING_VALUE_PLACEHOLDER} </span>
      Not applicable: a holding tracked by balance has no quantity or unit price.
    </p>
  )
}
