import { Button, MessageBar, MessageBarActions, MessageBarBody, MessageBarTitle, makeStyles, tokens } from '@fluentui/react-components'
import { useSignInExpired } from '../hooks/useSignInExpired'

const APP_ADDRESS = '/'

const useStyles = makeStyles({
  root: {
    flexShrink: 0,
    padding: `${tokens.spacingVerticalS} ${tokens.spacingHorizontalL} 0`,
  },
})

export default function SignInExpiredBar() {
  const styles = useStyles()
  if (!useSignInExpired()) return null

  return (
    <div className={styles.root} role="alert">
      <MessageBar intent="warning">
        <MessageBarBody>
          <MessageBarTitle>Your sign-in expired.</MessageBarTitle>{' '}
          Sign in again in a new tab, then come back here. What you typed is still here.
        </MessageBarBody>
        <MessageBarActions>
          <Button as="a" appearance="primary" size="medium" href={APP_ADDRESS} target="_blank" rel="noopener noreferrer">
            Sign in
          </Button>
        </MessageBarActions>
      </MessageBar>
    </div>
  )
}
