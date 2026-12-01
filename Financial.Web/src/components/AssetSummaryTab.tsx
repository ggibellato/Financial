import { useId, type ReactNode } from 'react'
import { Button } from '@fluentui/react-components'
import { ArrowSyncRegular } from '@fluentui/react-icons'
import type { AssetDetailsDto, AssetPriceDto, InvestmentScope } from '../api/types'
import ErrorState from './ErrorState'
import LoadingState from './LoadingState'
import PriceBadge from './PriceBadge'
import { useAssetSummary } from '../hooks/useAssetSummary'
import { useSelectedNode } from '../context/SelectedNodeContext'
import { useVisuallyHiddenStyles } from '../styles/visuallyHidden'
import {
  formatDateTime,
  formatN2,
  formatN8,
  formatPercentFraction,
  formatPercentN2,
  formatShortDateUtc,
  formatSignedN2,
  formatSignedPercentN2,
  signClass,
  inCurrency,
} from '../utils/formatters'
import { orMissing } from '../utils/orMissing'
import { acceptsAdministratorCnpj, acceptsCnpj, formatCnpj } from '../utils/cnpj'
import {
  CVM_PRICE_MEANING,
  isLiveCvmPrice,
  isSavedPriceFallback,
  lastSavedMeaning,
  priceFetchIssueMessage,
  staleMeaning,
  unavailableMeaning,
} from '../utils/priceStatus'
import { netFlowsNote } from '../utils/balanceSummary'
import MissingValue from './MissingValue'
import './AssetSummaryTab.css'

const MANUAL_PRICE_MEANING = 'This price was entered manually, not fetched live.'
const VALUE_CLASS = 'asset-summary__value'

/** A live quote carries a time of day; a price read from Price History carries only a date, and
 * is read as UTC so the reader's time zone cannot shift it onto the previous day. */
function formatAsOf(price: AssetPriceDto | null): ReactNode {
  if (!price) return <MissingValue />
  if (price.asOf) return formatDateTime(price.asOf)
  if (price.asOfDate) return formatShortDateUtc(price.asOfDate)
  return <MissingValue />
}

function formatPercentPoints(percent: number): string {
  return formatPercentFraction(percent / 100)
}

function signedClass(value: number | null): string | undefined {
  return value === null || value === 0 ? undefined : signClass(value, VALUE_CLASS)
}

interface FieldProps {
  label: string
  children: ReactNode
  valueClassName?: string
  full?: boolean
}

function Field({ label, children, valueClassName, full = false }: FieldProps) {
  return (
    <div className={full ? 'asset-summary__field asset-summary__field--full' : 'asset-summary__field'}>
      <dt className="asset-summary__label">{label}</dt>
      <dd className={valueClassName ? `${VALUE_CLASS} ${valueClassName}` : VALUE_CLASS}>{children}</dd>
    </div>
  )
}

interface SummarySectionProps {
  title: string
  action?: ReactNode
  children: ReactNode
}

function SummarySection({ title, action, children }: SummarySectionProps) {
  const titleId = useId()
  return (
    <section className="asset-summary__group" aria-labelledby={titleId}>
      <div className="asset-summary__section-header">
        <h3 id={titleId} className="asset-summary__section-title">
          {title}
        </h3>
        {action}
      </div>
      {children}
    </section>
  )
}

function IdentityFields({ asset }: { asset: AssetDetailsDto }) {
  return (
    <>
      <Field label="ISIN">{asset.isin || <MissingValue label="None" />}</Field>
      {acceptsCnpj(asset.country) && <Field label="CNPJ">{orMissing(asset.cnpj, formatCnpj, 'None')}</Field>}
      {acceptsAdministratorCnpj(asset.country, asset.class) && (
        <Field label="Administrator CNPJ">{orMissing(asset.administratorCnpj, formatCnpj, 'None')}</Field>
      )}
      <Field label="Country">{asset.country}</Field>
      <Field label="Tax jurisdiction">
        {asset.taxJurisdictions.length > 0 ? asset.taxJurisdictions.join(', ') : <MissingValue label="None" />}
      </Field>
      <Field label="Local type">{asset.localTypeCode || <MissingValue label="None" />}</Field>
      <Field label="Asset class">{asset.class}</Field>
    </>
  )
}

const NOT_APPLICABLE = 'Not applicable'
const NO_BALANCE_RECORDED = 'No balance recorded'

const signedAmount = (value: number | null) => orMissing(value, formatSignedN2)
const signedPercent = (points: number) => (points === 0 ? formatPercentN2(0) : formatSignedPercentN2(points))
const signedPercentPoints = (value: number | null) => orMissing(value, signedPercent)
const signedFraction = (value: number | null) => orMissing(value, (fraction) => signedPercent(fraction * 100))

interface BalanceHoldingSummaryProps {
  asset: AssetDetailsDto
  scope: InvestmentScope
  showCurrentSection: boolean
  portfolioWeight: number | null
}

