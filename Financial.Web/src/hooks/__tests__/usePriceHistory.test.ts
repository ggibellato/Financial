import { act, renderHook, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { AssetDetailsDto, AssetPriceSnapshotDto, SelectedNode, TransactionDto } from '../../api/types'
import { createSelectedNodeWrapper, isLoadingOnFirstRender } from '../../test-utils/selectedNodeTestWrapper'
import { usePriceHistory } from '../usePriceHistory'
import { pinDate } from '../../test-utils/pinDate'
import { deferred, never } from '../../test-utils/deferred'
import { ApiError } from '../../api/apiError'

const { getAssetDetailsMock, setAssetPriceMock, deleteAssetPriceMock } = vi.hoisted(() => ({
  getAssetDetailsMock: vi.fn<FinancialApiClient['getAssetDetails']>(),
  setAssetPriceMock: vi.fn<FinancialApiClient['setAssetPrice']>(),
  deleteAssetPriceMock: vi.fn<FinancialApiClient['deleteAssetPrice']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: {
    getAssetDetails: getAssetDetailsMock,
    setAssetPrice: setAssetPriceMock,
    deleteAssetPrice: deleteAssetPriceMock,
  } as Partial<FinancialApiClient>,
}))

const ASSET_NODE: SelectedNode = {
  nodeType: 'Asset',
  brokerName: 'XPI',
  portfolioName: 'Acoes',
  assetName: 'KLBN4',
  ticker: 'KLBN4',
  exchange: 'BVMF',
  positionType: 'Long',
}

const ASSET_NODE_B: SelectedNode = {
  nodeType: 'Asset',
  brokerName: 'XPI',
  portfolioName: 'Acoes',
  assetName: 'TASA4',
  ticker: 'TASA4',
  exchange: 'BVMF',
  positionType: 'Long',
}

const BROKER_NODE: SelectedNode = {
  nodeType: 'Broker',
  brokerName: 'XPI',
}

const ENTRY_A: AssetPriceSnapshotDto = { date: '2026-08-15', price: 110.5, isManual: true, currency: 'BRL', source: 'Manual', sourceReference: null, valuationMethod: 'MarketPrice', retrievedAt: '2026-08-15T00:00:00Z' , netFlowsSincePrevious: null}
const ENTRY_B: AssetPriceSnapshotDto = { date: '2026-08-01', price: 100, isManual: false, currency: 'BRL', source: 'Google', sourceReference: null, valuationMethod: 'MarketPrice', retrievedAt: '2026-08-01T00:00:00Z' , netFlowsSincePrevious: null}

const BUY_TRANSACTION: TransactionDto = {
  id: 'tx-1',
  date: '2026-08-05T00:00:00',
  type: 'Buy',
  quantity: 10,
  unitPrice: 105,
  fees: 1,
  withheld: 0,
  netCash: -1051,
  currency: 'GBP',
  fxRateSnapshot: null,
  amount: null,
  balanceBefore: null,
  realisedGain: null,
}

const ASSET_DETAILS: AssetDetailsDto = {
  name: 'KLBN4',
  brokerName: 'XPI',
  portfolioName: 'Acoes',
  ticker: 'KLBN4',
  isin: 'BRKLBN',
  cnpj: null,
  exchange: 'BVMF',
  currency: 'BRL',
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
  totalSold: 0,
  totalCredits: 0,
  realisedGainLoss: 0,
  realisedGainLossSharesOnly: 0,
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
  priceSnapshots: [ENTRY_A, ENTRY_B],
  realisedGains: [],
  costBasisMethod: 'AverageCost',
  taxJurisdictions: [],
  realisedGainGross: null,
  netFlowsSinceBalance: null,
}

describe('usePriceHistory', () => {
  beforeEach(() => {
    getAssetDetailsMock.mockReset()
    setAssetPriceMock.mockReset()
    deleteAssetPriceMock.mockReset()
    sessionStorage.clear()
  })

  it('is_loading_from_the_first_render_when_mounted_on_a_selected_asset', () => {
    getAssetDetailsMock.mockReturnValue(never())
    expect(isLoadingOnFirstRender(() => usePriceHistory(), ASSET_NODE)).toBe(true)
  })

  it('is_idle_on_the_first_render_when_mounted_on_a_broker', () => {
    expect(isLoadingOnFirstRender(() => usePriceHistory(), BROKER_NODE)).toBe(false)
  })

  it('returns_initial_empty_state', () => {
    const { wrapper } = createSelectedNodeWrapper()
    const { result } = renderHook(() => usePriceHistory(), { wrapper })
    expect(result.current.isLoading).toBe(false)
    expect(result.current.entries).toEqual([])
    expect(result.current.error).toBeNull()
    expect(result.current.selectedFilter).toBe('last-12-months')
  })

  it('fetches_price_history_on_asset_selection', async () => {
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => usePriceHistory(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(getAssetDetailsMock).toHaveBeenCalledWith('XPI', 'Acoes', 'KLBN4', 'active'))
    await waitFor(() => expect(result.current.entries).toHaveLength(2))
  })

  it('does_not_fetch_on_broker_selection', async () => {
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => usePriceHistory(), { wrapper })
    setNode(BROKER_NODE)
    expect(getAssetDetailsMock).not.toHaveBeenCalled()
    expect(result.current.entries).toEqual([])
  })

  it('resets_entries_when_node_is_null', async () => {
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => usePriceHistory(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.entries).toHaveLength(2))
    setNode(null)
    await waitFor(() => expect(result.current.entries).toEqual([]))
  })

  it('increments_retry_and_refetches', async () => {
    getAssetDetailsMock.mockRejectedValueOnce(new Error('Network error'))
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => usePriceHistory(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.error).toBe('Network error'))
    act(() => result.current.retry())
    await waitFor(() => expect(result.current.entries).toHaveLength(2))
    expect(getAssetDetailsMock).toHaveBeenCalledTimes(2)
  })

  it('set_filter_updates_selected_filter', async () => {
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => usePriceHistory(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.entries).toHaveLength(2))
    act(() => result.current.setFilter('last-3-months'))
    expect(result.current.selectedFilter).toBe('last-3-months')
  })

  it('persists_filter_per_selection_key', async () => {
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => usePriceHistory(), { wrapper })

    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.entries).toHaveLength(2))
    act(() => result.current.setFilter('all-time'))
    expect(result.current.selectedFilter).toBe('all-time')

    setNode(ASSET_NODE_B)
    await waitFor(() => expect(getAssetDetailsMock).toHaveBeenCalledWith('XPI', 'Acoes', 'TASA4', 'active'))
    expect(result.current.selectedFilter).toBe('last-12-months')

    setNode(ASSET_NODE)
    await waitFor(() => expect(getAssetDetailsMock).toHaveBeenCalledWith('XPI', 'Acoes', 'KLBN4', 'active'))
    await waitFor(() => expect(result.current.selectedFilter).toBe('all-time'))
  })

  it('show_new_form_opens_blank_form_defaulting_date_to_today', async () => {
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => usePriceHistory(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.entries).toHaveLength(2))
    pinDate('2026-07-01T00:30:00+01:00')
    act(() => result.current.showNewForm())
    expect(result.current.isFormVisible).toBe(true)
    expect(result.current.editingDate).toBeNull()
    expect(result.current.formDate).toBe('2026-07-01')
    expect(result.current.formPrice).toBe('')
  })

  it('persists date after a successful save, for the next new-entry form', async () => {
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    setAssetPriceMock.mockResolvedValue({ ...ASSET_DETAILS, priceSnapshots: [ENTRY_A, ENTRY_B] })
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => usePriceHistory(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.entries).toHaveLength(2))
    act(() => result.current.showNewForm())
    act(() => {
      result.current.setFormField('formDate', '2026-08-20')
      result.current.setFormField('formPrice', '50')
    })
    act(() => result.current.saveForm())
    await waitFor(() => expect(setAssetPriceMock).toHaveBeenCalledTimes(1))

    act(() => result.current.showNewForm())

    expect(result.current.formDate).toBe('2026-08-20')
    expect(result.current.formPrice).toBe('')
  })

  it('[AC P71-F02-shared-investment-form-date-01] opens a new price entry on the Investment date', async () => {
    sessionStorage.setItem('financial.createFormDefault.investment.date', '2026-11-14')
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => usePriceHistory(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.entries).toHaveLength(2))

    act(() => result.current.showNewForm())

    expect(result.current.formDate).toBe('2026-11-14')
  })

  it('[AC P71-F02-shared-investment-form-date-04] leaves the Investment date alone when a price edit is saved', async () => {
    sessionStorage.setItem('financial.createFormDefault.investment.date', '2026-11-14')
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    setAssetPriceMock.mockResolvedValue(ASSET_DETAILS)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => usePriceHistory(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.entries).toHaveLength(2))
    act(() => result.current.showEditForm(ENTRY_A))
    act(() => result.current.setFormField('formPrice', '99'))

    act(() => result.current.saveForm())

    await waitFor(() => expect(result.current.isFormVisible).toBe(false))
    expect(setAssetPriceMock).toHaveBeenCalledWith(expect.objectContaining({ price: 99 }))
    expect(sessionStorage.getItem('financial.createFormDefault.investment.date')).toBe('2026-11-14')
  })

  it('show_edit_form_populates_fields', async () => {
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => usePriceHistory(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.entries).toHaveLength(2))
    act(() => result.current.showEditForm(ENTRY_A))
    expect(result.current.isFormVisible).toBe(true)
    expect(result.current.editingDate).toBe('2026-08-15')
    expect(result.current.formPrice).toBe('110.5')
  })

  it('cancel_form_hides_form_and_resets', async () => {
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => usePriceHistory(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.entries).toHaveLength(2))
    act(() => result.current.showNewForm())
    act(() => result.current.cancelForm())
    expect(result.current.isFormVisible).toBe(false)
  })

  it('save_calls_setAssetPrice_and_updates_entries', async () => {
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    const updated = { ...ASSET_DETAILS, priceSnapshots: [ENTRY_A] }
    setAssetPriceMock.mockResolvedValue(updated)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => usePriceHistory(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.entries).toHaveLength(2))
    act(() => result.current.showNewForm())
    act(() => {
      result.current.setFormField('formDate', '2026-08-20')
      result.current.setFormField('formPrice', '125.75')
    })
    act(() => result.current.saveForm())
    await waitFor(() =>
      expect(setAssetPriceMock).toHaveBeenCalledWith({
        brokerName: 'XPI',
        portfolioName: 'Acoes',
        assetName: 'KLBN4',
        date: '2026-08-20',
        price: 125.75,
        currency: null,
        sourceReference: null,
      }),
    )
    await waitFor(() => expect(result.current.isFormVisible).toBe(false))
    expect(result.current.entries).toEqual([ENTRY_A])
  })

  it('save_validates_date_required', async () => {
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => usePriceHistory(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.entries).toHaveLength(2))
    act(() => result.current.showNewForm())
    act(() => result.current.setFormField('formDate', '  '))
    act(() => result.current.setFormField('formPrice', '50'))
    act(() => result.current.saveForm())
    expect(result.current.saveError).toBe('Date is required.')
    expect(setAssetPriceMock).not.toHaveBeenCalled()
  })

  it('save_validates_price_greater_than_zero', async () => {
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => usePriceHistory(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.entries).toHaveLength(2))
    act(() => result.current.showNewForm())
    act(() => {
      result.current.setFormField('formDate', '2026-08-20')
      result.current.setFormField('formPrice', '0')
    })
    act(() => result.current.saveForm())
    expect(result.current.saveError).not.toBeNull()
    expect(setAssetPriceMock).not.toHaveBeenCalled()
  })

  it('save_sets_error_on_api_failure', async () => {
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    setAssetPriceMock.mockRejectedValue(new Error('Server error'))
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => usePriceHistory(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.entries).toHaveLength(2))
    act(() => result.current.showNewForm())
    act(() => {
      result.current.setFormField('formDate', '2026-08-20')
      result.current.setFormField('formPrice', '50')
    })
    act(() => result.current.saveForm())
    await waitFor(() => expect(result.current.saveError).toBe('Server error'))
    expect(result.current.isFormVisible).toBe(true)
  })

  it('delete_entry_calls_api_and_updates_entries', async () => {
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    const updated = { ...ASSET_DETAILS, priceSnapshots: [ENTRY_B] }
    deleteAssetPriceMock.mockResolvedValue(updated)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => usePriceHistory(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.entries).toHaveLength(2))
    act(() => result.current.deleteEntry('2026-08-15'))
    await waitFor(() =>
      expect(deleteAssetPriceMock).toHaveBeenCalledWith({
        brokerName: 'XPI',
        portfolioName: 'Acoes',
        assetName: 'KLBN4',
        date: '2026-08-15',
      }),
    )
    await waitFor(() => expect(result.current.entries).toEqual([ENTRY_B]))
  })

  it('keeps the form open on one entry when another entry is deleted', async () => {
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    deleteAssetPriceMock.mockResolvedValue({ ...ASSET_DETAILS, priceSnapshots: [ENTRY_A] })
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => usePriceHistory(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.entries).toHaveLength(2))
    act(() => result.current.showEditForm(ENTRY_A))

    act(() => result.current.deleteEntry('2026-08-01'))

    await waitFor(() => expect(result.current.entries).toEqual([ENTRY_A]))
    expect(result.current.isFormVisible).toBe(true)
    expect(result.current.editingDate).toBe('2026-08-15')
  })

  it('deletes one entry at a time', async () => {
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    deleteAssetPriceMock.mockReturnValue(never())
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => usePriceHistory(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.entries).toHaveLength(2))
    act(() => result.current.deleteEntry('2026-08-15'))

    act(() => result.current.deleteEntry('2026-08-01'))

    expect(deleteAssetPriceMock).toHaveBeenCalledOnce()
  })

  it('delete_failure_sets_delete_error', async () => {
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    deleteAssetPriceMock.mockRejectedValue(new Error('Delete failed'))
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => usePriceHistory(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.entries).toHaveLength(2))
    act(() => result.current.deleteEntry('2026-08-15'))
    await waitFor(() => expect(result.current.deleteError).toBe('Delete failed'))
    expect(result.current.entries).toHaveLength(2)
  })

  it('filteredEntries_excludes_entries_outside_the_selected_window', async () => {
    pinDate('2026-07-01T00:30:00+01:00')
    const recent: AssetPriceSnapshotDto = { date: '2026-07-01', price: 100, isManual: true, currency: 'BRL', source: 'Manual', sourceReference: null, valuationMethod: 'MarketPrice', retrievedAt: new Date().toISOString() , netFlowsSincePrevious: null}
    const old: AssetPriceSnapshotDto = { date: '2020-01-01', price: 50, isManual: false, currency: 'BRL', source: 'Google', sourceReference: null, valuationMethod: 'MarketPrice', retrievedAt: '2020-01-01T00:00:00Z' , netFlowsSincePrevious: null}
    getAssetDetailsMock.mockResolvedValue({ ...ASSET_DETAILS, priceSnapshots: [recent, old] })
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => usePriceHistory(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.entries).toHaveLength(2))
    act(() => result.current.setFilter('this-month'))
    expect(result.current.filteredEntries).toHaveLength(1)
    expect(result.current.filteredEntries[0].date).toBe(recent.date)
  })

  it('keeps a price dated on the first day of the window at a negative UTC offset', async () => {
    const testTimeZone = process.env.TZ
    process.env.TZ = 'America/Sao_Paulo'
    try {
      pinDate('2026-07-15T12:00:00-03:00')
      const firstDay: AssetPriceSnapshotDto = { ...ENTRY_B, date: '2026-07-01' }
      const dayBefore: AssetPriceSnapshotDto = { ...ENTRY_B, date: '2026-06-30' }
      getAssetDetailsMock.mockResolvedValue({ ...ASSET_DETAILS, priceSnapshots: [firstDay, dayBefore] })
      const { wrapper, setNode } = createSelectedNodeWrapper()
      const { result } = renderHook(() => usePriceHistory(), { wrapper })
      setNode(ASSET_NODE)
      await waitFor(() => expect(result.current.entries).toHaveLength(2))

      act(() => result.current.setFilter('this-month'))

      expect(result.current.filteredEntries.map((entry) => entry.date)).toEqual(['2026-07-01'])
    } finally {
      process.env.TZ = testTimeZone
    }
  })

  it('fetches_transactions_alongside_price_history', async () => {
    getAssetDetailsMock.mockResolvedValue({ ...ASSET_DETAILS, transactions: [BUY_TRANSACTION] })
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => usePriceHistory(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.filteredTransactions).toHaveLength(1))
    expect(result.current.filteredTransactions[0]).toEqual(BUY_TRANSACTION)
  })

  it('filteredTransactions_excludes_transactions_outside_the_selected_window', async () => {
    pinDate('2026-07-15T12:00:00+01:00')
    const recentTransaction: TransactionDto = {
      ...BUY_TRANSACTION,
      id: 'tx-recent',
      date: '2026-07-15T12:00:00',
    }
    const firstOfMonthTransaction: TransactionDto = { ...BUY_TRANSACTION, id: 'tx-first', date: '2026-07-01T00:00:00' }
    const oldTransaction: TransactionDto = { ...BUY_TRANSACTION, id: 'tx-old', date: '2020-01-01T00:00:00' }
    getAssetDetailsMock.mockResolvedValue({ ...ASSET_DETAILS, transactions: [recentTransaction, firstOfMonthTransaction, oldTransaction] })
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => usePriceHistory(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.entries).toHaveLength(2))
    act(() => result.current.setFilter('this-month'))
    expect(result.current.filteredTransactions.map((transaction) => transaction.id)).toEqual(['tx-recent', 'tx-first'])
  })

  describe('responses for a node the user has already left', () => {
    const OTHER_DETAILS: AssetDetailsDto = { ...ASSET_DETAILS, name: 'TASA4', priceSnapshots: [ENTRY_B] }
    const LEFT_NODE_DETAILS: AssetDetailsDto = { ...ASSET_DETAILS, priceSnapshots: [] }

    async function renderOnAsset() {
      const { wrapper, setNode } = createSelectedNodeWrapper()
      const hook = renderHook(() => usePriceHistory(), { wrapper })
      setNode(ASSET_NODE)
      await waitFor(() => expect(hook.result.current.entries).toEqual([ENTRY_A, ENTRY_B]))
      return { result: hook.result, setNode }
    }

    async function startPendingLoad() {
      const pending = deferred<AssetDetailsDto>()
      getAssetDetailsMock.mockReturnValueOnce(pending.promise)
      const { wrapper, setNode } = createSelectedNodeWrapper()
      const { result } = renderHook(() => usePriceHistory(), { wrapper })
      setNode(ASSET_NODE)
      await waitFor(() => expect(getAssetDetailsMock).toHaveBeenCalledOnce())
      return { result, setNode, pending }
    }

    async function startPendingSave() {
      getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
      const pending = deferred<AssetDetailsDto>()
      setAssetPriceMock.mockReturnValue(pending.promise)
      const { result, setNode } = await renderOnAsset()
      act(() => result.current.showNewForm())
      act(() => {
        result.current.setFormField('formDate', '2026-08-20')
        result.current.setFormField('formPrice', '50')
      })
      act(() => result.current.saveForm())
      expect(setAssetPriceMock).toHaveBeenCalledOnce()
      return { result, setNode, pending }
    }

    async function startPendingDelete() {
      getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
      const pending = deferred<AssetDetailsDto>()
      deleteAssetPriceMock.mockReturnValue(pending.promise)
      const { result, setNode } = await renderOnAsset()
      act(() => result.current.deleteEntry('2026-08-15'))
      expect(deleteAssetPriceMock).toHaveBeenCalledOnce()
      return { result, setNode, pending }
    }

    async function moveToOtherAssetWithNewFormOpen({ result, setNode }: Awaited<ReturnType<typeof startPendingLoad>>) {
      getAssetDetailsMock.mockResolvedValue(OTHER_DETAILS)
      setNode(ASSET_NODE_B)
      await waitFor(() => expect(result.current.entries).toEqual([ENTRY_B]))
      act(() => result.current.showNewForm())
      act(() => result.current.setFormField('formPrice', '7'))
    }

    function expectOtherAssetUntouched({ result }: Awaited<ReturnType<typeof startPendingLoad>>) {
      expect(result.current.entries).toEqual([ENTRY_B])
      expect(result.current.isFormVisible).toBe(true)
      expect(result.current.formPrice).toBe('7')
      expect(result.current.isSaving).toBe(false)
      expect(result.current.saveError).toBeNull()
      expect(result.current.deletingDate).toBeNull()
      expect(result.current.deleteError).toBeNull()
      expect(result.current.error).toBeNull()
    }

    it('ignores_a_late_load_success_for_the_previous_asset', async () => {
      const started = await startPendingLoad()
      await moveToOtherAssetWithNewFormOpen(started)
      await act(async () => started.pending.resolve(LEFT_NODE_DETAILS))
      expectOtherAssetUntouched(started)
    })

    it('ignores_a_late_load_failure_for_the_previous_asset', async () => {
      const started = await startPendingLoad()
      await moveToOtherAssetWithNewFormOpen(started)
      await act(async () => started.pending.reject(new Error('Load failed')))
      expectOtherAssetUntouched(started)
    })

    it('ignores_a_late_save_success_for_the_previous_asset', async () => {
      const started = await startPendingSave()
      await moveToOtherAssetWithNewFormOpen(started)
      await act(async () => started.pending.resolve(LEFT_NODE_DETAILS))
      expectOtherAssetUntouched(started)
    })

    it('ignores_a_late_save_failure_for_the_previous_asset', async () => {
      const started = await startPendingSave()
      await moveToOtherAssetWithNewFormOpen(started)
      await act(async () => started.pending.reject(new Error('Save failed')))
      expectOtherAssetUntouched(started)
    })

    it('ignores_a_late_delete_success_for_the_previous_asset', async () => {
      const started = await startPendingDelete()
      await moveToOtherAssetWithNewFormOpen(started)
      await act(async () => started.pending.resolve(LEFT_NODE_DETAILS))
      expectOtherAssetUntouched(started)
    })

    it('ignores_a_late_delete_failure_for_the_previous_asset', async () => {
      const started = await startPendingDelete()
      await moveToOtherAssetWithNewFormOpen(started)
      await act(async () => started.pending.reject(new Error('Delete failed')))
      expectOtherAssetUntouched(started)
    })

    it('still_applies_a_delete_that_finishes_on_the_same_asset_after_a_form_was_opened', async () => {
      const { result, pending } = await startPendingDelete()
      act(() => result.current.showNewForm())

      await act(async () => pending.resolve(LEFT_NODE_DETAILS))

      expect(result.current.entries).toEqual([])
      expect(result.current.deletingDate).toBeNull()
      expect(result.current.isFormVisible).toBe(true)
    })
  })
})

