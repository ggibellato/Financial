import { useEffect, useRef, useState } from 'react'
import {
  Button,
  Dialog,
  DialogBody,
  DialogContent,
  DialogSurface,
  DialogTitle,
  mergeClasses,
} from '@fluentui/react-components'
import { apiClient } from '../api/financialApiClient'
import type { AssetDetailsDto, InvestmentScope, TreeNodeDto } from '../api/types'
import { useFormPanelStyles } from './formPanelStyles'
import { getErrorMessage } from '../utils/formatters'
import { getMetaNumber, getMetaString } from '../utils/treeNodeMetadata'
import { findAssetInTree } from '../utils/holdingNavigation'
import './MoveAssetDialog.css'

interface MoveAssetDialogProps {
  brokerName: string
  portfolioName: string
  assetName: string
  scope: InvestmentScope
  /**
   * Archiving is offered only from Active Investments, and only once the tree fetched on open shows
   * the position closed: the selection that opened the dialog can predate the sale that closed it.
   */
  offerArchive: boolean
  /**
   * Set by a drop on a portfolio: the destination is already known, so the move runs straight away
   * and the only thing left to show is the offer to tidy up an emptied source.
   */
  presetDestination?: string
  /**
   * Set by a drop on a broker, which means "into a new portfolio here". Offering no existing
   * destination is what leaves naming as the only route.
   */
  newPortfolioOnly?: boolean
  onCancel: () => void
  /** archived is true when the asset left this scope for Historic Investments. */
  onMoved: (moved: AssetDetailsDto, archived: boolean) => void
}

/** The broker's portfolios in one scope, taken from the tree that scope is rendered from. */
function portfolioNamesOf(tree: TreeNodeDto | null, brokerName: string): string[] {
  const broker = tree?.children.find(
    (child) => child.nodeType === 'Broker' && getMetaString(child.metadata, 'BrokerName') === brokerName,
  )

  return (broker?.children ?? [])
    .filter((child) => child.nodeType === 'Portfolio')
    .map((child) => getMetaString(child.metadata, 'PortfolioName'))
    .filter((name) => name.length > 0)
}

