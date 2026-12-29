import { useEffect, useRef, type ReactNode } from 'react'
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
  takesFocus?: boolean
  children?: ReactNode
}

export default function PlainPage({ title, text, isAlert = false, takesFocus = false, children }: PlainPageProps) {
  const styles = useStyles()
  const titleRef = useRef<HTMLHeadingElement>(null)

  useEffect(() => {
    if (takesFocus) titleRef.current?.focus()
  }, [takesFocus])

  return (
    <div role={isAlert ? 'alert' : undefined} className={styles.root}>
      <h2 ref={titleRef} tabIndex={takesFocus ? -1 : undefined} className={styles.text}>
        {title}
      </h2>
      {text && <p className={styles.text}>{text}</p>}
      {children}
    </div>
  )
}
