import { act, renderHook, waitFor } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { AssetDetailsDto, SelectedNode, TransactionDto, TransactionSummaryItemDto } from '../../api/types'
import { createSelectedNodeWrapper } from '../../test-utils/selectedNodeTestWrapper'
import { buildMonthlyNetInvested, useTransactions } from '../useTransactions'
import { pinDate } from '../../test-utils/pinDate'
import { getStoredDefault, setStoredDefault } from '../../utils/createFormDefaults'
import { deferred, never } from '../../test-utils/deferred'

const {
  getAssetDetailsMock,
  addTransactionMock,
  updateTransactionMock,
  deleteTransactionMock,
  getTransactionsByBrokerMock,
  getTransactionsByPortfolioMock,
  getTransactionTypeEffectsMock,
} = vi.hoisted(() => ({
  getAssetDetailsMock: vi.fn<FinancialApiClient['getAssetDetails']>(),
  addTransactionMock: vi.fn<FinancialApiClient['addTransaction']>(),
  updateTransactionMock: vi.fn<FinancialApiClient['updateTransaction']>(),
  deleteTransactionMock: vi.fn<FinancialApiClient['deleteTransaction']>(),
  getTransactionsByBrokerMock: vi.fn<FinancialApiClient['getTransactionsByBroker']>(),
  getTransactionsByPortfolioMock: vi.fn<FinancialApiClient['getTransactionsByPortfolio']>(),
  getTransactionTypeEffectsMock: vi.fn<FinancialApiClient['getTransactionTypeEffects']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: {
    getAssetDetails: getAssetDetailsMock,
    addTransaction: addTransactionMock,
    updateTransaction: updateTransactionMock,
    deleteTransaction: deleteTransactionMock,
    getTransactionsByBroker: getTransactionsByBrokerMock,
    getTransactionsByPortfolio: getTransactionsByPortfolioMock,
    getTransactionTypeEffects: getTransactionTypeEffectsMock,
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

const PORTFOLIO_NODE: SelectedNode = {
  nodeType: 'Portfolio',
  brokerName: 'XPI',
  portfolioName: 'Acoes',
}

const BROKER_NODE: SelectedNode = {
  nodeType: 'Broker',
  brokerName: 'XPI',
}

const SUMMARY_ITEM_A: TransactionSummaryItemDto = {
  assetName: 'KLBN4',
  date: '2024-03-15T00:00:00',
  type: 'Buy',
  netCash: -420.5,
}

const SUMMARY_ITEM_B: TransactionSummaryItemDto = {
  assetName: 'PETR4',
  date: '2024-01-10T00:00:00',
  type: 'Sell',
  netCash: 251.0,
}

const TRANSACTION_A: TransactionDto = {
  id: 'aaa',
  date: '2024-03-15T00:00:00',
  type: 'Buy',
  quantity: 100,
  unitPrice: 4.2,
  fees: 0.5,
  withheld: 0,
  netCash: -420.5,
  currency: 'GBP',
  fxRateSnapshot: null,
  amount: null,
  balanceBefore: null,
  realisedGain: null,
}

const TRANSACTION_B: TransactionDto = {
  id: 'bbb',
  date: '2024-01-10T00:00:00',
  type: 'Sell',
  quantity: 50,
  unitPrice: 5.0,
  fees: 1.0,
  withheld: 0,
  netCash: 251.0,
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
  administratorCnpj: null,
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
  totalCredits: 50,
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
  transactions: [TRANSACTION_A, TRANSACTION_B],
  credits: [],
  priceSnapshots: [],
  realisedGains: [],
  corporateActions: [],
  costBasisMethod: 'AverageCost',
  taxJurisdictions: [],
  realisedGainGross: null,
  netFlowsSinceBalance: null,
}

describe('useTransactions', () => {
  beforeEach(() => {
    getAssetDetailsMock.mockReset()
    addTransactionMock.mockReset()
    updateTransactionMock.mockReset()
    deleteTransactionMock.mockReset()
    getTransactionsByBrokerMock.mockReset().mockResolvedValue([])
    getTransactionsByPortfolioMock.mockReset().mockResolvedValue([])
    getTransactionTypeEffectsMock.mockReset().mockResolvedValue([])
    sessionStorage.clear()
  })

  afterEach(() => {
    vi.restoreAllMocks()
  })

  it('returns_initial_empty_state', () => {
    const { wrapper } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useTransactions(), { wrapper })
    expect(result.current.isLoading).toBe(false)
    expect(result.current.asset).toBeNull()
    expect(result.current.error).toBeNull()
    expect(result.current.transactions).toEqual([])
    expect(result.current.isFormVisible).toBe(false)
  })

  it('fetches_asset_details_on_asset_selection', async () => {
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    renderHook(() => useTransactions(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => {
      expect(getAssetDetailsMock).toHaveBeenCalledWith('XPI', 'Acoes', 'KLBN4', 'active')
    })
  })

  it('resolves_asset_via_getAssetDetails_with_historic_scope', async () => {
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    const { wrapper, setNode } = createSelectedNodeWrapper('historic')
    renderHook(() => useTransactions(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => {
      expect(getAssetDetailsMock).toHaveBeenCalledWith('XPI', 'Acoes', 'KLBN4', 'historic')
    })
  })

  it('resets_state_when_non_asset_node_selected', async () => {
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useTransactions(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.asset).not.toBeNull())
    setNode(PORTFOLIO_NODE)
    await waitFor(() => expect(result.current.asset).toBeNull())
    expect(getAssetDetailsMock).toHaveBeenCalledTimes(1)
  })

  it('increments_retry_and_refetches_on_retry', async () => {
    getAssetDetailsMock.mockRejectedValueOnce(new Error('Network error'))
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useTransactions(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.error).toBe('Network error'))
    act(() => result.current.retry())
    await waitFor(() => expect(result.current.asset).not.toBeNull())
    expect(getAssetDetailsMock).toHaveBeenCalledTimes(2)
  })

  it('show_new_form_opens_blank_form_defaulting_date_to_today_and_type_to_buy', async () => {
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useTransactions(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.asset).not.toBeNull())
    pinDate('2026-07-01T00:30:00+01:00')
    act(() => result.current.showNewForm())
    expect(result.current.isFormVisible).toBe(true)
    expect(result.current.editingId).toBeNull()
    expect(result.current.formDate).toBe('2026-07-01')
    expect(result.current.formType).toBe('Buy')
    expect(result.current.formQuantity).toBe('')
    expect(result.current.formUnitPrice).toBe('')
    expect(result.current.formFees).toBe('')
  })

  it('persists date and type after a successful save, for the next new-transaction form', async () => {
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    const updatedAsset = { ...ASSET_DETAILS, transactions: [TRANSACTION_A, TRANSACTION_B] }
    addTransactionMock.mockResolvedValue(updatedAsset)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useTransactions(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.asset).not.toBeNull())
    act(() => result.current.showNewForm())
    act(() => {
      result.current.setFormField('formDate', '2024-06-01')
      result.current.setFormField('formType', 'Sell')
      result.current.setFormField('formQuantity', '10')
      result.current.setFormField('formUnitPrice', '25')
    })
    act(() => result.current.saveForm())
    await waitFor(() => expect(addTransactionMock).toHaveBeenCalledTimes(1))

    act(() => result.current.showNewForm())

    expect(result.current.formDate).toBe('2024-06-01')
    expect(result.current.formType).toBe('Sell')
    expect(result.current.formQuantity).toBe('')
    expect(result.current.formUnitPrice).toBe('')
    expect(result.current.formFees).toBe('')
  })

  async function renderOnAsset() {
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useTransactions(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.asset).not.toBeNull())
    return { result, setNode }
  }

  function fillNewBuy(result: Awaited<ReturnType<typeof renderOnAsset>>['result'], date: string) {
    act(() => result.current.showNewForm())
    act(() => {
      result.current.setFormField('formDate', date)
      result.current.setFormField('formQuantity', '10')
      result.current.setFormField('formUnitPrice', '25')
    })
  }

  it('[AC P71-F02-shared-investment-form-date-01] opens a new transaction on the Investment date', async () => {
    setStoredDefault('investment.date', '2026-11-14')
    const { result } = await renderOnAsset()

    act(() => result.current.showNewForm())

    expect(result.current.formDate).toBe('2026-11-14')
  })

  it('[AC P71-F02-shared-investment-form-date-01] remembers a created transaction date as the Investment date and leaves the CashFlow date', async () => {
    setStoredDefault('cashflow.date', '2026-10-20')
    addTransactionMock.mockResolvedValue(ASSET_DETAILS)
    const { result } = await renderOnAsset()
    fillNewBuy(result, '2026-11-14')

    act(() => result.current.saveForm())

    await waitFor(() => expect(getStoredDefault('investment.date')).toBe('2026-11-14'))
    expect(getStoredDefault('cashflow.date')).toBe('2026-10-20')
  })

  it('[AC P71-F02-shared-investment-form-date-02] keeps the Investment date when another holding is selected', async () => {
    addTransactionMock.mockResolvedValue(ASSET_DETAILS)
    const { result, setNode } = await renderOnAsset()
    fillNewBuy(result, '2026-11-14')
    act(() => result.current.saveForm())
    await waitFor(() => expect(result.current.isFormVisible).toBe(false))

    setNode({ ...ASSET_NODE, assetName: 'PETR4', ticker: 'PETR4' })
    await waitFor(() => expect(getAssetDetailsMock).toHaveBeenCalledWith('XPI', 'Acoes', 'PETR4', 'active'))
    await waitFor(() => expect(result.current.asset).not.toBeNull())
    act(() => result.current.showNewForm())

    expect(result.current.formDate).toBe('2026-11-14')
  })

  it('[AC P71-F02-shared-investment-form-date-04] leaves the Investment date alone when an edit is saved, a create fails or the form is cancelled', async () => {
    setStoredDefault('investment.date', '2026-11-14')
    updateTransactionMock.mockResolvedValue(ASSET_DETAILS)
    addTransactionMock.mockRejectedValue(new Error('Server error'))
    const { result } = await renderOnAsset()
    act(() => result.current.showEditForm(TRANSACTION_A))
    act(() => result.current.setFormField('formDate', '2026-01-02'))
    act(() => result.current.saveForm())
    await waitFor(() => expect(result.current.isFormVisible).toBe(false))
    fillNewBuy(result, '2026-03-03')
    act(() => result.current.saveForm())
    await waitFor(() => expect(addTransactionMock).toHaveBeenCalledTimes(1))
    await waitFor(() => expect(result.current.isSaving).toBe(false))
    act(() => result.current.cancelForm())

    expect(updateTransactionMock).toHaveBeenCalledWith(expect.objectContaining({ date: '2026-01-02' }))
    expect(getStoredDefault('investment.date')).toBe('2026-11-14')
  })

  it.each(['garbage', '2026-02-30'])('[AC P71-F02-shared-investment-form-date-05] opens on today when the stored Investment date is %s', async (stored) => {
    setStoredDefault('investment.date', stored)
    const { result } = await renderOnAsset()
    pinDate('2026-07-01T00:30:00+01:00')

    act(() => result.current.showNewForm())

    expect(result.current.formDate).toBe('2026-07-01')
  })

  it('[AC P71-F02-shared-investment-form-date-05] opens on today when session storage is unavailable', async () => {
    const { result } = await renderOnAsset()
    pinDate('2026-07-01T00:30:00+01:00')
    vi.spyOn(Storage.prototype, 'getItem').mockImplementation(() => {
      throw new Error('SecurityError')
    })

    act(() => result.current.showNewForm())

    expect(result.current.formDate).toBe('2026-07-01')
  })

  it('does not open on the CashFlow date', async () => {
    setStoredDefault('cashflow.date', '2026-10-20')
    const { result } = await renderOnAsset()
    pinDate('2026-07-01T00:30:00+01:00')

    act(() => result.current.showNewForm())

    expect(result.current.formDate).toBe('2026-07-01')
  })

  it('show_edit_form_populates_fields', async () => {
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useTransactions(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.asset).not.toBeNull())
    act(() => result.current.showEditForm(TRANSACTION_A))
    expect(result.current.isFormVisible).toBe(true)
    expect(result.current.editingId).toBe('aaa')
    expect(result.current.formDate).toBe('2024-03-15')
    expect(result.current.formType).toBe('Buy')
    expect(result.current.formQuantity).toBe('100')
    expect(result.current.formUnitPrice).toBe('4.2')
    expect(result.current.formFees).toBe('0.5')
  })

  it('cancel_form_hides_form_and_resets_fields', async () => {
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useTransactions(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.asset).not.toBeNull())
    act(() => result.current.showNewForm())
    expect(result.current.isFormVisible).toBe(true)
    act(() => result.current.cancelForm())
    expect(result.current.isFormVisible).toBe(false)
    expect(result.current.formDate).toBe('')
    expect(result.current.formQuantity).toBe('')
  })

  it('save_new_transaction_calls_add_and_updates_asset', async () => {
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    const updatedAsset = { ...ASSET_DETAILS, transactions: [TRANSACTION_A, TRANSACTION_B] }
    addTransactionMock.mockResolvedValue(updatedAsset)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useTransactions(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.asset).not.toBeNull())
    act(() => result.current.showNewForm())
    act(() => {
      result.current.setFormField('formDate', '2024-06-01')
      result.current.setFormField('formType', 'Buy')
      result.current.setFormField('formQuantity', '50')
      result.current.setFormField('formUnitPrice', '10')
      result.current.setFormField('formFees', '0.5')
    })
    act(() => result.current.saveForm())
    await waitFor(() => expect(addTransactionMock).toHaveBeenCalledWith({
      brokerName: 'XPI',
      portfolioName: 'Acoes',
      assetName: 'KLBN4',
      scope: 'active',
      date: '2024-06-01',
      type: 'Buy',
      quantity: 50,
      unitPrice: 10,
      fees: 0.5,
      withheld: 0,
      amount: null,
      balanceBefore: null,
      specificLotAllocations: null,
    }))
    await waitFor(() => expect(result.current.isFormVisible).toBe(false))
    expect(result.current.asset).toEqual(updatedAsset)
  })

  it('save_edit_transaction_calls_update', async () => {
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    const updatedAsset = { ...ASSET_DETAILS }
    updateTransactionMock.mockResolvedValue(updatedAsset)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useTransactions(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.asset).not.toBeNull())
    act(() => result.current.showEditForm(TRANSACTION_A))
    act(() => {
      result.current.setFormField('formQuantity', '200')
    })
    act(() => result.current.saveForm())
    await waitFor(() => expect(updateTransactionMock).toHaveBeenCalledWith(
      expect.objectContaining({ id: 'aaa', quantity: 200 }),
    ))
    expect(result.current.asset).toEqual(updatedAsset)
  })

  it('requiresLotAllocation is true only for a new Sell/Redemption against a SpecificId broker', async () => {
    const specificIdAsset = { ...ASSET_DETAILS, costBasisMethod: 'SpecificId' as const }
    getAssetDetailsMock.mockResolvedValue(specificIdAsset)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useTransactions(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.asset).not.toBeNull())

    act(() => result.current.showNewForm())
    expect(result.current.requiresLotAllocation).toBe(false)

    act(() => result.current.setFormField('formType', 'Sell'))
    expect(result.current.requiresLotAllocation).toBe(true)

    act(() => result.current.setFormField('formType', 'Buy'))
    expect(result.current.requiresLotAllocation).toBe(false)
  })

  it('requiresLotAllocation is false when editing, even for a Sell against a SpecificId broker', async () => {
    const specificIdAsset = { ...ASSET_DETAILS, costBasisMethod: 'SpecificId' as const }
    getAssetDetailsMock.mockResolvedValue(specificIdAsset)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useTransactions(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.asset).not.toBeNull())

    act(() => result.current.showEditForm(TRANSACTION_B))
    expect(result.current.formType).toBe('Sell')
    expect(result.current.requiresLotAllocation).toBe(false)
  })

  it('save_specificId_sale_with_matching_allocation_includes_specificLotAllocations', async () => {
    const specificIdAsset = { ...ASSET_DETAILS, costBasisMethod: 'SpecificId' as const }
    getAssetDetailsMock.mockResolvedValue(specificIdAsset)
    addTransactionMock.mockResolvedValue(specificIdAsset)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useTransactions(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.asset).not.toBeNull())

    act(() => result.current.showNewForm())
    act(() => {
      result.current.setFormField('formDate', '2026-01-01')
      result.current.setFormField('formType', 'Sell')
      result.current.setFormField('formQuantity', '10')
      result.current.setFormField('formUnitPrice', '5')
      result.current.setLotAllocation('lot-1', '4')
      result.current.setLotAllocation('lot-2', '6')
    })
    act(() => result.current.saveForm())

    await waitFor(() =>
      expect(addTransactionMock).toHaveBeenCalledWith(
        expect.objectContaining({
          specificLotAllocations: [
            { sourceTransactionId: 'lot-1', quantity: 4 },
            { sourceTransactionId: 'lot-2', quantity: 6 },
          ],
        }),
      ),
    )
  })

  it('save_specificId_sale_with_mismatched_allocation_blocks_save', async () => {
    const specificIdAsset = { ...ASSET_DETAILS, costBasisMethod: 'SpecificId' as const }
    getAssetDetailsMock.mockResolvedValue(specificIdAsset)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useTransactions(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.asset).not.toBeNull())

    act(() => result.current.showNewForm())
    act(() => {
      result.current.setFormField('formDate', '2026-01-01')
      result.current.setFormField('formType', 'Sell')
      result.current.setFormField('formQuantity', '10')
      result.current.setFormField('formUnitPrice', '5')
      result.current.setLotAllocation('lot-1', '4')
    })
    act(() => result.current.saveForm())

    expect(addTransactionMock).not.toHaveBeenCalled()
    expect(result.current.saveErrorFields.formLotAllocations).toBeDefined()
    // The #792 pattern: a blocked/rejected save must not discard what was already entered.
    expect(result.current.formLotAllocations).toEqual({ 'lot-1': '4' })
  })

  it('a rejected specificId sale preserves the entered lot allocation', async () => {
    const specificIdAsset = { ...ASSET_DETAILS, costBasisMethod: 'SpecificId' as const }
    getAssetDetailsMock.mockResolvedValue(specificIdAsset)
    addTransactionMock.mockRejectedValue(new Error('Lot already consumed by a concurrent edit.'))
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useTransactions(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.asset).not.toBeNull())

    act(() => result.current.showNewForm())
    act(() => {
      result.current.setFormField('formDate', '2026-01-01')
      result.current.setFormField('formType', 'Sell')
      result.current.setFormField('formQuantity', '10')
      result.current.setFormField('formUnitPrice', '5')
      result.current.setLotAllocation('lot-1', '10')
    })
    act(() => result.current.saveForm())

    await waitFor(() => expect(result.current.saveError).toBe('Lot already consumed by a concurrent edit.'))
    expect(result.current.isFormVisible).toBe(true)
    expect(result.current.formQuantity).toBe('10')
    expect(result.current.formLotAllocations).toEqual({ 'lot-1': '10' })
  })

  it('save_sets_error_on_api_failure', async () => {
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    addTransactionMock.mockRejectedValue(new Error('Server error'))
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useTransactions(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.asset).not.toBeNull())
    act(() => result.current.showNewForm())
    act(() => {
      result.current.setFormField('formDate', '2024-06-01')
      result.current.setFormField('formQuantity', '50')
      result.current.setFormField('formUnitPrice', '10')
    })
    act(() => result.current.saveForm())
    await waitFor(() => expect(result.current.saveError).toBe('Server error'))
    expect(result.current.isFormVisible).toBe(true)
    expect(result.current.isSaving).toBe(false)
  })

  it('save_defaults_fees_to_zero_when_blank', async () => {
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    addTransactionMock.mockResolvedValue(ASSET_DETAILS)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useTransactions(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.asset).not.toBeNull())
    act(() => result.current.showNewForm())
    act(() => {
      result.current.setFormField('formDate', '2024-06-01')
      result.current.setFormField('formQuantity', '50')
      result.current.setFormField('formUnitPrice', '10')
    })
    act(() => result.current.saveForm())
    await waitFor(() =>
      expect(addTransactionMock).toHaveBeenCalledWith(
        expect.objectContaining({ fees: 0 }),
      ),
    )
  })

  it('save_validation_error_when_required_fields_missing', async () => {
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useTransactions(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.asset).not.toBeNull())
    act(() => result.current.showNewForm())
    act(() => result.current.saveForm())
    expect(result.current.saveError).not.toBeNull()
    expect(addTransactionMock).not.toHaveBeenCalled()
  })

  it('delete_transaction_calls_api_and_updates_asset', async () => {
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    const updatedAsset = { ...ASSET_DETAILS, transactions: [TRANSACTION_B] }
    deleteTransactionMock.mockResolvedValue(updatedAsset)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useTransactions(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.asset).not.toBeNull())
    act(() => result.current.deleteTransaction('aaa'))
    await waitFor(() => {
      expect(deleteTransactionMock).toHaveBeenCalledWith({
        brokerName: 'XPI',
        portfolioName: 'Acoes',
        assetName: 'KLBN4',
        scope: 'active',
        id: 'aaa',
      })
      expect(result.current.asset).toEqual(updatedAsset)
    })
  })

  it('delete_transaction_on_a_historic_asset_sends_the_historic_scope', async () => {
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    deleteTransactionMock.mockResolvedValue(ASSET_DETAILS)
    const { wrapper, setNode } = createSelectedNodeWrapper('historic')
    const { result } = renderHook(() => useTransactions(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.asset).not.toBeNull())
    act(() => result.current.deleteTransaction('aaa'))
    await waitFor(() =>
      expect(deleteTransactionMock).toHaveBeenCalledWith(expect.objectContaining({ scope: 'historic', id: 'aaa' })),
    )
  })

  it('delete_failure_sets_delete_error', async () => {
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    deleteTransactionMock.mockRejectedValue(new Error('Delete failed'))
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useTransactions(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.asset).not.toBeNull())
    act(() => result.current.deleteTransaction('aaa'))
    await waitFor(() => expect(result.current.deleteError).toBe('Delete failed'))
    expect(result.current.asset).toEqual(ASSET_DETAILS)
  })

  async function renderLoadedAsset(asset: AssetDetailsDto = ASSET_DETAILS) {
    getAssetDetailsMock.mockResolvedValue(asset)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const rendered = renderHook(() => useTransactions(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(rendered.result.current).toMatchObject({ asset: expect.anything(), typeEffectsLoaded: true }))
    return rendered.result
  }

  it('reports the transaction types as not loaded until they arrive', () => {
    getTransactionTypeEffectsMock.mockReset().mockReturnValue(never())
    const { wrapper } = createSelectedNodeWrapper()

    const { result } = renderHook(() => useTransactions(), { wrapper })

    expect(result.current.typeEffectsLoaded).toBe(false)
  })

  it('shows the asset load message when the asset fails to load', async () => {
    getAssetDetailsMock.mockRejectedValue('unexpected')
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useTransactions(), { wrapper })

    setNode(ASSET_NODE)

    await waitFor(() => expect(result.current.error).toBe('Unable to load asset details.'))
  })

  it.each([
    ['broker', BROKER_NODE, () => getTransactionsByBrokerMock],
    ['portfolio', PORTFOLIO_NODE, () => getTransactionsByPortfolioMock],
  ] as const)('shows the transactions load message when the %s transactions fail to load', async (_, node, mockOf) => {
    mockOf().mockRejectedValue('unexpected')
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useTransactions(), { wrapper })

    setNode(node)

    await waitFor(() => expect(result.current.error).toBe('Unable to load transactions.'))
  })

  it('loads nothing for an asset or portfolio node missing its names', () => {
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useTransactions(), { wrapper })

    setNode({ nodeType: 'Asset', brokerName: 'XPI', portfolioName: 'Acoes' })
    setNode({ nodeType: 'Portfolio', brokerName: 'XPI' })

    expect(getAssetDetailsMock).not.toHaveBeenCalled()
    expect(getTransactionsByPortfolioMock).not.toHaveBeenCalled()
    expect(result.current.isLoading).toBe(false)
  })

  it('clears the loaded asset when a node missing its names is selected', async () => {
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useTransactions(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.asset).not.toBeNull())

    setNode({ nodeType: 'Asset', brokerName: 'XPI', portfolioName: 'Acoes' })

    expect(result.current.asset).toBeNull()
  })

  it('charts an asset from its own transactions', async () => {
    const result = await renderLoadedAsset({ ...ASSET_DETAILS, transactions: [TRANSACTION_A] })

    act(() => result.current.setFilter('all-time'))

    expect(result.current.chartData.some((bucket) => bucket.netInvested === 420.5)).toBe(true)
  })

  it('saves a type that moves no quantity without a quantity or unit price', async () => {
    getTransactionTypeEffectsMock.mockReset().mockResolvedValue([{ type: 'Fee', quantityEffect: 'None', cashEffect: 'Decrease' }])
    addTransactionMock.mockResolvedValue(ASSET_DETAILS)
    const result = await renderLoadedAsset()
    act(() => result.current.showNewForm())
    act(() => {
      result.current.setFormField('formDate', '2024-06-01')
      result.current.setFormField('formType', 'Fee')
      result.current.setFormField('formFees', '3')
    })

    act(() => result.current.saveForm())

    await waitFor(() => expect(addTransactionMock).toHaveBeenCalledWith(expect.objectContaining({ type: 'Fee', quantity: 0, unitPrice: 0 })))
  })

  it('refuses a zero quantity and a zero unit price for a type that moves quantity', async () => {
    getTransactionTypeEffectsMock.mockReset().mockResolvedValue([{ type: 'Buy', quantityEffect: 'Increase', cashEffect: 'Decrease' }])
    const result = await renderLoadedAsset()
    act(() => result.current.showNewForm())
    act(() => {
      result.current.setFormField('formDate', '  ')
      result.current.setFormField('formType', 'Buy')
      result.current.setFormField('formQuantity', '0')
      result.current.setFormField('formUnitPrice', '0')
    })

    act(() => result.current.saveForm())

    expect(result.current.saveErrorFields).toMatchObject({
      formDate: 'Date is required.',
      formQuantity: 'Quantity must be a positive number.',
      formUnitPrice: 'Unit price must be a positive number.',
    })
    expect(addTransactionMock).not.toHaveBeenCalled()
  })

  it('leaves a zero lot allocation out of a specific-ID sale', async () => {
    const specificIdAsset = { ...ASSET_DETAILS, costBasisMethod: 'SpecificId' as const }
    addTransactionMock.mockResolvedValue(specificIdAsset)
    const result = await renderLoadedAsset(specificIdAsset)
    act(() => result.current.showNewForm())
    act(() => {
      result.current.setFormField('formDate', '2026-01-01')
      result.current.setFormField('formType', 'Sell')
      result.current.setFormField('formQuantity', '10')
      result.current.setFormField('formUnitPrice', '5')
      result.current.setLotAllocation('lot-1', '10')
      result.current.setLotAllocation('lot-2', '0')
    })

    act(() => result.current.saveForm())

    await waitFor(() =>
      expect(addTransactionMock).toHaveBeenCalledWith(
        expect.objectContaining({ specificLotAllocations: [{ sourceTransactionId: 'lot-1', quantity: 10 }] }),
      ),
    )
  })

  it('refuses a specific-ID sale with no lot allocated', async () => {
    const result = await renderLoadedAsset({ ...ASSET_DETAILS, costBasisMethod: 'SpecificId' as const })
    act(() => result.current.showNewForm())
    act(() => {
      result.current.setFormField('formDate', '2026-01-01')
      result.current.setFormField('formType', 'Sell')
      result.current.setFormField('formQuantity', '10')
      result.current.setFormField('formUnitPrice', '5')
    })

    act(() => result.current.saveForm())

    expect(result.current.saveErrorFields.formLotAllocations).toBe('Allocate exactly 10 across one or more lots (currently allocated: 0).')
    expect(addTransactionMock).not.toHaveBeenCalled()
  })

  it.each([
    ['  ', '  ', 0, 0],
    ['1.5', '0.75', 1.5, 0.75],
  ])('sends fees %j and withheld %j as %d and %d', async (fees, withheld, expectedFees, expectedWithheld) => {
    addTransactionMock.mockResolvedValue(ASSET_DETAILS)
    const result = await renderLoadedAsset()
    act(() => result.current.showNewForm())
    act(() => {
      result.current.setFormField('formDate', '2024-06-01')
      result.current.setFormField('formQuantity', '50')
      result.current.setFormField('formUnitPrice', '10')
      result.current.setFormField('formFees', fees)
      result.current.setFormField('formWithheld', withheld)
    })

    act(() => result.current.saveForm())

    await waitFor(() => expect(addTransactionMock).toHaveBeenCalledWith(expect.objectContaining({ fees: expectedFees, withheld: expectedWithheld })))
  })

  it('keeps the edit form open when a different transaction is deleted', async () => {
    deleteTransactionMock.mockResolvedValue({ ...ASSET_DETAILS, transactions: [TRANSACTION_A] })
    const result = await renderLoadedAsset()
    act(() => result.current.showEditForm(TRANSACTION_A))

    act(() => result.current.deleteTransaction(TRANSACTION_B.id))
    await waitFor(() => expect(result.current.deletingId).toBeNull())

    expect(result.current.isFormVisible).toBe(true)
  })

  it('does not delete while a portfolio is selected', async () => {
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useTransactions(), { wrapper })
    setNode(PORTFOLIO_NODE)
    await waitFor(() => expect(getTransactionsByPortfolioMock).toHaveBeenCalled())

    act(() => result.current.deleteTransaction(TRANSACTION_B.id))

    expect(deleteTransactionMock).not.toHaveBeenCalled()
  })

  describe('responses for a node the user has already left', () => {
    const OTHER_ASSET_NODE: SelectedNode = { ...ASSET_NODE, assetName: 'TAEE3', ticker: 'TAEE3' }
    const OTHER_DETAILS: AssetDetailsDto = { ...ASSET_DETAILS, name: 'TAEE3', transactions: [TRANSACTION_B] }
    const LEFT_NODE_DETAILS: AssetDetailsDto = { ...ASSET_DETAILS, transactions: [] }

    async function renderOnAsset() {
      const { wrapper, setNode } = createSelectedNodeWrapper()
      const hook = renderHook(() => useTransactions(), { wrapper })
      setNode(ASSET_NODE)
      await waitFor(() => expect(hook.result.current.asset).not.toBeNull())
      return { result: hook.result, setNode }
    }

    async function startPendingLoad() {
      const pending = deferred<AssetDetailsDto>()
      getAssetDetailsMock.mockReturnValueOnce(pending.promise)
      const { wrapper, setNode } = createSelectedNodeWrapper()
      const { result } = renderHook(() => useTransactions(), { wrapper })
      setNode(ASSET_NODE)
      await waitFor(() => expect(getAssetDetailsMock).toHaveBeenCalledOnce())
      return { result, setNode, pending }
    }

    async function startPendingSave() {
      getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
      const pending = deferred<AssetDetailsDto>()
      addTransactionMock.mockReturnValue(pending.promise)
      const { result, setNode } = await renderOnAsset()
      act(() => result.current.showNewForm())
      act(() => {
        result.current.setFormField('formQuantity', '50')
        result.current.setFormField('formUnitPrice', '10')
      })
      act(() => result.current.saveForm())
      expect(addTransactionMock).toHaveBeenCalledOnce()
      return { result, setNode, pending }
    }

    async function startPendingDelete() {
      getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
      const pending = deferred<AssetDetailsDto>()
      deleteTransactionMock.mockReturnValue(pending.promise)
      const { result, setNode } = await renderOnAsset()
      act(() => result.current.deleteTransaction('aaa'))
      expect(deleteTransactionMock).toHaveBeenCalledOnce()
      return { result, setNode, pending }
    }

    async function moveToOtherAssetWithNewFormOpen({ result, setNode }: Awaited<ReturnType<typeof startPendingLoad>>) {
      getAssetDetailsMock.mockResolvedValue(OTHER_DETAILS)
      setNode(OTHER_ASSET_NODE)
      await waitFor(() => expect(result.current.asset).toEqual(OTHER_DETAILS))
      act(() => result.current.showNewForm())
      act(() => result.current.setFormField('formQuantity', '7'))
    }

    function expectOtherAssetUntouched({ result }: Awaited<ReturnType<typeof startPendingLoad>>) {
      expect(result.current.asset).toEqual(OTHER_DETAILS)
      expect(result.current.isFormVisible).toBe(true)
      expect(result.current.formQuantity).toBe('7')
      expect(result.current.isSaving).toBe(false)
      expect(result.current.saveError).toBeNull()
      expect(result.current.deletingId).toBeNull()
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

      expect(result.current.asset).toEqual(LEFT_NODE_DETAILS)
      expect(result.current.deletingId).toBeNull()
      expect(result.current.isFormVisible).toBe(true)
    })
  })

  it('fetches_transactions_on_broker_selection', async () => {
    getTransactionsByBrokerMock.mockResolvedValue([SUMMARY_ITEM_A, SUMMARY_ITEM_B])
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useTransactions(), { wrapper })
    setNode(BROKER_NODE)
    await waitFor(() => expect(getTransactionsByBrokerMock).toHaveBeenCalledWith('XPI', 'active'))
    await waitFor(() => expect(result.current.chartData.length).toBeGreaterThan(0))
  })

  it('charts a broker from its transaction summary', async () => {
    getTransactionsByBrokerMock.mockResolvedValue([SUMMARY_ITEM_A])
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useTransactions(), { wrapper })
    setNode(BROKER_NODE)

    act(() => result.current.setFilter('all-time'))

    await waitFor(() => expect(result.current.chartData.some((bucket) => bucket.netInvested === 420.5)).toBe(true))
  })

  it('fetches_transactions_on_portfolio_selection', async () => {
    getTransactionsByPortfolioMock.mockResolvedValue([SUMMARY_ITEM_A])
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useTransactions(), { wrapper })
    setNode(PORTFOLIO_NODE)
    await waitFor(() =>
      expect(getTransactionsByPortfolioMock).toHaveBeenCalledWith('XPI', 'Acoes', 'active'),
    )
    await waitFor(() => expect(result.current.chartData.length).toBeGreaterThan(0))
  })

  it('fetches_broker_transactions_with_historic_scope', async () => {
    getTransactionsByBrokerMock.mockResolvedValue([SUMMARY_ITEM_A])
    const { wrapper, setNode } = createSelectedNodeWrapper('historic')
    renderHook(() => useTransactions(), { wrapper })
    setNode(BROKER_NODE)
    await waitFor(() => expect(getTransactionsByBrokerMock).toHaveBeenCalledWith('XPI', 'historic'))
  })

  it('fetches_portfolio_transactions_with_historic_scope', async () => {
    getTransactionsByPortfolioMock.mockResolvedValue([SUMMARY_ITEM_A])
    const { wrapper, setNode } = createSelectedNodeWrapper('historic')
    renderHook(() => useTransactions(), { wrapper })
    setNode(PORTFOLIO_NODE)
    await waitFor(() =>
      expect(getTransactionsByPortfolioMock).toHaveBeenCalledWith('XPI', 'Acoes', 'historic'),
    )
  })

  it('transactions_fetch_error_sets_error_state', async () => {
    getTransactionsByBrokerMock.mockRejectedValue(new Error('Network error'))
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useTransactions(), { wrapper })
    setNode(BROKER_NODE)
    await waitFor(() => expect(result.current.error).toBe('Network error'))
  })

  it('set_filter_and_mode_persist_per_node_selection', async () => {
    getTransactionsByBrokerMock.mockResolvedValue([SUMMARY_ITEM_A])
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useTransactions(), { wrapper })

    setNode(BROKER_NODE)
    await waitFor(() => expect(result.current.selectedFilter).toBe('last-12-months'))
    act(() => result.current.setFilter('ytd'))
    act(() => result.current.setChartMode('Line'))
    expect(result.current.selectedFilter).toBe('ytd')
    expect(result.current.selectedChartMode).toBe('Line')

    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.asset).not.toBeNull())
    expect(result.current.selectedFilter).toBe('last-12-months')
    expect(result.current.selectedChartMode).toBe('Bar')

    setNode(BROKER_NODE)
    await waitFor(() => expect(result.current.selectedFilter).toBe('ytd'))
    expect(result.current.selectedChartMode).toBe('Line')
  })
})

