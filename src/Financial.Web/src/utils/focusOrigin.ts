const ACTIVATABLE = 'button, a[href], input, select, textarea, [tabindex]'

let lastClicked: HTMLElement | null = null

if (typeof document !== 'undefined') {
  document.addEventListener(
    'click',
    (event) => {
      lastClicked = event.target instanceof Element ? event.target.closest<HTMLElement>(ACTIVATABLE) : null
    },
    true,
  )
}

export function focusOrigin(): HTMLElement | null {
  const active = document.activeElement as HTMLElement | null
  if (active && active !== document.body) return active
  return lastClicked?.isConnected ? lastClicked : active
}
