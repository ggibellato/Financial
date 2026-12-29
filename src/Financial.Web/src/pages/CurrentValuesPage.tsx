import { useState } from 'react'
import { Button, MessageBar, MessageBarBody, MessageBarTitle } from '@fluentui/react-components'
import { SearchRegular } from '@fluentui/react-icons'
import ConfirmDialog from '../components/ConfirmDialog'
import EmptyState from '../components/EmptyState'
import ErrorState from '../components/ErrorState'
import LoadingState from '../components/LoadingState'
import PriceCheckGrid from '../components/PriceCheckGrid'
import StatusAnnouncement from '../components/StatusAnnouncement'
import { useCanSave } from '../context/AccessContext'
import { usePriceCheck, type PriceCheckProgress, type PriceSaveResult } from '../hooks/usePriceCheck'
import { confirmationMessage, priceCheckKey } from '../utils/priceCheck'
import './CurrentValuesPage.css'

function completionText({ loaded, total }: PriceCheckProgress): string {
  return `Completed! Loaded ${loaded} of ${total} prices.`
}

function progressText({ completed, total, lastAssetName }: PriceCheckProgress): string {
  return `Fetching ${completed} of ${total}${lastAssetName ? `: ${lastAssetName}` : ''}…`
}

function resultText({ savedCount, skippedCount, failures }: PriceSaveResult): string {
  return `Saved ${savedCount}, skipped ${skippedCount}, failed ${failures.length}.`
}

function SaveResultBar({ result }: { result: PriceSaveResult }) {
  return (
    <MessageBar intent={result.failures.length > 0 ? 'warning' : 'success'} layout="multiline">
      <MessageBarBody>
        <MessageBarTitle>{resultText(result)}</MessageBarTitle>
        {result.failures.length > 0 && (
          <ul className="current-values__failures">
            {result.failures.map((failure) => (
              <li key={priceCheckKey(failure)}>
                {failure.assetName} ({failure.brokerName}, {failure.portfolioName}): {failure.reason}
              </li>
            ))}
          </ul>
        )}
      </MessageBarBody>
    </MessageBar>
  )
}

export default function CurrentValuesPage() {
  const canSave = useCanSave()
  const check = usePriceCheck()
  const { rows, progress, isRunning, selection, saveResult, isSaving } = check
  const [confirmation, setConfirmation] = useState<string | null>(null)

  if (check.isLoading) return <LoadingState message="Loading assets…" />
  if (check.error) return <ErrorState message={check.error} onRetry={check.retry} />

  const openConfirmation = () => {
    check.beginReview()
    setConfirmation(confirmationMessage(selection))
  }
  const confirmSave = () => void check.savePrices().then((isSaved) => isSaved && setConfirmation(null))

  return (
    <section className="current-values">
      <header className="current-values__header">
        <h2>Fetch current prices</h2>
        <Button appearance="primary" icon={<SearchRegular />} onClick={check.checkPrices} disabledFocusable={!check.canCheck}>
          {isRunning ? 'Checking…' : 'Check prices'}
        </Button>
        {canSave && (
          <Button
            appearance="primary"
            onClick={openConfirmation}
            disabledFocusable={isRunning || isSaving || selection.prices.length === 0}
          >
            Save prices
          </Button>
        )}
      </header>

      {progress && isRunning && (
        <div className="current-values__progress">
          <progress aria-label="Prices checked" max={progress.total} value={progress.completed} />
          <p>{progressText(progress)}</p>
        </div>
      )}
      {progress && !isRunning && <p>{completionText(progress)}</p>}
      <StatusAnnouncement message={saveResult ? resultText(saveResult) : progress && !isRunning ? completionText(progress) : ''} />

      {saveResult && <SaveResultBar result={saveResult} />}

      {rows.length === 0 ? (
        <EmptyState>No active assets to price.</EmptyState>
      ) : (
        <PriceCheckGrid rows={rows} isSaving={isSaving} onManualPriceChange={check.setManualPrice} />
      )}

      <ConfirmDialog
        open={confirmation !== null}
        title="Save prices"
        message={confirmation ?? ''}
        confirmLabel="Save prices"
        cancelLabel="Cancel"
        isBusy={isSaving}
        error={check.saveError}
        onConfirm={confirmSave}
        onCancel={() => setConfirmation(null)}
      />
    </section>
  )
}
