import { useSelectedNode } from '../context/SelectedNodeContext'
import { useBrokerBreakdown } from '../hooks/useBrokerBreakdown'
import ArcaPanel from './ArcaPanel'
import BrokerBreakdownCharts from './BrokerBreakdownCharts'

export default function BrokerAllocation() {
  const { scope } = useSelectedNode()
  const data = useBrokerBreakdown()

  return (
    <>
      {scope === 'active' && <ArcaPanel portfolios={data.breakdown} />}
      <BrokerBreakdownCharts {...data} />
    </>
  )
}
