import { fireEvent, render, screen, within } from '../../test/renderWithFluent'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { pinDate } from '../../test-utils/pinDate'
import type { AssetSummaryData } from '../../hooks/useAssetSummary'
import type { AssetDetailsDto, AssetPriceDto, InvestmentScope } from '../../api/types'
import { SelectedNodeProvider } from '../../context/SelectedNodeContext'
import AssetSummaryTab from '../AssetSummaryTab'

function renderAssetSummaryTab(scope: InvestmentScope = 'active') {
  return render(
    <SelectedNodeProvider scope={scope}>
      <AssetSummaryTab />
    </SelectedNodeProvider>,
  )
}

const mockRefresh = vi.fn()
const mockRetryAsset = vi.fn()

const mockHookValue: AssetSummaryData = {
  asset: null,
  isLoadingAsset: false,
  assetError: null,
  retryAsset: mockRetryAsset,
  price: null,
  isLoadingPrice: false,
  priceError: null,
  canRefresh: true,
  refresh: mockRefresh,
  showCurrentSection: false,
  portfolioWeight: null,
}

vi.mock('../../hooks/useAssetSummary', () => ({
  useAssetSummary: () => mockHookValue,
}))

const ASSET: AssetDetailsDto = {
  name: 'KLBN4',
  brokerName: 'XPI',
  portfolioName: 'Acoes',
  ticker: 'KLBN4',
  isin: 'BRKLBN',
  cnpj: null,
  exchange: 'BVMF',
  currency: '',
  country: 'BR',
  localTypeCode: 'ON',
  class: 'Equity',
  valuationMethod: 'Unspecified',
  isTrackedByBalance: false,
  isPricedFromCvm: false,
  canRecalculateQuotas: false,
  incomePolicy: 'Unknown',
  quantity: 100,
  averagePrice: 20,
  averageSellPrice: null,
  positionType: 'Long',
  totalBought: 2000,
  totalSold: 500,
  totalCredits: 50,
  realisedGainLoss: 75,
  realisedGainLossSharesOnly: 25,
  marketValue: null,
  costOfUnitsHeld: 2000,
  unrealisedGain: null,
  resultPercent: null,
  resultWithCreditsPercent: null,
  priceAsOfDate: null,
  marketStatus: 'Current',
  priceOnlyReturn: null,
  totalReturn: null,
  transactions: [],
  credits: [],
  priceSnapshots: [],
  realisedGains: [],
  costBasisMethod: 'AverageCost',
  taxJurisdictions: ['BR'],
  realisedGainGross: null,
  netFlowsSinceBalance: null,
}

const PRICE: AssetPriceDto = {
  exchange: 'BVMF',
  ticker: 'KLBN4',
  name: 'Klabin',
  price: 25,
  asOf: '2026-06-26T10:00:00',
  asOfDate: null,
  isManual: false,
  marketStatus: 'Current',
  source: 'Unknown',
  sourceReference: null,
  fetchIssue: null,
  fetchIssueSource: null,
}

function setMock(overrides: Partial<AssetSummaryData>) {
  Object.assign(mockHookValue, overrides)
}