function BalanceHoldingSummary({ asset, scope, showCurrentSection, portfolioWeight }: BalanceHoldingSummaryProps) {
  const withCurrency = (label: string) => inCurrency(label, asset.currency)
  const showsCurrent = scope === 'active' && showCurrentSection
  const hasNoBalance = asset.marketStatus === 'Unavailable'
  const note = netFlowsNote(asset.priceAsOfDate, asset.netFlowsSinceBalance, asset.currency)

  return (
    <div className="asset-summary">
      <dl className="asset-summary__grid">
        <Field label="Tracked by">Balance</Field>
        <Field label="Quantity">{NOT_APPLICABLE}</Field>
        <Field label={withCurrency('Average price')}>{NOT_APPLICABLE}</Field>
        <IdentityFields asset={asset} />
      </dl>

      <dl className="asset-summary__grid asset-summary__group">
        <Field label={withCurrency('Total deposited')}>{formatN2(asset.totalBought)}</Field>
        <Field label={withCurrency('Total withdrawn')}>{formatN2(asset.totalSold)}</Field>
      </dl>

      <SummarySection title="Realised">
        <dl className="asset-summary__grid">
          <Field label={withCurrency('Realised gain')} valueClassName={signedClass(asset.realisedGainGross)}>
            {signedAmount(asset.realisedGainGross)}
          </Field>
          <Field label={withCurrency('Realised net of IR')} valueClassName={signedClass(asset.realisedGainLossSharesOnly)}>
            {signedAmount(asset.realisedGainLossSharesOnly)}
          </Field>
          {!showsCurrent && (
            <Field label="XIRR" valueClassName={signedClass(asset.totalReturn)}>
              {signedFraction(asset.totalReturn)}
            </Field>
          )}
          {scope === 'historic' && <Field label="Portfolio weight">{orMissing(portfolioWeight, formatPercentPoints)}</Field>}
        </dl>
      </SummarySection>

      {showsCurrent && (
        <SummarySection title="Current">
          <dl className="asset-summary__grid">
            <Field label={withCurrency('Current price')}>{NOT_APPLICABLE}</Field>
            <Field label={withCurrency('Current value')}>
              {hasNoBalance ? <MissingValue label={NO_BALANCE_RECORDED} /> : orMissing(asset.marketValue, formatN2)}
              {note && (
                <span className="asset-summary__note">
                  {note.lead} <strong>{note.amount}</strong> {note.trail}
                </span>
              )}
            </Field>
            <Field label="Balance as of">
              {hasNoBalance ? NO_BALANCE_RECORDED : orMissing(asset.priceAsOfDate, formatShortDateUtc)}
              {asset.marketStatus === 'Stale' && (
                <PriceBadge abbreviation="Stale" meaning={staleMeaning(asset)} className="asset-summary__badge" />
              )}
            </Field>
            <Field label={withCurrency('Invested')}>{formatN2(asset.costOfUnitsHeld)}</Field>
            <Field label={withCurrency('Unrealised gain')} valueClassName={signedClass(asset.unrealisedGain)}>
              {signedAmount(asset.unrealisedGain)}
            </Field>
            <Field label="Result %" valueClassName={signedClass(asset.resultPercent)}>
              {signedPercentPoints(asset.resultPercent)}
            </Field>
            <Field label="XIRR" valueClassName={signedClass(asset.priceOnlyReturn)}>
              {signedFraction(asset.priceOnlyReturn)}
            </Field>
          </dl>
        </SummarySection>
      )}
    </div>
  )
}

