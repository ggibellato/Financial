import { Button } from '@fluentui/react-components'

export default function PageCrash() {
  return (
    <div role="alert">
      <h2>Something went wrong</h2>
      <p>Reload the page, or choose another one from the menu.</p>
      <Button appearance="primary" onClick={() => window.location.reload()}>
        Reload
      </Button>
    </div>
  )
}
