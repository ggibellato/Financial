import { useCallback } from 'react'
import { useBeforeUnload, useBlocker } from 'react-router-dom'
import { useDiscardPrompt, type DiscardPrompt } from './useDiscardPrompt'

export function useLeaveGuard(isDirty: boolean): DiscardPrompt {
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

  return {
    confirmDiscard: prompt.confirmDiscard,
    isPromptOpen: prompt.isPromptOpen || blocker.state === 'blocked',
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
