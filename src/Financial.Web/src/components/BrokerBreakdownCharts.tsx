import { useId, useState } from 'react'
import { Tab } from '@fluentui/react-components'
import type { SelectTabData, SelectTabEvent } from '@fluentui/react-components'
import type { PortfolioBreakdownItemDto } from '../api/types'
import { useSelectedNode } from '../context/SelectedNodeContext'
import type { BrokerBreakdownData } from '../hooks/useBrokerBreakdown'
import { useTabPanel } from '../hooks/useTabPanel'
import { arcaBucketLabel, ARCA_BUCKET_SHORT_LABELS, NOT_IN_ARCA } from '../utils/arcaBucket'
import { groupBySegment } from '../utils/assetSegments'
import {
  groupByArcaBucket,
  sumAmounts,
  toChartEntries,
  type ArcaPortfolioGroup,
  type BreakdownAmounts,
  type BreakdownItem,
} from '../utils/brokerBreakdown'
import { formatN2 } from '../utils/formatters'
import { incompleteTotalNotice } from '../utils/holdingsTotals'
import { orMissing } from '../utils/orMissing'
import AllocationPieChart, { type AllocationBasis } from './dashboard/AllocationPieChart'
import ErrorState from './ErrorState'
import FilterTabList from './FilterTabList'
import LoadingState from './LoadingState'
import PageTabList from './PageTabList'
import './BrokerBreakdownCharts.css'

type BreakdownTab = 'overview' | 'portfolios'

const BASIS_OPTIONS: { value: AllocationBasis; label: string }[] = [
  { value: 'market', label: 'Current value' },
  { value: 'invested', label: 'Value invested' },
]

interface BreakdownPieProps {
  title: string
  items: readonly BreakdownItem[]
  basis: AllocationBasis
  headingLevel?: 'h4' | 'h5'
}

function BreakdownPie({ title, items, basis, headingLevel = 'h4' }: BreakdownPieProps) {
  const { scope } = useSelectedNode()
  return (
    <AllocationPieChart
      title={title}
      entries={toChartEntries(items)}
      headingLevel={headingLevel}
      valueLabel="Current value"
      investedLabel="Value invested"
      investedPercentageLabel="% of value invested"
      totalLabel="Total"
      showsLegend={false}
      shortPercentageHeaders
      basis={basis}
      investedOnly={scope === 'historic'}
    />
  )
}

function toAssetItems(portfolio: PortfolioBreakdownItemDto): BreakdownItem[] {
  return portfolio.assets.map((asset) => ({ ...asset, name: asset.assetName }))
}

function mergeByName(items: readonly BreakdownItem[]): BreakdownItem[] {
  const names = [...new Set(items.map((item) => item.name))]
  return names.map((name) => ({ name, ...sumAmounts(items.filter((item) => item.name === name)) }))
}

interface TabContentProps {
  groups: readonly ArcaPortfolioGroup[]
  usesArca: boolean
  basis: AllocationBasis
}

function OverviewCharts({ groups, usesArca, basis }: TabContentProps) {
  const portfolios = groups.flatMap((group) => group.portfolios)
  const assets = portfolios.flatMap((portfolio) => portfolio.assets)
  const portfolioItems = portfolios.map((portfolio) => ({
    ...portfolio,
    name: portfolio.portfolioName,
    tag: !usesArca ? undefined : portfolio.arcaBucket ? ARCA_BUCKET_SHORT_LABELS[portfolio.arcaBucket] : NOT_IN_ARCA,
  }))

  return (
    <div className="broker-breakdown__overview">
      <div className="bordered-section">
        <BreakdownPie title="All assets" items={mergeByName(portfolios.flatMap(toAssetItems))} basis={basis} />
      </div>
      {assets.some((asset) => asset.segment) && (
        <div className="bordered-section">
          <BreakdownPie
            title="By segment"
            items={groupBySegment(assets).map((segment) => ({ name: segment.name, ...sumAmounts(segment.items) }))}
            basis={basis}
          />
        </div>
      )}
      <div className="bordered-section">
        <BreakdownPie title="Portfolio breakdown" items={portfolioItems} basis={basis} />
      </div>
    </div>
  )
}

function GroupTotals({ totals }: { totals: BreakdownAmounts }) {
  return (
    <p className="broker-breakdown__group-totals">
      Current value <strong>{orMissing(totals.marketValue, formatN2)}</strong>
      {' · '}
      Value invested <strong>{formatN2(totals.totalInvested)}</strong>
    </p>
  )
}

