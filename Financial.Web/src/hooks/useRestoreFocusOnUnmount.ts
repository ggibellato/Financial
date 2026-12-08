import { useEffect, useState } from 'react'

export function useRestoreFocusOnUnmount(opener?: HTMLElement | null) {
  const [restoreTarget] = useState(() => opener ?? (document.activeElement as HTMLElement | null))

  useEffect(
    () => () => {
      if (restoreTarget?.isConnected) restoreTarget.focus()
    },
    [restoreTarget],
  )
}
