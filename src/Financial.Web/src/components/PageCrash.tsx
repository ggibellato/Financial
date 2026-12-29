import { Button } from '@fluentui/react-components'
import PlainPage from './PlainPage'

export default function PageCrash({ hasMenu = false }: { hasMenu?: boolean }) {
  return (
    <PlainPage
      isAlert
      title="Something went wrong"
      text={hasMenu ? 'Reload the page, or choose another one from the menu.' : 'Reload the page to try again.'}
    >
      <Button appearance="primary" onClick={() => window.location.reload()}>
        Reload
      </Button>
    </PlainPage>
  )
}
