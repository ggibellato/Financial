import { useState } from 'react'
import { Button, makeStyles } from '@fluentui/react-components'
import ErrorState from './ErrorState'
import LoadingState from './LoadingState'
import StatusAnnouncement from './StatusAnnouncement'

const useStyles = makeStyles({
  bar: { alignSelf: 'end' },
})

interface AssetSuggestionsBarProps {
  isLoading: boolean
  hasFailed: boolean
  emptyLineCount: number
  onRetry: () => void
  onUseAll: () => void
}

export default function AssetSuggestionsBar({ isLoading, hasFailed, emptyLineCount, onRetry, onUseAll }: AssetSuggestionsBarProps) {
  const styles = useStyles()
  const [announcement, setAnnouncement] = useState('')

  const fillAll = () => {
    setAnnouncement(emptyLineCount === 1 ? '1 suggestion used.' : `${emptyLineCount} suggestions used.`)
    onUseAll()
  }

  return (
    <div className={styles.bar}>
      {isLoading && <LoadingState message="Loading suggestions…" />}
      {hasFailed && <ErrorState message="Suggestions couldn't be loaded." onRetry={onRetry} />}
      {emptyLineCount > 0 && (
        <Button appearance="primary" onClick={fillAll}>
          Use all suggestions
        </Button>
      )}
      <StatusAnnouncement message={announcement} />
    </div>
  )
}
