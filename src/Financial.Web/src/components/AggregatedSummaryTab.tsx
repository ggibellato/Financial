import ArcaPanel from './ArcaPanel'
import BrokerBreakdownCharts from './BrokerBreakdownCharts'
import ErrorState from './ErrorState'
import LoadingState from './LoadingState'
import { useAggregatedSummary } from '../hooks/useAggregatedSummary'
import { useSelectedNode } from '../context/SelectedNodeContext'
import { formatN2, formatPercentFraction, signClass } from '../utils/formatters'
import { orMissing } from '../utils/orMissing'
import type { AggregatedSummaryDto } from '../api/types'
import './AggregatedSummaryTab.css'

function incompleteValuationMessage(summary: AggregatedSummaryDto): string | null {
  if (summary.unvaluedHoldingCount === 0) return null
  return summary.marketValue === null
    ? `None of the ${summary.holdingCount} holdings could be valued; returns are withheld.`
    : `${summary.unvaluedHoldingCount} of ${summary.holdingCount} holdings could not be valued; the total is incomplete and returns are withheld.`
}

export function AggregatedSummaryView({ summary, retry }: { summary: AggregatedSummaryDto; retry: () => void }) {
  const { selectedNode, scope } = useSelectedNode()
  const isBroker = selectedNode?.nodeType === 'Broker'
  const incompleteMessage = incompleteValuationMessage(summary)

  return (
    <div className="aggregated-summary">
      <section className="bordered-section" aria-label="Totals">
        <div className="aggregated-summary__grid">
          <div className="aggregated-summary__field">
            <span className="aggregated-summary__label">Total bought</span>
            <span className="aggregated-summary__value aggregated-summary__value--green">
              {formatN2(summary.totalBought)}
            </span>
          </div>
          <div className="aggregated-summary__field">
            <span className="aggregated-summary__label">Total sold</span>
            <span className="aggregated-summary__value aggregated-summary__value--red">
              {formatN2(summary.totalSold)}
            </span>
          </div>
          <div className="aggregated-summary__field">
            <span className="aggregated-summary__label">Total credits</span>
            <span className="aggregated-summary__value aggregated-summary__value--blue">
              {formatN2(summary.totalCredits)}
            </span>
          </div>
          <div className="aggregated-summary__field">
            <span className="aggregated-summary__label">Total invested</span>
            <span className={`aggregated-summary__value ${signClass(summary.totalInvested, 'aggregated-summary__value')}`}>
              {formatN2(summary.totalInvested)}
            </span>
          </div>
          <div className="aggregated-summary__field">
            <span className="aggregated-summary__label">Market value</span>
            <span className="aggregated-summary__value">
              {orMissing(summary.marketValue, formatN2)}
            </span>
          </div>
          <div className="aggregated-summary__field">
            <span className="aggregated-summary__label">Price-only return</span>
            <span
              className={`aggregated-summary__value ${summary.priceOnlyReturn === null ? '' : signClass(summary.priceOnlyReturn, 'aggregated-summary__value')}`}
            >
              {orMissing(summary.priceOnlyReturn, formatPercentFraction)}
            </span>
          </div>
          <div className="aggregated-summary__field">
            <span className="aggregated-summary__label">Total return (gross)</span>
            <span
              className={`aggregated-summary__value ${summary.totalReturn === null ? '' : signClass(summary.totalReturn, 'aggregated-summary__value')}`}
            >
              {orMissing(summary.totalReturn, formatPercentFraction)}
            </span>
          </div>
          <div className="aggregated-summary__field">
            <span className="aggregated-summary__label">Total return (net of tax)</span>
            <span
              className={`aggregated-summary__value ${summary.totalReturnNetOfTax === null ? '' : signClass(summary.totalReturnNetOfTax, 'aggregated-summary__value')}`}
            >
              {orMissing(summary.totalReturnNetOfTax, formatPercentFraction)}
            </span>
          </div>
        </div>
        {incompleteMessage && (
          <p className="aggregated-summary__incomplete-notice" role="status">
            {incompleteMessage}
          </p>
        )}
      </section>
      {!summary.isReportingCurrencyEnabled ? null : summary.isReportingCurrencyUnavailable ? (
        <ErrorState
          message={`Converted totals unavailable — showing native-currency figures only.`}
          onRetry={retry}
        />
      ) : (
        <div className="bordered-section">
          <h3 className="aggregated-summary__converted-heading">Converted to {summary.reportingCurrency}</h3>
          {summary.isPartial && (
            <p className="aggregated-summary__partial-notice" role="status">
              Some figures could not be converted to {summary.reportingCurrency} — showing a partial total.
            </p>
          )}
          <div className="aggregated-summary__grid">
            <div className="aggregated-summary__field">
              <span className="aggregated-summary__label">Market value (converted to {summary.reportingCurrency})</span>
              <span className="aggregated-summary__value">{orMissing(summary.convertedMarketValue, formatN2)}</span>
            </div>
            <div className="aggregated-summary__field">
              <span className="aggregated-summary__label">Invested (converted to {summary.reportingCurrency})</span>
              <span
                className={`aggregated-summary__value ${summary.convertedInvested === null ? '' : signClass(summary.convertedInvested, 'aggregated-summary__value')}`}
              >
                {orMissing(summary.convertedInvested, formatN2)}
              </span>
            </div>
            <div className="aggregated-summary__field">
              <span className="aggregated-summary__label">Unrealised gain/loss (converted to {summary.reportingCurrency})</span>
              <span
                className={`aggregated-summary__value ${summary.convertedUnrealisedGainLoss === null ? '' : signClass(summary.convertedUnrealisedGainLoss, 'aggregated-summary__value')}`}
              >
                {orMissing(summary.convertedUnrealisedGainLoss, formatN2)}
              </span>
            </div>
            <div className="aggregated-summary__field">
              <span className="aggregated-summary__label">Total return (converted to {summary.reportingCurrency})</span>
              <span
                className={`aggregated-summary__value ${summary.convertedTotalReturn === null ? '' : signClass(summary.convertedTotalReturn, 'aggregated-summary__value')}`}
              >
                {orMissing(summary.convertedTotalReturn, formatPercentFraction)}
              </span>
            </div>
            <div className="aggregated-summary__field">
              <span className="aggregated-summary__label">Total return net of tax (converted to {summary.reportingCurrency})</span>
              <span
                className={`aggregated-summary__value ${summary.convertedTotalReturnNetOfTax === null ? '' : signClass(summary.convertedTotalReturnNetOfTax, 'aggregated-summary__value')}`}
              >
                {orMissing(summary.convertedTotalReturnNetOfTax, formatPercentFraction)}
              </span>
            </div>
          </div>
        </div>
      )}
      {isBroker && scope === 'active' && <ArcaPanel />}
      {isBroker && <BrokerBreakdownCharts />}
    </div>
  )
}

export default function AggregatedSummaryTab() {
  const { summary, isLoading, error, retry } = useAggregatedSummary()

  if (isLoading) {
    return <LoadingState />
  }

  if (error) {
    return <ErrorState message={error} onRetry={retry} />
  }

  if (!summary) {
    return null
  }

  return <AggregatedSummaryView summary={summary} retry={retry} />
}
