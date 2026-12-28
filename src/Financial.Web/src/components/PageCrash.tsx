import { Button, makeStyles } from '@fluentui/react-components'

const useStyles = makeStyles({
  root: {
    display: 'flex',
    flexDirection: 'column',
    alignItems: 'flex-start',
    gap: '12px',
    padding: '24px',
  },
  text: { margin: 0 },
})

export default function PageCrash({ hasMenu = false }: { hasMenu?: boolean }) {
  const styles = useStyles()
  return (
    <div role="alert" className={styles.root}>
      <h2 className={styles.text}>Something went wrong</h2>
      <p className={styles.text}>{hasMenu ? 'Reload the page, or choose another one from the menu.' : 'Reload the page to try again.'}</p>
      <Button appearance="primary" onClick={() => window.location.reload()}>
        Reload
      </Button>
    </div>
  )
}
