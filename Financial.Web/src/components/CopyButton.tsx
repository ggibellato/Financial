import { useEffect, useRef, useState } from 'react'
import { Button } from '@fluentui/react-components'
import { useVisuallyHiddenStyles } from '../styles/visuallyHidden'

export const COPY_RESET_MS = 2000

const LABELS = { idle: 'Copy', copied: 'Copied', failed: 'Copy failed' } as const
const ANNOUNCEMENTS = { idle: '', copied: 'Copied', failed: "Couldn't copy. Select the text and copy it yourself." } as const

type CopyOutcome = keyof typeof LABELS

interface CopyButtonProps {
  value: string
  subject: string
}

export default function CopyButton({ value, subject }: CopyButtonProps) {
  const hidden = useVisuallyHiddenStyles()
  const [outcome, setOutcome] = useState<CopyOutcome>('idle')
  const resetTimer = useRef<ReturnType<typeof setTimeout> | undefined>(undefined)
  const isMounted = useRef(true)

  useEffect(() => {
    isMounted.current = true
    return () => {
      isMounted.current = false
      clearTimeout(resetTimer.current)
    }
  }, [])

  const copy = async () => {
    const next = await writeToClipboard(value)
    if (!isMounted.current) return
    clearTimeout(resetTimer.current)
    setOutcome(next)
    resetTimer.current = setTimeout(() => setOutcome('idle'), COPY_RESET_MS)
  }

  return (
    <>
      <Button appearance="primary" aria-label={`${LABELS[outcome]} ${subject}`} onClick={() => void copy()}>
        {LABELS[outcome]}
      </Button>
      <span role="status" className={hidden.visuallyHidden}>
        {ANNOUNCEMENTS[outcome]}
      </span>
    </>
  )
}

async function writeToClipboard(value: string): Promise<CopyOutcome> {
  try {
    if (!navigator.clipboard) return 'failed'
    await navigator.clipboard.writeText(value)
    return 'copied'
  } catch {
    return 'failed'
  }
}
