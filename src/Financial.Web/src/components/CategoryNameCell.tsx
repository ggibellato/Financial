import type { CSSProperties } from 'react'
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
    height: tokens.lineHeightBase300,
    minWidth: 0,
    paddingInlineStart: `calc(var(--category-depth) * ${tokens.spacingHorizontalM})`,
    [`@media ${MOBILE_MEDIA_QUERY}`]: {
      marginInlineStart: 'auto',
      height: 'auto',
      paddingInlineStart: 0,
    },
  },
  toggleSpacer: {
    flexShrink: 0,
    width: '24px',
    height: '24px',
    [`@media ${MOBILE_MEDIA_QUERY}`]: {
      display: 'none',
    },
  },
  parentPath: {
    display: 'none',
    [`@media ${MOBILE_MEDIA_QUERY}`]: {
      display: 'block',
      flexShrink: 9999,
      minWidth: 0,
      overflow: 'hidden',
      textOverflow: 'ellipsis',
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
    <div className={styles.name} style={{ '--category-depth': depth } as CSSProperties}>
      {isExpanded === undefined ? (
        reservesArrow && <span className={styles.toggleSpacer} />
      ) : (
        <IconAction
          label={`${isExpanded ? 'Hide' : 'Show'} sub-categories of ${path}`}
          icon={isExpanded ? <ChevronDownRegular /> : <ChevronRightRegular />}
          aria-expanded={isExpanded}
          onClick={onToggle}
        />
      )}
      {parentPath && (
        <span className={styles.parentPath} aria-hidden="true">
          {parentPath}
        </span>
      )}
      <TruncatedText text={name} />
    </div>
  )
}
