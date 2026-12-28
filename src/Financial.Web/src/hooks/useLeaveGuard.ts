import { useCallback, useEffect, useRef, type FocusEvent } from 'react'
import { useBeforeUnload, useBlocker } from 'react-router-dom'
import { useDiscardPrompt, type DiscardPrompt } from './useDiscardPrompt'

export interface LeaveGuard extends DiscardPrompt {
  recordFocus: (event: FocusEvent<HTMLElement>) => void
}

export function useLeaveGuard(isDirty: boolean): LeaveGuard {
  const prompt = useDiscardPrompt(isDirty)
  const blocker = useBlocker(({ currentLocation, nextLocation }) => isDirty && currentLocation.pathname !== nextLocation.pathname)

  useBeforeUnload(
    useCallback(
      (event) => {
        if (isDirty) event.preventDefault()
      },
      [isDirty],
    ),
  )

  const { state, proceed } = blocker
  const isLeaving = state === 'blocked'

  useEffect(() => {
    if (state === 'blocked' && !isDirty) proceed()
  }, [state, isDirty, proceed])

  const lastFocused = useRef<HTMLElement | null>(null)
  const returnsFocus = useRef(false)

  useEffect(() => {
    if (!returnsFocus.current) return
    returnsFocus.current = false
    lastFocused.current?.focus()
  })

  return {
    recordFocus: (event) => {
      lastFocused.current = event.target
    },
    confirmDiscard: prompt.confirmDiscard,
    isPromptOpen: prompt.isPromptOpen || isLeaving,
    keepEditing: () => {
      returnsFocus.current = isLeaving
      prompt.keepEditing()
      blocker.reset?.()
    },
    discard: () => {
      prompt.discard()
      blocker.proceed?.()
    },
  }
}
