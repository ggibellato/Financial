import { useCallback, useState, lazy, Suspense } from 'react'
import { Badge, Button, Tab } from '@fluentui/react-components'
import type { SelectTabData, SelectTabEvent } from '@fluentui/react-components'
import { ArrowMoveRegular, CopyRegular, DeleteRegular } from '@fluentui/react-icons'
import PageTabList from './PageTabList'
import { useTabPanel } from '../hooks/useTabPanel'
import { useSelectedNode } from '../context/SelectedNodeContext'
import { usePortfolioDeletion } from '../hooks/usePortfolioDeletion'
import { POSITION_TYPE_STATUS_CLASS } from '../utils/positionType'
import AssetSummaryTab from './AssetSummaryTab'
import MoveAssetDialog from './MoveAssetDialog'
import LoadingState from './LoadingState'
import { HISTORY_COPY, historyModeOf } from '../utils/balanceHistory'
import './DetailPanel.css'

const AggregatedSummaryTab = lazy(() => import('./AggregatedSummaryTab'))
const PortfolioSummaryTab = lazy(() => import('./PortfolioSummaryTab'))
const PortfolioHoldingsTab = lazy(() => import('./PortfolioHoldingsTab'))
const BrokerHoldingsTab = lazy(() => import('./BrokerHoldingsTab'))
const CreditsTab = lazy(() => import('./CreditsTab'))
const TransactionsTab = lazy(() => import('./TransactionsTab'))
const BalanceTransactionsTab = lazy(() => import('./BalanceTransactionsTab'))
const PriceHistoryTab = lazy(() => import('./PriceHistoryTab'))
const RealisedGainsTab = lazy(() => import('./RealisedGainsTab'))
const CorporateActionsTab = lazy(() => import('./CorporateActionsTab'))

type TabId = 'summary' | 'holdings' | 'transactions' | 'credits' | 'priceHistory' | 'realisedGains' | 'corporateActions'

const BASE_TABS: { id: TabId; label: string }[] = [
  { id: 'summary', label: 'Summary' },
  { id: 'transactions', label: 'Transactions' },
  { id: 'credits', label: 'Credits' },
]

const HOLDINGS_TAB: { id: TabId; label: string } = { id: 'holdings', label: 'Holdings' }
const REALISED_GAINS_TAB: { id: TabId; label: string } = { id: 'realisedGains', label: 'Realised gains' }
const CORPORATE_ACTIONS_TAB: { id: TabId; label: string } = { id: 'corporateActions', label: 'Corporate actions' }

function nodeKey(n: ReturnType<typeof useSelectedNode>['selectedNode']): string {
  if (!n) return ''
  return `${n.nodeType}:${n.brokerName}:${n.portfolioName ?? ''}:${n.assetName ?? ''}`
}

