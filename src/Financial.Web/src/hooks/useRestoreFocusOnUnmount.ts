import { useEffect, useState } from 'react'
import { focusOrigin } from '../utils/focusOrigin'

export function useRestoreFocusOnUnmount() {
  const [opener] = useState(focusOrigin)

  useEffect(
    () => () => {
      if (opener?.isConnected) opener.focus()
    },
    [opener],
  )
}