describe('usePriceHistory for a balance-tracked holding', () => {
  const BALANCE_NODE: SelectedNode = { ...ASSET_NODE, isTrackedByBalance: true }
  const BALANCE_ENTRY: AssetPriceSnapshotDto = {
    ...ENTRY_A,
    date: '2026-08-01',
    price: 12000,
    source: 'ProviderValuation',
    sourceReference: 'XP app 01/08',
    valuationMethod: 'ProviderValue',
  }
  const BALANCE_DETAILS: AssetDetailsDto = {
    ...ASSET_DETAILS,
    valuationMethod: 'ProviderValue',
    isTrackedByBalance: true,
    isPricedFromCvm: false,
    canRecalculateQuotas: false,
    priceSnapshots: [BALANCE_ENTRY],
  }

  beforeEach(() => {
    pinDate('2026-08-20T12:00:00+01:00')
    getAssetDetailsMock.mockReset()
    setAssetPriceMock.mockReset()
    sessionStorage.clear()
  })

  async function renderBalanceHook() {
    getAssetDetailsMock.mockResolvedValue(BALANCE_DETAILS)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const hook = renderHook(() => usePriceHistory(), { wrapper })
    setNode(BALANCE_NODE)
    await waitFor(() => expect(hook.result.current.mode).toBe('balance'))
    return hook.result
  }

  function fillNewBalance(result: Awaited<ReturnType<typeof renderBalanceHook>>, date: string, value: string, note: string) {
    act(() => result.current.showNewForm())
    act(() => {
      result.current.setFormField('formDate', date)
      result.current.setFormField('formPrice', value)
      result.current.setFormField('formNote', note)
    })
  }

  it('[AC P71-F02-shared-investment-form-date-03] defaults a new balance to today, not the remembered date', async () => {
    sessionStorage.setItem('financial.createFormDefault.investment.date', '2026-05-01')
    const result = await renderBalanceHook()

    act(() => result.current.showNewForm())

    expect(result.current.formDate).toBe('2026-08-20')
  })

  it('sends the trimmed note as the source reference', async () => {
    setAssetPriceMock.mockResolvedValue(BALANCE_DETAILS)
    const result = await renderBalanceHook()
    fillNewBalance(result, '2026-08-15', '12500.5', '  XP app 15/08  ')

    act(() => result.current.saveForm())

    await waitFor(() =>
      expect(setAssetPriceMock).toHaveBeenCalledWith(expect.objectContaining({ price: 12500.5, sourceReference: 'XP app 15/08' })),
    )
  })

  it('leaves the remembered price date alone when a balance is saved', async () => {
    sessionStorage.setItem('financial.createFormDefault.investment.date', '2026-05-01')
    setAssetPriceMock.mockResolvedValue(BALANCE_DETAILS)
    const result = await renderBalanceHook()
    fillNewBalance(result, '2026-08-15', '12500', '')

    act(() => result.current.saveForm())

    await waitFor(() => expect(result.current.isFormVisible).toBe(false))
    expect(sessionStorage.getItem('financial.createFormDefault.investment.date')).toBe('2026-05-01')
  })

  it('sends a blank note as none', async () => {
    setAssetPriceMock.mockResolvedValue(BALANCE_DETAILS)
    const result = await renderBalanceHook()
    fillNewBalance(result, '2026-08-15', '12500', '   ')

    act(() => result.current.saveForm())

    await waitFor(() => expect(setAssetPriceMock).toHaveBeenCalledWith(expect.objectContaining({ sourceReference: null })))
  })

  it('opens an entry for editing with its note', async () => {
    const result = await renderBalanceHook()

    act(() => result.current.showEditForm(BALANCE_ENTRY))

    expect(result.current.formNote).toBe('XP app 01/08')
    expect(result.current.isDirty).toBe(false)
  })

  it('is dirty once a field differs from when the form opened', async () => {
    const result = await renderBalanceHook()
    act(() => result.current.showEditForm(BALANCE_ENTRY))

    act(() => result.current.setFormField('formNote', 'changed'))
    expect(result.current.isDirty).toBe(true)

    act(() => result.current.setFormField('formNote', 'XP app 01/08'))
    expect(result.current.isDirty).toBe(false)
  })

  it('reports each invalid field and saves nothing', async () => {
    const result = await renderBalanceHook()
    fillNewBalance(result, '2026-08-21', '-5', '')

    act(() => result.current.saveForm())

    expect(result.current.saveError).toBe("Date can't be in the future.")
    expect(result.current.saveErrorFields).toEqual({
      formDate: "Date can't be in the future.",
      formPrice: 'Enter a balance of 0 or more.',
    })
    expect(setAssetPriceMock).not.toHaveBeenCalled()
  })

  it('asks before replacing the entry on the same date, and saves only once confirmed', async () => {
    setAssetPriceMock.mockResolvedValue(BALANCE_DETAILS)
    const result = await renderBalanceHook()
    fillNewBalance(result, '2026-08-01', '13000', '')

    act(() => result.current.saveForm())
    expect(result.current.pendingReplaceDate).toBe('2026-08-01')
    expect(setAssetPriceMock).not.toHaveBeenCalled()

    act(() => result.current.confirmReplace())

    expect(result.current.pendingReplaceDate).toBeNull()
    await waitFor(() => expect(setAssetPriceMock).toHaveBeenCalledWith(expect.objectContaining({ date: '2026-08-01', price: 13000 })))
  })

  it('clears an earlier validation error when it asks to replace', async () => {
    const result = await renderBalanceHook()
    fillNewBalance(result, '2026-08-01', '-1', '')
    act(() => result.current.saveForm())
    act(() => result.current.setFormField('formPrice', '13000'))

    act(() => result.current.saveForm())

    expect(result.current.pendingReplaceDate).toBe('2026-08-01')
    expect(result.current.saveErrorFields).toEqual({})
    expect(result.current.saveError).toBeNull()
  })

  it('keeps the input when the replace is cancelled', async () => {
    const result = await renderBalanceHook()
    fillNewBalance(result, '2026-08-01', '13000', 'kept')
    act(() => result.current.saveForm())

    act(() => result.current.cancelReplace())

    expect(result.current.pendingReplaceDate).toBeNull()
    expect(result.current.isFormVisible).toBe(true)
    expect(result.current.formNote).toBe('kept')
    expect(setAssetPriceMock).not.toHaveBeenCalled()
  })

  it('[AC P69-F03-balance-entries-09] keeps the input and shows Couldn\'t save the balance on a 503', async () => {
    setAssetPriceMock.mockRejectedValue(new ApiError('Storage is unavailable', 503))
    const result = await renderBalanceHook()
    fillNewBalance(result, '2026-08-15', '12500', 'XP app 15/08')

    act(() => result.current.saveForm())

    await waitFor(() => expect(result.current.saveError).toBe("Couldn't save the balance. Try again."))
    expect(result.current.isFormVisible).toBe(true)
    expect(result.current.formPrice).toBe('12500')
    expect(result.current.formNote).toBe('XP app 15/08')
    expect(result.current.entries).toEqual([BALANCE_ENTRY])
  })

  it('shows the server detail of a 400', async () => {
    setAssetPriceMock.mockRejectedValue(new ApiError('Keep the note to 100 characters or fewer.', 400))
    const result = await renderBalanceHook()
    fillNewBalance(result, '2026-08-15', '12500', 'note')

    act(() => result.current.saveForm())

    await waitFor(() => expect(result.current.saveError).toBe('Keep the note to 100 characters or fewer.'))
  })

  it('falls back to the balance wording when loading fails', async () => {
    getAssetDetailsMock.mockRejectedValue('offline')
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => usePriceHistory(), { wrapper })
    setNode(BALANCE_NODE)

    await waitFor(() => expect(result.current.error).toBe('Unable to load balance history.'))
  })

  it('names the entry a balance when a delete fails', async () => {
    deleteAssetPriceMock.mockRejectedValue('offline')
    const result = await renderBalanceHook()

    act(() => result.current.deleteEntry('2026-08-01'))

    await waitFor(() => expect(result.current.deleteError).toBe('The balance could not be deleted. Try again.'))
  })
})
