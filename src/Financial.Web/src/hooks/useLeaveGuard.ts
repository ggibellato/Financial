import { useCallback, useEffect } from 'react'
import { useBeforeUnload, useBlocker } from 'react-router-dom'
import { useDiscardPrompt, type DiscardPrompt } from './useDiscardPrompt'

export interface LeaveGuard extends DiscardPrompt {
  isLeaving: boolean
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

  return {
    isLeaving,
    confirmDiscard: prompt.confirmDiscard,
    isPromptOpen: prompt.isPromptOpen || isLeaving,
    keepEditing: () => {
      prompt.keepEditing()
      blocker.reset?.()
    },
    discard: () => {
      prompt.discard()
      blocker.proceed?.()
    },
  }
}
