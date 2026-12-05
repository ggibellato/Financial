import { TableHeaderCell } from '@fluentui/react-components'

export const EXPAND_COLUMN_LABEL = 'Details'

export default function ExpandColumnHeader() {
  return <TableHeaderCell className="data-table__col--expand" aria-label={EXPAND_COLUMN_LABEL} />
}
