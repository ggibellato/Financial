import { useState } from 'react'
import { Button, makeStyles } from '@fluentui/react-components'
import ErrorState from './ErrorState'
import LoadingState from './LoadingState'
import StatusAnnouncement from './StatusAnnouncement'

const useStyles = makeStyles({
  useAll: { alignSelf: 'end' },
})

interface AssetSuggestionsBarProps {
  isLoading: boolean
  hasFailed: boolean
  usableCount: number
  onRetry: () => void
  onUseAll: () => void
}

export default function AssetSuggestionsBar({ isLoading, hasFailed, usableCount, onRetry, onUseAll }: AssetSuggestionsBarProps) {
  const styles = useStyles()
  const [announcement, setAnnouncement] = useState('')

  const fillAll = () => {
    setAnnouncement(usableCount === 1 ? '1 suggestion used.' : `${usableCount} suggestions used.`)
    onUseAll()
  }

  return (
    <>
      {isLoading && <LoadingState message="Loading suggestions…" />}
      {hasFailed && <ErrorState message="Suggestions couldn't be loaded." onRetry={onRetry} />}
      {usableCount > 0 && (
        <div className={styles.useAll}>
          <Button appearance="primary" onClick={fillAll}>
            Use all suggestions
          </Button>
        </div>
      )}
      <StatusAnnouncement message={usableCount === 0 ? announcement : ''} />
    </>
  )
}
