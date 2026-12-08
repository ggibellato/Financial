import { makeStyles, tokens } from '@fluentui/react-components'
import { MISSING_VALUE_PLACEHOLDER } from '../utils/formatters'

export const NOT_APPLICABLE_MEANING = 'Not applicable: a holding tracked by balance has no quantity or unit price.'

const useStyles = makeStyles({
  legend: {
    margin: 0,
    color: tokens.colorNeutralForeground3,
    fontSize: tokens.fontSizeBase200,
    lineHeight: tokens.lineHeightBase200,
  },
})

export function DashLegend({ meanings }: { meanings: readonly string[] }) {
  const styles = useStyles()
  return meanings.map((meaning) => (
    <p key={meaning} className={styles.legend}>
      <span aria-hidden="true">{MISSING_VALUE_PLACEHOLDER} </span>
      {meaning}
    </p>
  ))
}

export default function NotApplicableLegend() {
  return <DashLegend meanings={[NOT_APPLICABLE_MEANING]} />
}
