import { makeStyles, tokens } from '@fluentui/react-components'
import { ChevronDownRegular, ChevronRightRegular } from '@fluentui/react-icons'
import { MOBILE_MEDIA_QUERY } from '../styles/breakpoints'
import { IconAction } from './grid/RowActionsCell'
import TruncatedText from './TruncatedText'

const useStyles = makeStyles({
  name: {
    display: 'flex',
    alignItems: 'center',
    gap: tokens.spacingHorizontalXS,
    minWidth: 0,
    [`@media ${MOBILE_MEDIA_QUERY}`]: {
      marginInlineStart: 'auto',
    },
  },
  toggleSpacer: {
    flexShrink: 0,
    width: '24px',
    [`@media ${MOBILE_MEDIA_QUERY}`]: {
      display: 'none',
    },
  },
  parentPath: {
    display: 'none',
    [`@media ${MOBILE_MEDIA_QUERY}`]: {
      display: 'inline',
      color: tokens.colorNeutralForeground3,
      whiteSpace: 'nowrap',
    },
  },
})

interface CategoryNameCellProps {
  name: string
  path: string
  depth: number
  isExpanded?: boolean
  onToggle: () => void
  reservesArrow: boolean
}

export default function CategoryNameCell({ name, path, depth, isExpanded, onToggle, reservesArrow }: CategoryNameCellProps) {
  const styles = useStyles()
  const parentPath = path.slice(0, -name.length)

  return (
    <div className={styles.name} style={{ paddingInlineStart: `calc(${depth} * ${tokens.spacingHorizontalM})` }}>
      {isExpanded !== undefined && (
        <IconAction
          label={`${isExpanded ? 'Hide' : 'Show'} sub-categories of ${path}`}
          icon={isExpanded ? <ChevronDownRegular /> : <ChevronRightRegular />}
          aria-expanded={isExpanded}
          onClick={onToggle}
        />
      )}
      {isExpanded === undefined && reservesArrow && <span className={styles.toggleSpacer} />}
      {parentPath && (
        <span className={styles.parentPath} aria-hidden="true">
          {parentPath}
        </span>
      )}
      <TruncatedText text={name} />
    </div>
  )
}