export default function AssetSummaryTab() {
  const { scope } = useSelectedNode()
  const hidden = useVisuallyHiddenStyles()
  const {
    asset,
    isLoadingAsset,
    assetError,
    retryAsset,
    price,
    isLoadingPrice,
    priceError,
    canRefresh,
    refresh,
    showCurrentSection,
    portfolioWeight,
  } = useAssetSummary()

  if (isLoadingAsset) {
    return <LoadingState />
  }

  if (assetError) {
    return <ErrorState message={assetError} onRetry={retryAsset} />
  }

  if (!asset) {
    return null
  }

  if (asset.isTrackedByBalance) {
    return <BalanceHoldingSummary asset={asset} scope={scope} showCurrentSection={showCurrentSection} portfolioWeight={portfolioWeight} />
  }

  const withCurrency = (label: string) => inCurrency(label, asset.currency)
  const marketValue = asset.marketValue
  const totalCurrentPlusCredits = marketValue === null ? null : marketValue + asset.totalCredits
  const { resultPercent, resultWithCreditsPercent } = asset
  const xirr = asset.priceOnlyReturn
  const xirrWithCredits = asset.totalReturn
  const shownPrice = isLoadingPrice ? null : price
  const pricedValue = shownPrice?.marketStatus === 'Unavailable' ? null : shownPrice
  const fetchIssueMessage = shownPrice && !priceError ? priceFetchIssueMessage(shownPrice, asset.cnpj) : null

  return (
    <div className="asset-summary">
      <dl className="asset-summary__grid">
        <Field label="Quantity">{orMissing(asset.quantity, formatN8)}</Field>
        <Field label={withCurrency('Average price')}>{orMissing(asset.averagePrice, formatN2)}</Field>
        <IdentityFields asset={asset} />
      </dl>

      <dl className="asset-summary__grid asset-summary__group">
        <Field label={withCurrency('Total bought')}>{formatN2(asset.totalBought)}</Field>
        <Field label={withCurrency('Total sold')}>{formatN2(asset.totalSold)}</Field>
        <Field label={withCurrency('Total credits')} full>
          {formatN2(asset.totalCredits)}
        </Field>
      </dl>

      {scope === 'historic' && (
        <SummarySection title="Realised">
          <dl className="asset-summary__grid">
            <Field label={withCurrency('Realised gain/loss')} valueClassName={signedClass(asset.realisedGainLoss)}>
              {formatN2(asset.realisedGainLoss)}
            </Field>
            <Field label={withCurrency('Realised (shares only)')} valueClassName={signedClass(asset.realisedGainLossSharesOnly)}>
              {formatN2(asset.realisedGainLossSharesOnly)}
            </Field>
            <Field label="XIRR with credits" valueClassName={signedClass(xirrWithCredits)}>
              {orMissing(xirrWithCredits, formatPercentFraction)}
            </Field>
            <Field label="XIRR (shares only)" valueClassName={signedClass(xirr)}>
              {orMissing(xirr, formatPercentFraction)}
            </Field>
            <Field label="Portfolio weight">{orMissing(portfolioWeight, formatPercentPoints)}</Field>
          </dl>
        </SummarySection>
      )}

      {scope === 'active' && showCurrentSection && (
        <SummarySection
          title="Current"
          action={
            <Button appearance="primary" icon={<ArrowSyncRegular />} onClick={refresh} disabledFocusable={!canRefresh}>
              Refresh price
            </Button>
          }
        >
          <p className={hidden.visuallyHidden} role="status">
            {isLoadingPrice ? 'Loading the current price.' : (fetchIssueMessage ?? '')}
          </p>
          <dl className="asset-summary__grid">
            <Field label={withCurrency('Current price')}>
              {isLoadingPrice ? <MissingValue label="Loading" /> : orMissing(pricedValue, (current) => formatN2(current.price))}
              {shownPrice?.isManual && (
                <PriceBadge abbreviation="Manual" meaning={MANUAL_PRICE_MEANING} className="asset-summary__badge" />
              )}
              {shownPrice && isLiveCvmPrice(shownPrice) && (
                <PriceBadge abbreviation="CVM" meaning={CVM_PRICE_MEANING} className="asset-summary__badge" />
              )}
              {shownPrice?.asOfDate && isSavedPriceFallback(shownPrice) && (
                <PriceBadge
                  abbreviation="Last saved"
                  meaning={lastSavedMeaning(shownPrice.asOfDate)}
                  className="asset-summary__badge"
                />
              )}
            </Field>
            <Field label="As of">
              {isLoadingPrice ? <MissingValue label="Loading" /> : formatAsOf(price)}
              {!isLoadingPrice && asset.marketStatus === 'Stale' && (
                <PriceBadge abbreviation="Stale" meaning={staleMeaning(asset)} className="asset-summary__badge" />
              )}
              {!isLoadingPrice && asset.marketStatus === 'Unavailable' && (
                <PriceBadge abbreviation="Unavailable" meaning={unavailableMeaning(asset)} className="asset-summary__badge" />
              )}
            </Field>

            {!isLoadingPrice && (
              <>
                <Field label={withCurrency('Total current value')}>{orMissing(marketValue, formatN2)}</Field>
                <Field label="Result %" valueClassName={signedClass(resultPercent)}>
                  {orMissing(resultPercent, formatPercentPoints)}
                </Field>
                <Field label={withCurrency('Total current + credits')}>{orMissing(totalCurrentPlusCredits, formatN2)}</Field>
                <Field label="Result % with credits" valueClassName={signedClass(resultWithCreditsPercent)}>
                  {orMissing(resultWithCreditsPercent, formatPercentPoints)}
                </Field>
                <Field label="XIRR (shares only)" valueClassName={signedClass(xirr)}>
                  {orMissing(xirr, formatPercentFraction)}
                </Field>
                <Field label="XIRR with credits" valueClassName={signedClass(xirrWithCredits)}>
                  {orMissing(xirrWithCredits, formatPercentFraction)}
                </Field>
              </>
            )}

            {priceError && (
              <Field label="Status" valueClassName="asset-summary__value--error" full>
                <span role="alert">{priceError} Select Refresh price to try again.</span>
              </Field>
            )}
            {fetchIssueMessage && (
              <Field label="Status" full>
                {fetchIssueMessage}
              </Field>
            )}
          </dl>
        </SummarySection>
      )}
    </div>
  )
}
