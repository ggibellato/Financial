import { useRef, useState } from 'react'
import { flushSync } from 'react-dom'
import { useSelectedNode } from '../context/SelectedNodeContext'
import { useBrokerBreakdown } from '../hooks/useBrokerBreakdown'
import { ARCA_BUCKET_ORDER, type ArcaBucket } from '../utils/arcaBucket'
import ArcaPanel from './ArcaPanel'
import BrokerBreakdownCharts, { type BreakdownTab } from './BrokerBreakdownCharts'
import './BrokerAllocation.css'

export default function BrokerAllocation() {
  const { scope } = useSelectedNode()
  const data = useBrokerBreakdown()
  const [chosenTab, setChosenTab] = useState<BreakdownTab>('overview')
  const chartsHeadingRef = useRef<HTMLHeadingElement>(null)

  const openBucket = ARCA_BUCKET_ORDER.find((bucket) => bucket === chosenTab) ?? null

  const showBucket = (bucket: ArcaBucket) => {
    flushSync(() => setChosenTab(bucket))
    chartsHeadingRef.current?.focus({ preventScroll: true })
    chartsHeadingRef.current?.scrollIntoView({ block: 'start' })
  }

  return (
    <div className="broker-allocation">
      {scope === 'active' && <ArcaPanel portfolios={data.breakdown} openBucket={openBucket} onOpenBucket={showBucket} />}
      <BrokerBreakdownCharts {...data} chosenTab={chosenTab} onChooseTab={setChosenTab} headingRef={chartsHeadingRef} />
    </div>
  )
}