export default function MoveAssetDialog({
  brokerName,
  portfolioName,
  assetName,
  scope,
  offerArchive,
  presetDestination,
  newPortfolioOnly = false,
  onCancel,
  onMoved,
}: MoveAssetDialogProps) {
  const styles = useFormPanelStyles()
  const [samePortfolios, setSamePortfolios] = useState<string[]>([])
  const [historicPortfolios, setHistoricPortfolios] = useState<string[]>([])
  const [isClosed, setIsClosed] = useState(false)
  const [archiveToHistoric, setArchiveToHistoric] = useState(false)
  const [createNew, setCreateNew] = useState(false)
  const [selectedPortfolio, setSelectedPortfolio] = useState('')
  const [newPortfolioName, setNewPortfolioName] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [isSaving, setIsSaving] = useState(false)
  // Set once the move has succeeded and left the source portfolio holding nothing. The dialog then
  // asks whether to remove it, rather than closing and leaving an empty portfolio behind.
  const [emptiedSource, setEmptiedSource] = useState<AssetDetailsDto | null>(null)

  useEffect(() => {
    // Every Historic portfolio is a candidate, including one named like the source: across scopes
    // that is a different portfolio, not the one the asset is already in.
    apiClient
      .getNavigationTree(scope)
      .then(async (sameScopeTree) => {
        const asset = findAssetInTree(sameScopeTree, { brokerName, portfolioName, assetName })
        const closed = offerArchive && asset !== null && getMetaNumber(asset.metadata, 'Quantity') === 0
        const historicTree = closed ? await apiClient.getNavigationTree('historic') : null
        setSamePortfolios(
          newPortfolioOnly
            ? []
            : portfolioNamesOf(sameScopeTree, brokerName).filter((name) => name !== portfolioName),
        )
        setHistoricPortfolios(historicTree ? portfolioNamesOf(historicTree, brokerName) : [])
        setIsClosed(closed)
      })
      .catch((err: unknown) => setError(getErrorMessage(err, 'Unable to load portfolios.')))
  }, [scope, brokerName, portfolioName, assetName, offerArchive, newPortfolioOnly])

  const canArchive = offerArchive && isClosed

  const destinations = archiveToHistoric ? historicPortfolios : samePortfolios

  // Derived, not reset by an effect. The portfolio lists arrive asynchronously, and an effect that
  // re-defaulted the choice when they landed would overwrite a selection the user had already made
  // in the meantime.
  const selected = destinations.includes(selectedPortfolio) ? selectedPortfolio : (destinations[0] ?? '')

  // Nothing to choose from means naming a portfolio is the only way forward, so the dialog settles
  // there rather than on an empty list the user cannot act on.
  const createNewPortfolio = destinations.length === 0 || createNew

  const trimmedNewName = newPortfolioName.trim()

  // Shape only: that something was chosen, or that a typed name is not blank. Whether the
  // destination is legal is the domain's to decide, and its refusal is what the user is shown.
  const validationMessage = createNewPortfolio
    ? trimmedNewName.length === 0
      ? 'Enter a name for the new portfolio.'
      : ''
    : selected.length === 0
      ? 'Select the portfolio to move the asset into.'
      : ''

  const destinationPortfolioName = createNewPortfolio ? trimmedNewName : selected
  const canSubmit = validationMessage.length === 0 && !isSaving

  /** Switching scope starts that scope's choice fresh rather than carrying the other one's over. */
  const selectScope = (toHistoric: boolean) => {
    setArchiveToHistoric(toHistoric)
    setSelectedPortfolio('')
    setCreateNew(false)
  }

  const handleSubmit = async (destination = destinationPortfolioName) => {
    if (destination.length === 0 || isSaving) return

    setIsSaving(true)
    setError(null)
    try {
      const moved = archiveToHistoric
        ? await apiClient.archiveAsset({
            brokerName,
            sourcePortfolioName: portfolioName,
            assetName,
            destinationPortfolioName: destination,
          })
        : await apiClient.moveAsset({
            brokerName,
            scope,
            sourcePortfolioName: portfolioName,
            assetName,
            destinationPortfolioName: destination,
          })
      // Whether the source is now empty comes from the tree, which already carries the count -
      // no extra field on the move response, and the freshest answer available.
      const sourceIsEmpty = await isSourceEmptyAsync()
      if (sourceIsEmpty) {
        setEmptiedSource(moved)
        setIsSaving(false)
        return
      }

      onMoved(moved, archiveToHistoric)
    } catch (err: unknown) {
      setError(getErrorMessage(err, 'The asset could not be moved.'))
      setIsSaving(false)
    }
  }

  const isSourceEmptyAsync = async () => {
    try {
      const tree = await apiClient.getNavigationTree(scope)
      const broker = tree.children.find(
        (child) => child.nodeType === 'Broker' && getMetaString(child.metadata, 'BrokerName') === brokerName,
      )
      const source = broker?.children.find(
        (child) => getMetaString(child.metadata, 'PortfolioName') === portfolioName,
      )
      // -1 when absent, so an unknown count never reads as empty.
      const count = source ? getMetaNumber(source.metadata, 'AssetCount') : -1
      return count === 0
    } catch {
      // The move already succeeded; failing to work out whether to tidy up must not undo it.
      return false
    }
  }

  // A drop on a portfolio already answered "where should this go", so there is nothing to ask.
  const hasSubmittedPreset = useRef(false)
  useEffect(() => {
    if (presetDestination && !hasSubmittedPreset.current) {
      hasSubmittedPreset.current = true
      void handleSubmit(presetDestination)
    }
  })

  const handleDeleteEmptiedSource = async () => {
    if (!emptiedSource) return

    setIsSaving(true)
    try {
      await apiClient.deleteEmptyPortfolio(brokerName, portfolioName, scope)
      onMoved(emptiedSource, archiveToHistoric)
    } catch (err: unknown) {
      // The move stands either way; only the tidy-up failed.
      setError(getErrorMessage(err, 'The portfolio could not be deleted.'))
      setIsSaving(false)
    }
  }

  return (
    <Dialog open onOpenChange={(_, data) => { if (!data.open) onCancel() }}>
      <DialogSurface aria-describedby={undefined}>
        <DialogBody>
          <DialogTitle>Move asset</DialogTitle>
          <DialogContent>
            <p className="move-asset-dialog__context">
              {brokerName} / {portfolioName} / {assetName}
            </p>

            {presetDestination && !emptiedSource ? (
              <p className="move-asset-dialog__prompt">Moving…</p>
            ) : emptiedSource ? (
              <>
                <p className="move-asset-dialog__prompt">
                  &ldquo;{portfolioName}&rdquo; is now empty. Delete it?
                </p>
                {error && (
                  <p className="move-asset-dialog__error" role="alert">
                    {error}
                  </p>
                )}
              </>
            ) : (
              <>
                {canArchive && (
                  <fieldset className="move-asset-dialog__scope">
                    <legend className="move-asset-dialog__legend">Destination</legend>
                    <label className="move-asset-dialog__option">
                      <input
                        type="radio"
                        name="move-scope"
                        checked={!archiveToHistoric}
                        onChange={() => selectScope(false)}
                      />
                      Keep in active investments
                    </label>
                    <label className="move-asset-dialog__option">
                      <input
                        type="radio"
                        name="move-scope"
                        checked={archiveToHistoric}
                        onChange={() => selectScope(true)}
                      />
                      Archive to historic investments
                    </label>
                  </fieldset>
                )}

                <label className="move-asset-dialog__option">
                  <input
                    type="radio"
                    name="move-destination"
                    checked={!createNewPortfolio}
                    disabled={destinations.length === 0}
                    onChange={() => setCreateNew(false)}
                  />
                  Move to an existing portfolio
                </label>
                <select
                  className="move-asset-dialog__input"
                  aria-label="Destination portfolio"
                  value={selected}
                  disabled={createNewPortfolio || destinations.length === 0}
                  onChange={(e) => setSelectedPortfolio(e.target.value)}
                >
                  {destinations.map((name) => (
                    <option key={name} value={name}>
                      {name}
                    </option>
                  ))}
                </select>

                <label className="move-asset-dialog__option">
                  <input
                    type="radio"
                    name="move-destination"
                    checked={createNewPortfolio}
                    onChange={() => setCreateNew(true)}
                  />
                  Move to a new portfolio
                </label>
                <input
                  className="move-asset-dialog__input"
                  type="text"
                  aria-label="New portfolio name"
                  value={newPortfolioName}
                  disabled={!createNewPortfolio}
                  onChange={(e) => setNewPortfolioName(e.target.value)}
                />

                {(error ?? validationMessage) && (
                  <p className="move-asset-dialog__error" role="alert">
                    {error ?? validationMessage}
                  </p>
                )}
              </>
            )}
          </DialogContent>
          <div className={mergeClasses(styles.actions, styles.spanAll)}>
            {emptiedSource ? (
              <>
                <Button appearance="primary" onClick={handleDeleteEmptiedSource} disabled={isSaving}>
                  Delete
                </Button>
                <Button
                  appearance="secondary"
                  onClick={() => onMoved(emptiedSource, archiveToHistoric)}
                  disabled={isSaving}
                >
                  Keep
                </Button>
              </>
            ) : !presetDestination ? (
              <>
                <Button appearance="primary" onClick={() => handleSubmit()} disabled={!canSubmit}>
                  Move
                </Button>
                <Button appearance="secondary" onClick={onCancel}>
                  Cancel
                </Button>
              </>
            ) : null}
          </div>
        </DialogBody>
      </DialogSurface>
    </Dialog>
  )
}
