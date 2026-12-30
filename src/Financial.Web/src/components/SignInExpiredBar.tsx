import { useEffect, useLayoutEffect, useRef, type FocusEvent } from 'react'
import { Button, MessageBar, MessageBarBody, MessageBarTitle, makeStyles, tokens } from '@fluentui/react-components'
import { useSignInExpired } from '../hooks/useSignInExpired'
import { useSuccessToast } from '../hooks/useSuccessToast'

const APP_ADDRESS = '/'

const useStyles = makeStyles({
  root: {
    flexShrink: 0,
  },
  bar: {
    padding: `${tokens.spacingVerticalS} ${tokens.spacingHorizontalL} 0`,
  },
  body: {
    display: 'flex',
    flexWrap: 'wrap',
    alignItems: 'center',
    columnGap: tokens.spacingHorizontalL,
    rowGap: tokens.spacingVerticalS,
    paddingBottom: tokens.spacingVerticalS,
  },
})

function ExpiredBar() {
  const styles = useStyles()
  const barRef = useRef<HTMLDivElement>(null)
  const focusedBeforeRef = useRef<HTMLElement | null>(null)

  useLayoutEffect(() => {
    const bar = barRef.current
    const placeOfTheBar = bar?.parentElement

    return () => {
      if (!bar?.contains(document.activeElement)) return
      const focusedBefore = focusedBeforeRef.current
      if (focusedBefore?.isConnected) focusedBefore.focus()
      else placeOfTheBar?.focus()
    }
  }, [])

  const rememberFocusedBefore = ({ relatedTarget }: FocusEvent) => {
    focusedBeforeRef.current = relatedTarget instanceof HTMLElement ? relatedTarget : null
  }

  return (
    <div ref={barRef} className={styles.bar} role="alert">
      <MessageBar intent="warning" layout="multiline">
        <MessageBarBody className={styles.body}>
          <span>
            <MessageBarTitle>Your sign-in expired.</MessageBarTitle> Keep this page open, sign in again in a new tab, then come back.
          </span>
          <Button
            as="a"
            appearance="primary"
            size="medium"
            href={APP_ADDRESS}
            target="_blank"
            rel="noopener noreferrer"
            onFocus={rememberFocusedBefore}
          >
            Sign in
          </Button>
        </MessageBarBody>
      </MessageBar>
    </div>
  )
}

export default function SignInExpiredBar() {
  const styles = useStyles()
  const isExpired = useSignInExpired()
  const { showSuccess } = useSuccessToast()

  useEffect(() => {
    if (!isExpired) return
    return () => showSuccess('You are signed in again.')
  }, [isExpired, showSuccess])

  return (
    <div tabIndex={-1} className={styles.root}>
      {isExpired && <ExpiredBar />}
    </div>
  )
}
