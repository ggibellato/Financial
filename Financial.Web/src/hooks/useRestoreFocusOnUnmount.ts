import { useEffect, useState } from 'react'

export function useRestoreFocusOnUnmount() {
  const [opener] = useState(() => document.activeElement as HTMLElement | null)

  useEffect(
    () => () => {
      if (opener?.isConnected) opener.focus()
    },
    [opener],
  )
}