function ArcaGroup({ group, basis }: { group: ArcaPortfolioGroup; basis: AllocationBasis }) {
  const headingId = useId()
  return (
    <section className="bordered-section broker-breakdown__group" aria-labelledby={headingId}>
      <div className="broker-breakdown__group-header">
        <h4 id={headingId} className="broker-breakdown__group-heading">
          {arcaBucketLabel(group.bucket)}
        </h4>
        <GroupTotals totals={sumAmounts(group.portfolios)} />
      </div>
      <PortfolioGrid portfolios={group.portfolios} basis={basis} headingLevel="h5" />
    </section>
  )
}

interface PortfolioGridProps {
  portfolios: readonly PortfolioBreakdownItemDto[]
  basis: AllocationBasis
  headingLevel: 'h4' | 'h5'
}

function PortfolioGrid({ portfolios, basis, headingLevel }: PortfolioGridProps) {
  return (
    <div className="broker-breakdown__grid">
      {portfolios.map((portfolio) => (
        <BreakdownPie
          key={portfolio.portfolioName}
          title={portfolio.portfolioName}
          items={toAssetItems(portfolio)}
          basis={basis}
          headingLevel={headingLevel}
        />
      ))}
    </div>
  )
}

function PortfolioCharts({ groups, usesArca, basis }: TabContentProps) {
  if (!usesArca) {
    return <PortfolioGrid portfolios={groups.flatMap((group) => group.portfolios)} basis={basis} headingLevel="h4" />
  }
  return (
    <div className="broker-breakdown__groups">
      {groups.map((group) => (
        <ArcaGroup key={group.bucket ?? NOT_IN_ARCA} group={group} basis={basis} />
      ))}
    </div>
  )
}

export default function BrokerBreakdownCharts({ breakdown, isLoading, error, retry }: BrokerBreakdownData) {
  const { scope } = useSelectedNode()
  const [activeTab, setActiveTab] = useState<BreakdownTab>('overview')
  const [chosenBasis, setChosenBasis] = useState<AllocationBasis>('market')
  const tabPanel = useTabPanel(activeTab)
  const headingId = useId()

  if (isLoading) {
    return <LoadingState />
  }

  if (error) {
    return <ErrorState message={error} onRetry={retry} />
  }

  if (!breakdown) {
    return null
  }

  if (breakdown.length === 0) {
    return <p className="broker-breakdown__empty">No portfolios to display.</p>
  }

  const isActive = scope === 'active'
  const basis = isActive ? chosenBasis : 'invested'
  const usesArca = isActive && breakdown.some((portfolio) => portfolio.arcaBucket)
  const groups: ArcaPortfolioGroup[] = usesArca ? groupByArcaBucket(breakdown) : [{ bucket: null, portfolios: breakdown }]
  const assets = breakdown.flatMap((portfolio) => portfolio.assets)
  const notice = isActive && incompleteTotalNotice({
    holdingCount: assets.length,
    unvaluedHoldingCount: assets.filter((asset) => asset.marketValue === null).length,
  })

  return (
    <section className="bordered-section broker-breakdown" aria-labelledby={headingId}>
      <h3 id={headingId} className="broker-breakdown__heading">Allocation charts</h3>
      {isActive && (
        <FilterTabList label="Charts show:" options={BASIS_OPTIONS} selected={chosenBasis} onSelect={setChosenBasis} />
      )}
      {notice && <p className="broker-breakdown__notice" role="status">{notice}</p>}
      <PageTabList
        aria-label="Allocation charts"
        selectedValue={activeTab}
        onTabSelect={(_event: SelectTabEvent, data: SelectTabData) => setActiveTab(data.value as BreakdownTab)}
      >
        <Tab value="overview" {...tabPanel.tabProps('overview')}>Overview</Tab>
        <Tab value="portfolios" {...tabPanel.tabProps('portfolios')}>{usesArca ? 'By ARCA and portfolio' : 'By portfolio'}</Tab>
      </PageTabList>
      <div {...tabPanel.panelProps}>
        {activeTab === 'overview'
          ? <OverviewCharts groups={groups} usesArca={usesArca} basis={basis} />
          : <PortfolioCharts groups={groups} usesArca={usesArca} basis={basis} />}
      </div>
    </section>
  )
}