export default function DetailPanel() {
  const { selectedNode, setSelectedNode, scope, reload } = useSelectedNode()
  const { deleteError, deletePortfolio } = usePortfolioDeletion()
  const [activeTab, setActiveTab] = useState<TabId>('summary')
  const hasBrokerHoldings = selectedNode?.nodeType === 'Broker' && scope === 'active'
  const isBalanceAsset = selectedNode?.nodeType === 'Asset' && !!selectedNode.isTrackedByBalance
  const tabs = selectedNode?.nodeType === 'Asset'
    ? [
        ...(isBalanceAsset ? BASE_TABS.filter((tab) => tab.id !== 'credits') : BASE_TABS),
        { id: 'priceHistory' as const, label: HISTORY_COPY[historyModeOf(selectedNode.isTrackedByBalance)].tabTitle },
        REALISED_GAINS_TAB,
        ...(isBalanceAsset ? [] : [CORPORATE_ACTIONS_TAB]),
      ]
    : selectedNode?.nodeType === 'Portfolio' || hasBrokerHoldings
      ? [BASE_TABS[0], HOLDINGS_TAB, ...BASE_TABS.slice(1)]
      : BASE_TABS
  const shownTab = tabs.some((tab) => tab.id === activeTab) ? activeTab : 'summary'
  const tabPanel = useTabPanel(shownTab)
  const [prevKey, setPrevKey] = useState('')
  const [isMoving, setIsMoving] = useState(false)

  const currentKey = nodeKey(selectedNode)
  if (currentKey !== prevKey) {
    setPrevKey(currentKey)
    setActiveTab(selectedNode?.pendingCorporateActionId ? 'corporateActions' : 'summary')
  }
  const focusRecordId = selectedNode?.pendingCorporateActionId ?? null

  const handleCopy = useCallback(() => {
    if (selectedNode?.assetName) {
      navigator.clipboard.writeText(selectedNode.assetName)
    }
  }, [selectedNode])

  if (!selectedNode) {
    return (
      <div className="detail-panel detail-panel--empty">
        <p>Select an item to view details</p>
      </div>
    )
  }

  const isAsset = selectedNode.nodeType === 'Asset'
  const isPortfolio = selectedNode.nodeType === 'Portfolio'

  // assetCount is -1 when the tree did not carry it, so an unknown count never offers deletion.
  const canDeletePortfolio = isPortfolio && selectedNode.assetCount === 0

  const handleDeletePortfolio = () => deletePortfolio(selectedNode.brokerName, selectedNode.portfolioName ?? '')

  const breadcrumb = isAsset
    ? `${selectedNode.ticker} · ${selectedNode.exchange} · ${selectedNode.brokerName} · ${selectedNode.portfolioName}`
    : isPortfolio
      ? selectedNode.brokerName
      : ''

  const nodeName = isAsset
    ? selectedNode.assetName ?? ''
    : isPortfolio
      ? selectedNode.portfolioName ?? ''
      : selectedNode.brokerName

  return (
    <div className="detail-panel">
      <div className="detail-panel__header">
        <div className="detail-panel__title-row">
          <span className="detail-panel__name">{nodeName}</span>
          {isAsset && (
            <Button
              appearance="subtle"
              size="small"
              icon={<CopyRegular />}
              onClick={handleCopy}
              aria-label="Copy name"
              title="Copy name"
            />
          )}
          {isAsset && (
            <Button
              appearance="primary"
              icon={<ArrowMoveRegular />}
              onClick={() => setIsMoving(true)}
              title="Move to another portfolio"
            >
              Move…
            </Button>
          )}
          {canDeletePortfolio && (
            <Button
              appearance="primary"
              icon={<DeleteRegular />}
              onClick={handleDeletePortfolio}
              title="Delete this empty portfolio"
            >
              Delete portfolio
            </Button>
          )}
          {isAsset && selectedNode.positionType && (
            <span
              className={`detail-panel__status detail-panel__status--${POSITION_TYPE_STATUS_CLASS[selectedNode.positionType]}`}
            >
              <span aria-hidden="true">●</span> {selectedNode.positionType}
            </span>
          )}
          {isAsset && selectedNode.isTrackedByBalance && (
            <Badge appearance="outline" color="informative">
              Balance
            </Badge>
          )}
        </div>
        {breadcrumb && <p className="detail-panel__breadcrumb">{breadcrumb}</p>}
        {deleteError && (
          <p className="detail-panel__error" role="alert">
            {deleteError}
          </p>
        )}
      </div>

      {isMoving && selectedNode.portfolioName && selectedNode.assetName && (
        <MoveAssetDialog
          brokerName={selectedNode.brokerName}
          portfolioName={selectedNode.portfolioName}
          assetName={selectedNode.assetName}
          scope={scope}
          offerArchive={scope === 'active'}
          onCancel={() => setIsMoving(false)}
          onMoved={(moved, archived) => {
            setIsMoving(false)
            // An archived asset has left this scope entirely - it is in the Historic Investments
            // view now - so the selection is cleared rather than pointed at a portfolio this tree
            // will no longer show. A move within the scope keeps it, pointed at where it landed.
            setSelectedNode(archived ? null : { ...selectedNode, portfolioName: moved.portfolioName })
            reload()
          }}
        />
      )}

      <PageTabList
        aria-label="Detail views"
        selectedValue={shownTab}
        onTabSelect={(_event: SelectTabEvent, data: SelectTabData) => setActiveTab(data.value as TabId)}
      >
        {tabs.map((tab) => (
          <Tab key={tab.id} value={tab.id} {...tabPanel.tabProps(tab.id)}>
            {tab.label}
          </Tab>
        ))}
      </PageTabList>

      <div className="detail-panel__content" {...tabPanel.panelProps}>
        <Suspense fallback={<LoadingState />}>
          {shownTab === 'summary' && isAsset && <AssetSummaryTab />}
          {shownTab === 'summary' && isPortfolio && <PortfolioSummaryTab />}
          {shownTab === 'summary' && !isAsset && !isPortfolio && <AggregatedSummaryTab />}
          {shownTab === 'holdings' && isPortfolio && <PortfolioHoldingsTab />}
          {shownTab === 'holdings' && hasBrokerHoldings && <BrokerHoldingsTab />}
          {shownTab === 'transactions' && (isBalanceAsset ? <BalanceTransactionsTab /> : <TransactionsTab />)}
          {shownTab === 'credits' && <CreditsTab />}
          {shownTab === 'priceHistory' && isAsset && <PriceHistoryTab />}
          {shownTab === 'realisedGains' && isAsset && <RealisedGainsTab />}
          {shownTab === 'corporateActions' && isAsset && <CorporateActionsTab focusRecordId={focusRecordId} />}
        </Suspense>
      </div>
    </div>
  )
}