describe('buildMonthlyNetInvested', () => {
  it('zero_fills_months_with_no_transactions_across_selected_period', () => {
    const referenceDate = new Date(2024, 2, 15)
    const buckets = buildMonthlyNetInvested([SUMMARY_ITEM_A], 'last-12-months', referenceDate)
    expect(buckets.length).toBe(12)
    const marchBucket = buckets.find((b) => b.month === '03/2024')
    expect(marchBucket?.netInvested).toBe(420.5)
    const emptyMonths = buckets.filter((b) => b.netInvested === 0)
    expect(emptyMonths.length).toBe(11)
  })

  it('nets_buy_minus_sell_within_the_same_month', () => {
    const referenceDate = new Date(2024, 0, 31)
    const buckets = buildMonthlyNetInvested(
      [
        { date: '2024-01-05', netCash: -500 },
        { date: '2024-01-20', netCash: 200 },
      ],
      'ytd',
      referenceDate,
    )
    expect(buckets.length).toBe(1)
    expect(buckets[0].netInvested).toBe(300)
  })

  it('works_identically_for_broker_summary_shape_and_asset_transaction_shape', () => {
    const referenceDate = new Date(2024, 2, 31)
    const summaryResult = buildMonthlyNetInvested([SUMMARY_ITEM_A], 'ytd', referenceDate)
    const assetResult = buildMonthlyNetInvested([TRANSACTION_A], 'ytd', referenceDate)
    expect(summaryResult).toEqual(assetResult)
    expect(summaryResult.some((b) => b.netInvested === 420.5)).toBe(true)
  })

  it('starts the range at the earliest transaction when the all-time filter is selected', () => {
    const referenceDate = new Date(2024, 2, 31)
    const buckets = buildMonthlyNetInvested([SUMMARY_ITEM_A, SUMMARY_ITEM_B], 'all-time', referenceDate)

    expect(buckets[0].month).toBe('01/2024')
    expect(buckets[buckets.length - 1].month).toBe('03/2024')
  })

  it('starts the range at the earliest transaction even when it is listed first', () => {
    const referenceDate = new Date(2024, 2, 31)
    const buckets = buildMonthlyNetInvested([SUMMARY_ITEM_B, SUMMARY_ITEM_A], 'all-time', referenceDate)

    expect(buckets[0].month).toBe('01/2024')
  })

  it('starts the range at the reference month when the all-time filter is selected with no transactions', () => {
    const referenceDate = new Date(2024, 2, 31)
    const buckets = buildMonthlyNetInvested([], 'all-time', referenceDate)

    expect(buckets.length).toBe(1)
    expect(buckets[0].month).toBe('03/2024')
    expect(buckets[0].netInvested).toBe(0)
  })
})