describe('AssetSummaryTab', () => {
  beforeEach(() => {
    mockRefresh.mockReset()
    mockRetryAsset.mockReset()
    Object.assign(mockHookValue, {
      asset: null,
      isLoadingAsset: false,
      assetError: null,
      price: null,
      isLoadingPrice: false,
      priceError: null,
      canRefresh: true,
      showCurrentSection: false,
    })
  })

  it('renders_loading_indicator_while_asset_loads', () => {
    setMock({ isLoadingAsset: true })
    renderAssetSummaryTab()
    expect(screen.getByText('Loading…')).toBeInTheDocument()
  })

  it('asks_for_an_asset_when_none_is_loaded', () => {
    setMock({ asset: null })
    renderAssetSummaryTab()
    expect(screen.getByText('Select an asset to see its summary.')).toBeInTheDocument()
  })

  it('renders_error_state_with_retry_on_asset_failure', () => {
    setMock({ assetError: 'Unable to load asset details.' })
    renderAssetSummaryTab()
    expect(screen.getByText('Unable to load asset details.')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Try again' })).toBeInTheDocument()
  })

  it('renders_all_metadata_fields', () => {
    setMock({ asset: ASSET, showCurrentSection: false })
    renderAssetSummaryTab()
    expect(screen.getByText('Quantity')).toBeInTheDocument()
    expect(screen.getByText('Average price')).toBeInTheDocument()
    expect(screen.getByText('ISIN')).toBeInTheDocument()
    expect(screen.getByText('Local type')).toBeInTheDocument()
    expect(screen.getByText('Asset class')).toBeInTheDocument()
    expect(screen.getByText('Country').nextElementSibling).toHaveTextContent('BR')
    expect(screen.getByText('Equity')).toBeInTheDocument()
  })

  it('[AC P69-F06-brazilian-cnpj-identifiers-03] renders_the_cnpj_masked_for_a_brazilian_fii', () => {
    setMock({ asset: { ...ASSET, class: 'RealEstate', cnpj: '11222333000181' } })
    renderAssetSummaryTab()
    expect(screen.getByText('CNPJ').nextElementSibling).toHaveTextContent('11.222.333/0001-81')
  })

  it('[AC P73-F01-remove-the-administrator-cnpj-field-01] shows_no_administrator_cnpj_for_a_brazilian_fii', () => {
    setMock({ asset: { ...ASSET, class: 'RealEstate', cnpj: '11222333000181' } })
    renderAssetSummaryTab()
    expect(screen.getByText('CNPJ')).toBeInTheDocument()
    expect(screen.queryByText('Administrator CNPJ')).not.toBeInTheDocument()
  })

  it('renders_none_for_a_brazilian_asset_without_a_cnpj', () => {
    setMock({ asset: { ...ASSET, class: 'Fund' } })
    renderAssetSummaryTab()
    expect(within(screen.getByText('CNPJ').nextElementSibling as HTMLElement).getByRole('img', { name: 'None' })).toBeInTheDocument()
  })

  it('hides_the_cnpj_for_non_brazilian_assets', () => {
    setMock({ asset: { ...ASSET, country: 'UK', class: 'Fund' } })
    renderAssetSummaryTab()
    expect(screen.queryByText('CNPJ')).not.toBeInTheDocument()
  })

  it('[AC P51-F04-react-tax-reporting-06] renders_tax_jurisdictions_joined_by_comma', () => {
    setMock({ asset: { ...ASSET, taxJurisdictions: ['BR', 'UK'] } })
    renderAssetSummaryTab()
    expect(screen.getByText('Tax jurisdiction').nextElementSibling).toHaveTextContent('BR, UK')
  })

  it('renders_em_dash_when_asset_has_no_tax_jurisdictions_yet', () => {
    setMock({ asset: { ...ASSET, taxJurisdictions: [] } })
    renderAssetSummaryTab()
    expect(screen.getByText('Tax jurisdiction').nextElementSibling).toHaveTextContent('—')
  })

  it.each(['Total bought', 'Total sold', 'Total credits'])('renders_%s_without_a_gain_or_loss_colour', (label) => {
    setMock({ asset: ASSET })
    renderAssetSummaryTab()
    expect(screen.getByText(label).nextElementSibling?.className).toBe('asset-summary__value')
  })

  it('names_the_currency_of_each_money_figure', () => {
    setMock({ asset: { ...ASSET, currency: 'BRL', marketValue: 2500 }, price: PRICE, showCurrentSection: true })
    renderAssetSummaryTab()

    for (const label of ['Average price', 'Total bought', 'Total sold', 'Total credits', 'Current price', 'Total current value', 'Total current + credits']) {
      expect(screen.getByText(`${label} (BRL)`)).toBeInTheDocument()
    }
    expect(screen.getByText('Quantity')).toBeInTheDocument()
    expect(screen.getByText('Result %')).toBeInTheDocument()
  })

  it('groups_each_label_with_its_value_and_titles_the_current_section_as_a_heading', () => {
    setMock({ asset: ASSET, price: PRICE, showCurrentSection: true })
    renderAssetSummaryTab()

    expect(screen.getByText('Quantity').tagName).toBe('DT')
    expect(screen.getByText('Quantity').nextElementSibling?.tagName).toBe('DD')
    expect(screen.getByRole('heading', { name: 'Current', level: 3 })).toBeInTheDocument()
    expect(screen.getByRole('region', { name: 'Current' })).toBeInTheDocument()
  })

  it('announces_while_the_current_price_loads', () => {
    setMock({ asset: ASSET, showCurrentSection: true, isLoadingPrice: true, canRefresh: false })
    renderAssetSummaryTab()

    expect(screen.getByRole('status')).toHaveTextContent('Loading the current price.')
  })

  it('renders_current_section_when_quantity_and_price_nonzero', () => {
    setMock({
      asset: { ...ASSET, marketValue: 2500, unrealisedGain: 500 },
      price: PRICE,
      showCurrentSection: true,
    })
    renderAssetSummaryTab()
    expect(screen.getByText('Current')).toBeInTheDocument()
    expect(screen.getByText('Current price')).toBeInTheDocument()
    expect(screen.getByText('As of')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Refresh price' })).toBeInTheDocument()
  })

  it('renders_manual_badge_when_price_is_manual', () => {
    setMock({
      asset: ASSET,
      price: { ...PRICE, isManual: true },
      showCurrentSection: true,
    })
    renderAssetSummaryTab()
    expect(screen.getByText('Current price').nextElementSibling?.textContent).toBe('25.00 (Manual) This price was entered manually, not fetched live.')
  })

  describe('CVM fetch status', () => {
    const CVM_FUND = { ...ASSET, class: 'Fund' as const, cnpj: '11222333000181' }
    const CVM_PRICE: AssetPriceDto = { ...PRICE, price: 3.48, asOf: null, asOfDate: '2026-11-26', source: 'Cvm' }

    function fieldText(label: string) {
      return screen.getByText(label).nextElementSibling?.textContent
    }

    function expectIssueStatus(message: string) {
      expect(screen.getByRole('status')).toHaveTextContent(message)
      expect(fieldText('Status')).toBe(message)
    }

    it('shows the CVM badge for a live CVM quote', () => {
      setMock({ asset: CVM_FUND, price: CVM_PRICE, showCurrentSection: true })
      renderAssetSummaryTab()
      expect(fieldText('Current price')).toBe('3.48 (CVM) Daily quota value published by CVM.')
      expect(screen.queryByText('Status')).not.toBeInTheDocument()
      expect(screen.getByRole('status')).toBeEmptyDOMElement()
    })

    it("[AC P69-F07-cvm-daily-quota-price-source-10] shows Last saved and the status when CVM can't be reached", () => {
      setMock({
        asset: CVM_FUND,
        price: { ...CVM_PRICE, asOfDate: '2026-11-24', marketStatus: 'Stale', fetchIssue: 'SourceUnreachable', fetchIssueSource: 'Cvm' },
        showCurrentSection: true,
      })
      renderAssetSummaryTab()
      expect(fieldText('Current price')).toBe('3.48 (Last saved) Last saved price, 24/11/2026.')
      expectIssueStatus("Couldn't fetch the CVM quota value. Showing the last saved value.")
    })

    it("shows no price when CVM can't be reached and nothing was saved", () => {
      setMock({
        asset: CVM_FUND,
        price: { ...CVM_PRICE, price: 0, asOfDate: null, marketStatus: 'Unavailable', fetchIssue: 'SourceUnreachable', fetchIssueSource: 'Cvm' },
        showCurrentSection: true,
      })
      renderAssetSummaryTab()
      expect(fieldText('Current price')).toBe('—')
      expectIssueStatus("Couldn't fetch the CVM quota value. No saved value yet.")
    })

    it('[AC P69-F07-cvm-daily-quota-price-source-12] names the masked CNPJ when CVM has no quota', () => {
      setMock({
        asset: CVM_FUND,
        price: { ...CVM_PRICE, fetchIssue: 'NotFound', fetchIssueSource: 'Cvm' },
        showCurrentSection: true,
      })
      renderAssetSummaryTab()
      expectIssueStatus('CVM has no quota value for CNPJ 11.222.333/0001-81. Check the CNPJ on the asset.')
    })

    it('shows the not-saved status for any source', () => {
      setMock({
        asset: ASSET,
        price: { ...PRICE, source: 'Google', fetchIssue: 'NotSaved', fetchIssueSource: 'Google' },
        showCurrentSection: true,
      })
      renderAssetSummaryTab()
      expectIssueStatus("This price couldn't be saved to the price history. It is shown for now.")
      expect(fieldText('Current price')).toBe('25.00')
    })

    it('keeps the error alert over the issue status', () => {
      setMock({
        asset: CVM_FUND,
        price: { ...CVM_PRICE, fetchIssue: 'NotFound', fetchIssueSource: 'Cvm' },
        priceError: 'Price unavailable',
        showCurrentSection: true,
      })
      renderAssetSummaryTab()
      expect(screen.getByRole('alert')).toHaveTextContent('Price unavailable')
      expect(screen.queryByText(/CVM has no quota value/)).not.toBeInTheDocument()
    })
  })

  it('renders_stale_badge_when_asset_market_status_is_stale', () => {
    setMock({
      asset: { ...ASSET, marketStatus: 'Stale' },
      price: PRICE,
      showCurrentSection: true,
    })
    renderAssetSummaryTab()
    expect(screen.getByText('As of').nextElementSibling?.textContent).toBe('26/06/2026 10:00 (Stale) This price is older than the most recent weekday.')
  })

  it('explains a stale balance holding with its balance date and age', () => {
    pinDate('2026-11-30T12:00:00Z')
    try {
      setMock({
        asset: { ...ASSET, marketStatus: 'Stale', isTrackedByBalance: true, priceAsOfDate: '2026-10-25' },
        price: PRICE,
        showCurrentSection: true,
      })
      renderAssetSummaryTab()
      expect(screen.getByText('Balance as of 25/10/2026 (36 days ago)')).toBeInTheDocument()
    } finally {
      vi.useRealTimers()
    }
  })

  it('renders_unavailable_badge_when_asset_market_status_is_unavailable', () => {
    setMock({
      asset: { ...ASSET, marketStatus: 'Unavailable' },
      price: PRICE,
      showCurrentSection: true,
    })
    renderAssetSummaryTab()
    expect(screen.getByText('As of').nextElementSibling?.textContent).toBe('26/06/2026 10:00 (Unavailable) No price or value has been recorded for this holding yet.')
  })

  it('does_not_render_stale_or_unavailable_badge_when_asset_market_status_is_current', () => {
    setMock({
      asset: { ...ASSET, marketStatus: 'Current' },
      price: PRICE,
      showCurrentSection: true,
    })
    renderAssetSummaryTab()
    expect(screen.queryByText('(Stale)')).not.toBeInTheDocument()
    expect(screen.queryByText('(Unavailable)')).not.toBeInTheDocument()
  })

  it('renders_the_stored_entry_date_under_as_of_for_a_price_read_from_history', () => {
    setMock({
      asset: ASSET,
      price: { ...PRICE, asOf: null, asOfDate: '2026-08-16', isManual: true },
      showCurrentSection: true,
    })
    renderAssetSummaryTab()
    expect(screen.getByText('16/08/2026')).toBeInTheDocument()
  })

  // A stored entry has no time of day, so showing 00:00 would be precision that was never
  // measured. It is also read as UTC, so the reader's time zone cannot shift it a day back.
  it('renders_no_time_of_day_for_a_price_read_from_history', () => {
    setMock({
      asset: ASSET,
      price: { ...PRICE, asOf: null, asOfDate: '2026-08-16', isManual: true },
      showCurrentSection: true,
    })
    renderAssetSummaryTab()
    expect(screen.queryByText(/16\/08\/2026 \d{2}:\d{2}/)).not.toBeInTheDocument()
  })

  it('still_renders_date_and_time_for_a_live_quote', () => {
    setMock({
      asset: ASSET,
      price: { ...PRICE, asOf: '2026-08-17T10:51:00', asOfDate: null, isManual: false },
      showCurrentSection: true,
    })
    renderAssetSummaryTab()
    expect(screen.getByText('17/08/2026 10:51')).toBeInTheDocument()
  })

  it('does_not_render_manual_badge_when_price_is_not_manual', () => {
    setMock({
      asset: ASSET,
      price: { ...PRICE, isManual: false },
      showCurrentSection: true,
    })
    renderAssetSummaryTab()
    expect(screen.queryByText('(Manual)')).not.toBeInTheDocument()
  })

  it('hides_current_section_when_the_hook_says_so', () => {
    setMock({ asset: ASSET, showCurrentSection: false })
    renderAssetSummaryTab()
    expect(screen.queryByText('Current')).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Refresh price' })).not.toBeInTheDocument()
  })

  it('renders_realised_totals_section_for_historic_scope', () => {
    setMock({
      asset: { ...ASSET, quantity: 0, realisedGainLoss: -50, priceOnlyReturn: -0.1, totalReturn: -0.05 },
      showCurrentSection: false,
      portfolioWeight: 100,
    })
    renderAssetSummaryTab('historic')
    expect(screen.getByText('Realised')).toBeInTheDocument()
    const label = screen.getByText('Realised gain/loss')
    expect(label.nextElementSibling?.textContent).toBe('-50.00')
    expect(label.nextElementSibling).toHaveClass('asset-summary__value--red')
    expect(screen.getByText('Portfolio weight')).toBeInTheDocument()
    expect(screen.queryByText('Current')).not.toBeInTheDocument()
    expect(screen.getByText('XIRR with credits')).toBeInTheDocument()
    expect(screen.getByText('XIRR (shares only)')).toBeInTheDocument()
  })

  it('renders_dash_for_historic_xirr_while_not_yet_computed', () => {
    setMock({
      asset: { ...ASSET, quantity: 0, realisedGainLoss: -50 },
      showCurrentSection: false,
      portfolioWeight: 100,
    })
    renderAssetSummaryTab('historic')
    const xirrLabel = screen.getByText('XIRR with credits')
    expect(xirrLabel.nextElementSibling?.textContent).toBe('—')
    const xirrSharesOnlyLabel = screen.getByText('XIRR (shares only)')
    expect(xirrSharesOnlyLabel.nextElementSibling?.textContent).toBe('—')
  })

  it('renders_positive_realised_gain_loss_in_green_for_historic_scope', () => {
    setMock({
      asset: { ...ASSET, quantity: 0, realisedGainLoss: 75 },
      showCurrentSection: false,
      portfolioWeight: 100,
    })
    renderAssetSummaryTab('historic')
    const label = screen.getByText('Realised gain/loss')
    expect(label.nextElementSibling).toHaveClass('asset-summary__value--green')
  })

  it('renders_realised_gain_loss_shares_only_field_directly_below_realised_gain_loss_for_historic_closed_asset', () => {
    setMock({
      asset: { ...ASSET, quantity: 0, realisedGainLoss: 75, totalCredits: 50, realisedGainLossSharesOnly: 999 },
      showCurrentSection: false,
      portfolioWeight: 100,
    })
    renderAssetSummaryTab('historic')
    const realisedGainLossLabel = screen.getByText('Realised gain/loss')
    const sharesOnlyLabel = screen.getByText('Realised (shares only)')
    expect(sharesOnlyLabel.closest('.asset-summary__field')).toBe(
      realisedGainLossLabel.closest('.asset-summary__field')?.nextElementSibling,
    )
    expect(sharesOnlyLabel.nextElementSibling?.textContent).toBe('+999.00')
  })

  it('does_not_render_realised_gain_loss_shares_only_field_when_realised_section_is_hidden_for_active_scope', () => {
    setMock({ asset: ASSET, showCurrentSection: true, price: PRICE })
    renderAssetSummaryTab('active')
    expect(screen.queryByText('Realised (shares only)')).not.toBeInTheDocument()
  })

  it('renders_positive_realised_gain_loss_shares_only_in_green_for_historic_scope', () => {
    setMock({
      asset: { ...ASSET, quantity: 0, realisedGainLossSharesOnly: 75 },
      showCurrentSection: false,
      portfolioWeight: 100,
    })
    renderAssetSummaryTab('historic')
    const label = screen.getByText('Realised (shares only)')
    expect(label.nextElementSibling).toHaveClass('asset-summary__value--green')
  })

  it('renders_negative_realised_gain_loss_shares_only_in_red_when_shares_only_result_differs_in_sign_from_realised_gain_loss', () => {
    setMock({
      asset: { ...ASSET, quantity: 0, realisedGainLoss: 10, realisedGainLossSharesOnly: -40 },
      showCurrentSection: false,
      portfolioWeight: 100,
    })
    renderAssetSummaryTab('historic')
    const realisedGainLossLabel = screen.getByText('Realised gain/loss')
    expect(realisedGainLossLabel.nextElementSibling).toHaveClass('asset-summary__value--green')
    const sharesOnlyLabel = screen.getByText('Realised (shares only)')
    expect(sharesOnlyLabel.nextElementSibling).toHaveClass('asset-summary__value--red')
  })

  it('hides_realised_totals_section_for_active_scope', () => {
    setMock({ asset: ASSET, showCurrentSection: true, price: PRICE })
    renderAssetSummaryTab('active')
    expect(screen.queryByText('Realised')).not.toBeInTheDocument()
    expect(screen.getByText('Current')).toBeInTheDocument()
  })

  it('hides_current_section_for_historic_scope_even_when_hook_reports_it_true', () => {
    setMock({ asset: ASSET, showCurrentSection: true, price: PRICE })
    renderAssetSummaryTab('historic')
    expect(screen.queryByText('Current')).not.toBeInTheDocument()
  })

  it('renders_dash_for_current_price_while_price_loads', () => {
    setMock({ asset: ASSET, showCurrentSection: true, isLoadingPrice: true, price: null })
    renderAssetSummaryTab()
    const currentPriceLabel = screen.getByText('Current price')
    expect(currentPriceLabel.nextElementSibling?.textContent).toBe('—')
  })

  it('renders_positive_result_percent_in_green', () => {
    setMock({
      asset: { ...ASSET, marketValue: 2500, unrealisedGain: 500, resultPercent: 25, resultWithCreditsPercent: 30 },
      price: PRICE,
      showCurrentSection: true,
    })
    renderAssetSummaryTab()
    const resultLabel = screen.getByText('Result %')
    const valueEl = resultLabel.nextElementSibling
    expect(valueEl).toHaveClass('asset-summary__value--green')
    expect(valueEl?.textContent).toBe('+25.00%')
    expect(screen.getByText('Result % with credits').nextElementSibling?.textContent).toBe('+30.00%')
    expect(screen.getByText('Result % with credits').nextElementSibling).toHaveClass('asset-summary__value--green')
  })

  it('renders_negative_result_percent_in_red', () => {
    setMock({
      asset: { ...ASSET, marketValue: 1500, unrealisedGain: -500, resultPercent: -25, resultWithCreditsPercent: -20 },
      price: PRICE,
      showCurrentSection: true,
    })
    renderAssetSummaryTab()
    const resultLabel = screen.getByText('Result %')
    const valueEl = resultLabel.nextElementSibling
    expect(valueEl).toHaveClass('asset-summary__value--red')
    expect(screen.getByText('Result % with credits').nextElementSibling).toHaveClass('asset-summary__value--red')
  })

  it('renders_price_error_in_status_field', () => {
    setMock({ asset: ASSET, showCurrentSection: true, priceError: 'Price unavailable' })
    renderAssetSummaryTab()
    expect(screen.getByText('Status')).toBeInTheDocument()
    const statusLabel = screen.getByText('Status')
    expect(statusLabel.nextElementSibling?.textContent).toBe('Price unavailable Select Refresh price to try again.')
    expect(statusLabel.nextElementSibling).toHaveClass('asset-summary__value--error')
  })

  it('refresh_button_enabled_after_price_load', () => {
    setMock({ asset: { ...ASSET, marketValue: 2500, unrealisedGain: 500 }, price: PRICE, showCurrentSection: true, canRefresh: true })
    renderAssetSummaryTab()
    expect(screen.getByRole('button', { name: 'Refresh price' })).not.toBeDisabled()
  })

  it('disables_refresh_button_while_price_is_loading', () => {
    setMock({ asset: ASSET, showCurrentSection: true, isLoadingPrice: true, canRefresh: false })
    renderAssetSummaryTab()
    expect(screen.getByRole('button', { name: 'Refresh price' })).toHaveAttribute('aria-disabled', 'true')
  })

  it('calls_refresh_on_button_click', () => {
    setMock({ asset: { ...ASSET, marketValue: 2500, unrealisedGain: 500 }, price: PRICE, showCurrentSection: true, canRefresh: true })
    renderAssetSummaryTab()
    fireEvent.click(screen.getByRole('button', { name: 'Refresh price' }))
    expect(mockRefresh).toHaveBeenCalledTimes(1)
  })

  it('renders_dash_for_xirr_while_not_yet_computed', () => {
    setMock({
      asset: { ...ASSET, marketValue: 2500, unrealisedGain: 500 },
      price: PRICE,
      showCurrentSection: true,
    })
    renderAssetSummaryTab()
    const xirrLabel = screen.getByText('XIRR (shares only)')
    expect(xirrLabel.nextElementSibling?.textContent).toBe('—')
    const xirrWithCreditsLabel = screen.getByText('XIRR with credits')
    expect(xirrWithCreditsLabel.nextElementSibling?.textContent).toBe('—')
  })

  it('renders_positive_xirr_in_green', () => {
    setMock({
      asset: { ...ASSET, marketValue: 2500, unrealisedGain: 500, priceOnlyReturn: 0.1234, totalReturn: 0.15 },
      price: PRICE,
      showCurrentSection: true,
    })
    renderAssetSummaryTab()
    const xirrLabel = screen.getByText('XIRR (shares only)')
    expect(xirrLabel.nextElementSibling).toHaveClass('asset-summary__value--green')
    expect(screen.getByText('XIRR with credits').nextElementSibling).toHaveClass('asset-summary__value--green')
  })

  it('renders_negative_xirr_in_red', () => {
    setMock({
      asset: { ...ASSET, marketValue: 1500, unrealisedGain: -500, priceOnlyReturn: -0.1234, totalReturn: -0.1 },
      price: PRICE,
      showCurrentSection: true,
    })
    renderAssetSummaryTab()
    const xirrLabel = screen.getByText('XIRR (shares only)')
    expect(xirrLabel.nextElementSibling).toHaveClass('asset-summary__value--red')
    expect(xirrLabel.nextElementSibling?.textContent).toBe('-12.34%')
    expect(screen.getByText('XIRR with credits').nextElementSibling).toHaveClass('asset-summary__value--red')
    expect(screen.getByText('XIRR with credits').nextElementSibling?.textContent).toBe('-10.00%')
  })

  it('places_each_xirr_after_the_result_on_its_row_in_the_current_section', () => {
    setMock({
      asset: { ...ASSET, marketValue: 2500, unrealisedGain: 500 },
      price: PRICE,
      showCurrentSection: true,
    })
    renderAssetSummaryTab()
    const labels = within(screen.getByRole('region', { name: 'Current' }))
      .getAllByRole('term')
      .map((term) => term.textContent)
    expect(labels).toEqual([
      'Current price',
      'As of',
      'Total current value',
      'Result %',
      'XIRR (shares only)',
      'Total current + credits',
      'Result % with credits',
      'XIRR with credits',
    ])
    expect(screen.getByText('Total current value').parentElement).toHaveClass('asset-summary__field--row-start')
  })

  it('renders_the_isin_and_local_type_when_set', () => {
    setMock({ asset: ASSET })
    renderAssetSummaryTab()

    expect(screen.getByText('ISIN').nextElementSibling).toHaveTextContent('BRKLBN')
    expect(screen.getByText('Local type').nextElementSibling).toHaveTextContent('ON')
  })

  it('renders_none_for_a_missing_isin_and_local_type', () => {
    setMock({ asset: { ...ASSET, isin: '', localTypeCode: '' } })
    renderAssetSummaryTab()

    expect(within(screen.getByText('ISIN').nextElementSibling as HTMLElement).getByRole('img', { name: 'None' })).toBeInTheDocument()
    expect(within(screen.getByText('Local type').nextElementSibling as HTMLElement).getByRole('img', { name: 'None' })).toBeInTheDocument()
  })

  it('renders_the_current_price_and_the_current_value_plus_credits', () => {
    setMock({ asset: { ...ASSET, marketValue: 2500 }, price: PRICE, showCurrentSection: true })
    renderAssetSummaryTab()

    expect(screen.getByText('Current price').nextElementSibling?.textContent).toBe('25.00')
    expect(screen.getByText('Total current + credits').nextElementSibling?.textContent).toBe('2,550.00')
  })

  describe('balance-tracked holding', () => {
    const BALANCE: AssetDetailsDto = {
      ...ASSET,
      currency: 'BRL',
      isTrackedByBalance: true,
      valuationMethod: 'ProviderValue',
      quantity: null,
      averagePrice: null,
      totalBought: 11005,
      totalSold: 3000,
      totalCredits: 0,
      realisedGainGross: 2748.75,
      realisedGainLossSharesOnly: 2673.75,
      realisedGainLoss: 2673.75,
      marketValue: 13000,
      costOfUnitsHeld: 10753.75,
      unrealisedGain: 2246.25,
      resultPercent: 20.89,
      priceOnlyReturn: 0.1734,
      totalReturn: 0.1734,
      priceAsOfDate: '2026-11-01',
      netFlowsSinceBalance: 1000,
      marketStatus: 'Current',
    }
    const valueOf = (label: string) => screen.getByText(label).nextElementSibling

    it('[AC P69-F04-balance-holding-valuation-and-performance-05] shows Tracked by Balance and Not applicable for quantity, average price and current price', () => {
      setMock({ asset: BALANCE, showCurrentSection: true })
      renderAssetSummaryTab()

      expect(valueOf('Tracked by')).toHaveTextContent('Balance')
      expect(valueOf('Quantity')).toHaveTextContent('Not applicable')
      expect(valueOf('Average price (BRL)')).toHaveTextContent('Not applicable')
      expect(valueOf('Current price (BRL)')).toHaveTextContent('Not applicable')
    })

    it('[AC P69-CF-cross-feature-04] shows the F02 figures as deposited, withdrawn, gross and net realised gain', () => {
      setMock({ asset: BALANCE, showCurrentSection: true })
      renderAssetSummaryTab()

      expect(valueOf('Total deposited (BRL)')).toHaveTextContent('11,005.00')
      expect(valueOf('Total withdrawn (BRL)')).toHaveTextContent('3,000.00')
      expect(valueOf('Realised gain (BRL)')).toHaveTextContent('+2,748.75')
      expect(valueOf('Realised net of IR (BRL)')).toHaveTextContent('+2,673.75')
      expect(valueOf('Invested (BRL)')).toHaveTextContent('10,753.75')
      expect(screen.queryByText('Total credits (BRL)')).not.toBeInTheDocument()
    })

    it('[AC P69-F04-balance-holding-valuation-and-performance-01] shows plus R$1,000.00 net deposits since under the current value', () => {
      setMock({ asset: BALANCE, showCurrentSection: true })
      renderAssetSummaryTab()

      const value = valueOf('Current value (BRL)') as HTMLElement
      expect(value.textContent).toMatch(/^13,000\.00Balance of 01\/11\/2026 plus R\$\s?1,000\.00 net deposits since\.$/)
      expect(within(value).getByText(/R\$\s?1,000\.00/).tagName).toBe('STRONG')
    })

    it('[AC P69-F04-balance-holding-valuation-and-performance-03] signs the unrealised gain, result and XIRR in the Current group only', () => {
      setMock({ asset: BALANCE, showCurrentSection: true })
      renderAssetSummaryTab()

      expect(valueOf('Unrealised gain (BRL)')).toHaveTextContent('+2,246.25')
      expect(valueOf('Result %')).toHaveTextContent('+20.89%')
      expect(screen.getAllByText('XIRR')).toHaveLength(1)
      expect(within(screen.getByRole('region', { name: 'Current' })).getByText('XIRR').nextElementSibling).toHaveTextContent('+17.34%')
      expect(valueOf('Balance as of')).toHaveTextContent('01/11/2026')
    })

    it('leaves a zero realised gain and XIRR unsigned and uncoloured', () => {
      setMock({ asset: { ...BALANCE, realisedGainGross: 0, realisedGainLossSharesOnly: 0, priceOnlyReturn: 0 }, showCurrentSection: true })
      renderAssetSummaryTab()

      expect(valueOf('Realised gain (BRL)')).toHaveTextContent(/^0\.00$/)
      expect(valueOf('Realised gain (BRL)')).not.toHaveClass('asset-summary__value--green')
      expect(within(screen.getByRole('region', { name: 'Current' })).getByText('XIRR').nextElementSibling).toHaveTextContent(/^0\.00%$/)
    })

    it('offers no Refresh price button', () => {
      setMock({ asset: BALANCE, showCurrentSection: true })
      renderAssetSummaryTab()

      expect(screen.queryByRole('button', { name: /Refresh price/ })).not.toBeInTheDocument()
    })

    it('[AC P69-F04-balance-holding-valuation-and-performance-06] shows No balance recorded with the value fields missing', () => {
      setMock({
        asset: { ...BALANCE, marketValue: null, unrealisedGain: null, resultPercent: null, priceOnlyReturn: null, priceAsOfDate: null, netFlowsSinceBalance: null, marketStatus: 'Unavailable' },
        showCurrentSection: true,
      })
      renderAssetSummaryTab()

      expect(within(valueOf('Current value (BRL)') as HTMLElement).getByRole('img', { name: 'No balance recorded' })).toBeInTheDocument()
      expect(valueOf('Balance as of')).toHaveTextContent('No balance recorded')
      expect(within(valueOf('Result %') as HTMLElement).getByRole('img', { name: 'Not available' })).toBeInTheDocument()
    })

    it('shows the stale balance badge with its date and age', () => {
      pinDate('2026-12-07T12:00:00Z')
      try {
        setMock({ asset: { ...BALANCE, marketStatus: 'Stale' }, showCurrentSection: true })
        renderAssetSummaryTab()

        expect(within(valueOf('Balance as of') as HTMLElement).getByText('Balance as of 01/11/2026 (36 days ago)')).toBeInTheDocument()
      } finally {
        vi.useRealTimers()
      }
    })

    it('shows only the Realised group with its XIRR for a closed balance holding', () => {
      setMock({ asset: { ...BALANCE, positionType: 'Flat', marketValue: 0, totalReturn: 0.05 }, showCurrentSection: false })
      renderAssetSummaryTab()

      expect(screen.queryByRole('heading', { name: 'Current' })).not.toBeInTheDocument()
      expect(within(screen.getByRole('region', { name: 'Realised' })).getByText('XIRR').nextElementSibling).toHaveTextContent('+5.00%')
    })

    it('shows the portfolio weight in the historic scope', () => {
      setMock({ asset: { ...BALANCE, positionType: 'Flat' }, portfolioWeight: 12.5 })
      renderAssetSummaryTab('historic')

      expect(valueOf('Portfolio weight')).toHaveTextContent('12.50%')
      expect(screen.queryByRole('heading', { name: 'Current' })).not.toBeInTheDocument()
    })
  })

  it('renders_a_dash_under_as_of_for_a_price_with_no_date', () => {
    setMock({ asset: ASSET, price: { ...PRICE, asOf: null, asOfDate: null }, showCurrentSection: true })
    renderAssetSummaryTab()

    expect(screen.getByText('As of').nextElementSibling?.textContent).toBe('—')
  })

  it.each([
    [0.12, -0.05, 'asset-summary__value--green', 'asset-summary__value--red'],
    [-0.12, 0.05, 'asset-summary__value--red', 'asset-summary__value--green'],
  ])('colours_the_historic_xirr_figures_by_their_own_sign_%s_%s', (totalReturn, priceOnlyReturn, withCreditsClass, sharesOnlyClass) => {
    setMock({ asset: { ...ASSET, quantity: 0, totalReturn, priceOnlyReturn } })
    renderAssetSummaryTab('historic')

    expect(screen.getByText('XIRR with credits').nextElementSibling).toHaveClass(withCreditsClass)
    expect(screen.getByText('XIRR (shares only)').nextElementSibling).toHaveClass(sharesOnlyClass)
  })
})
