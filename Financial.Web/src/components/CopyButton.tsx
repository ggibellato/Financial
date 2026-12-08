import { useEffect, useState } from 'react'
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
  const [result, setResult] = useState<{ outcome: CopyOutcome }>({ outcome: 'idle' })
  const { outcome } = result

  useEffect(() => {
    if (result.outcome === 'idle') return
    const reset = setTimeout(() => setResult({ outcome: 'idle' }), COPY_RESET_MS)
    return () => clearTimeout(reset)
  }, [result])

  const copy = async () => setResult({ outcome: await writeToClipboard(value) })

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
    await navigator.clipboard.writeText(value)
    return 'copied'
  } catch {
    return 'failed'
  }
}
