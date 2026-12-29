import type { ReactNode } from 'react'
import { makeStyles } from '@fluentui/react-components'

const useStyles = makeStyles({
  root: {
    display: 'flex',
    flexDirection: 'column',
    alignItems: 'flex-start',
    gap: '12px',
    padding: '24px',
  },
  text: { margin: 0, overflowWrap: 'anywhere' },
})

interface PlainPageProps {
  title: string
  text?: string
  isAlert?: boolean
  children?: ReactNode
}

export default function PlainPage({ title, text, isAlert = false, children }: PlainPageProps) {
  const styles = useStyles()
  return (
    <div role={isAlert ? 'alert' : undefined} className={styles.root}>
      <h2 className={styles.text}>{title}</h2>
      {text && <p className={styles.text}>{text}</p>}
      {children}
    </div>
  )
}
