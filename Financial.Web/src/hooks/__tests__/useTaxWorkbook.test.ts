import { act, renderHook, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { TaxWorkbookAssetDto, TaxWorkbookDto, TaxWorkbookOptionDto } from '../../api/types'
import { assetGroupKey, useTaxWorkbook } from '../useTaxWorkbook'
import { deferred } from '../../test-utils/deferred'

const { getTaxWorkbookOptionsMock, getTaxWorkbookMock } = vi.hoisted(() => ({
  getTaxWorkbookOptionsMock: vi.fn<FinancialApiClient['getTaxWorkbookOptions']>(),
  getTaxWorkbookMock: vi.fn<FinancialApiClient['getTaxWorkbook']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: {
    getTaxWorkbookOptions: getTaxWorkbookOptionsMock,
    getTaxWorkbook: getTaxWorkbookMock,
  } as Partial<FinancialApiClient>,
}))

const { downloadCsvMock } = vi.hoisted(() => ({
  downloadCsvMock: vi.fn(),
}))

vi.mock('../../utils/taxWorkbookCsv', async (importOriginal) => ({
  ...(await importOriginal<typeof import('../../utils/taxWorkbookCsv')>()),
  downloadCsv: downloadCsvMock,
}))

const OPTIONS: TaxWorkbookOptionDto[] = [
  { jurisdiction: 'BR', taxYear: '2025' },
  { jurisdiction: 'BR', taxYear: '2026' },
  { jurisdiction: 'UK', taxYear: '2025/26' },
]

function buildWorkbook(overrides: Partial<TaxWorkbookDto> = {}): TaxWorkbookDto {
  return {
    jurisdiction: 'BR',
    taxYear: '2025',
    entries: [],
    categoryTotals: [],
    assets: [],
    calculationStatus: null,
    ...overrides,
  }
}

function buildAsset(overrides: Partial<TaxWorkbookAssetDto> = {}): TaxWorkbookAssetDto {
  return {
    assetName: 'Asset A',
    ticker: 'AAA',
    brokerName: 'XPI',
    portfolioName: 'Default',
    scope: 'Active',
    totalProceeds: null,
    totalCostBasis: null,
    totalGainLoss: null,
    totalGrossAmount: 100,
    totalWithheldAmount: 10,
    totalNetAmount: 90,
    entries: [
      {
        id: '1',
        date: '2025-06-01',
        eventCategory: 'Dividend',
        proceeds: null,
        costBasis: null,
        gainLoss: null,
        grossAmount: 100,
        withheldAmount: 10,
        netAmount: 90,
        calculationStatus: 'Final',
        evidenceReference: 'evidence-1',
        taxRuleLabel: null,
      },
    ],
    ...overrides,
  }
}

describe('useTaxWorkbook', () => {
  beforeEach(() => {
    vi.resetAllMocks()
  })

  it('loads options and defaults selection to the first one, then fetches its workbook', async () => {
    getTaxWorkbookOptionsMock.mockResolvedValue(OPTIONS)
    getTaxWorkbookMock.mockResolvedValue(buildWorkbook())

    const { result } = renderHook(() => useTaxWorkbook())

    expect(result.current.isLoadingOptions).toBe(true)

    await waitFor(() => expect(result.current.isLoadingOptions).toBe(false))
    expect(result.current.jurisdiction).toBe('BR')
    expect(result.current.taxYear).toBe('2025')
    expect(result.current.jurisdictions).toEqual(['BR', 'UK'])
    expect(result.current.taxYearsForJurisdiction).toEqual(['2025', '2026'])

    await waitFor(() => expect(getTaxWorkbookMock).toHaveBeenCalledWith('BR', '2025'))
    await waitFor(() => expect(result.current.workbook).not.toBeNull())
  })

  it('selecting a jurisdiction resets the tax year to that jurisdiction\'s first option', async () => {
    getTaxWorkbookOptionsMock.mockResolvedValue(OPTIONS)
    getTaxWorkbookMock.mockResolvedValue(buildWorkbook())

    const { result } = renderHook(() => useTaxWorkbook())
    await waitFor(() => expect(result.current.isLoadingOptions).toBe(false))

    result.current.selectJurisdiction('UK')

    await waitFor(() => expect(result.current.jurisdiction).toBe('UK'))
    expect(result.current.taxYear).toBe('2025/26')
    await waitFor(() => expect(getTaxWorkbookMock).toHaveBeenCalledWith('UK', '2025/26'))
  })

  it('selecting a tax year keeps the current jurisdiction and refetches', async () => {
    getTaxWorkbookOptionsMock.mockResolvedValue(OPTIONS)
    getTaxWorkbookMock.mockResolvedValue(buildWorkbook())

    const { result } = renderHook(() => useTaxWorkbook())
    await waitFor(() => expect(result.current.isLoadingOptions).toBe(false))

    result.current.selectTaxYear('2026')

    await waitFor(() => expect(result.current.taxYear).toBe('2026'))
    expect(result.current.jurisdiction).toBe('BR')
    await waitFor(() => expect(getTaxWorkbookMock).toHaveBeenCalledWith('BR', '2026'))
  })

  it('surfaces an options load error and retries on demand', async () => {
    getTaxWorkbookOptionsMock.mockRejectedValueOnce(new Error('boom'))
    getTaxWorkbookOptionsMock.mockResolvedValueOnce(OPTIONS)
    getTaxWorkbookMock.mockResolvedValue(buildWorkbook())

    const { result } = renderHook(() => useTaxWorkbook())

    await waitFor(() => expect(result.current.optionsError).toBe('boom'))
    expect(result.current.isLoadingOptions).toBe(false)

    result.current.retryOptions()

    await waitFor(() => expect(result.current.optionsError).toBeNull())
    expect(result.current.jurisdictions).toEqual(['BR', 'UK'])
  })

  it('surfaces a workbook load error and retries on demand', async () => {
    getTaxWorkbookOptionsMock.mockResolvedValue(OPTIONS)
    getTaxWorkbookMock.mockRejectedValueOnce(new Error('workbook failed'))
    getTaxWorkbookMock.mockResolvedValueOnce(buildWorkbook())

    const { result } = renderHook(() => useTaxWorkbook())

    await waitFor(() => expect(result.current.workbookError).toBe('workbook failed'))
    expect(result.current.isLoadingWorkbook).toBe(false)

    result.current.retryWorkbook()

    await waitFor(() => expect(result.current.workbookError).toBeNull())
    expect(result.current.workbook).not.toBeNull()
  })

  it('with no options at all, never attempts a workbook fetch', async () => {
    getTaxWorkbookOptionsMock.mockResolvedValue([])

    const { result } = renderHook(() => useTaxWorkbook())

    await waitFor(() => expect(result.current.isLoadingOptions).toBe(false))
    expect(result.current.jurisdictions).toEqual([])
    expect(result.current.jurisdiction).toBeNull()
    expect(getTaxWorkbookMock).not.toHaveBeenCalled()
  })

  it('hasAssets is false for an empty workbook and exportCsv then does nothing', async () => {
    getTaxWorkbookOptionsMock.mockResolvedValue(OPTIONS)
    getTaxWorkbookMock.mockResolvedValue(buildWorkbook())

    const { result } = renderHook(() => useTaxWorkbook())
    await waitFor(() => expect(result.current.workbook).not.toBeNull())

    expect(result.current.hasAssets).toBe(false)

    result.current.exportCsv()
    expect(downloadCsvMock).not.toHaveBeenCalled()
  })

  it('exportCsv downloads the CSV when the workbook has assets', async () => {
    getTaxWorkbookOptionsMock.mockResolvedValue(OPTIONS)
    getTaxWorkbookMock.mockResolvedValue(buildWorkbook({ assets: [buildAsset({ assetName: 'Asset A', ticker: 'AAA' })] }))

    const { result } = renderHook(() => useTaxWorkbook())
    await waitFor(() => expect(result.current.hasAssets).toBe(true))

    result.current.exportCsv()

    expect(downloadCsvMock).toHaveBeenCalledWith(
      'tax-workbook-BR-2025.csv',
      'Date,Jurisdiction,TaxYear,Asset,Ticker,Broker,EventCategory,Proceeds,CostBasis,GainLoss,GrossAmount,WithheldAmount,NetAmount,Currency,EvidenceReference\r\n'
        + '2025-06-01,BR,2025,Asset A,AAA,XPI,Dividend,,,,100,10,90,BRL,evidence-1',
    )
  })

  it('toggleAsset expands and collapses one asset', async () => {
    const groupA = buildAsset({ assetName: 'Asset A' })
    const groupB = buildAsset({ assetName: 'Asset B' })
    getTaxWorkbookOptionsMock.mockResolvedValue(OPTIONS)
    getTaxWorkbookMock.mockResolvedValue(buildWorkbook({ assets: [groupA, groupB] }))

    const { result } = renderHook(() => useTaxWorkbook())
    await waitFor(() => expect(result.current.hasAssets).toBe(true))
    expect(result.current.expandedAssetKeys.size).toBe(0)

    act(() => result.current.toggleAsset(assetGroupKey(groupA)))
    expect([...result.current.expandedAssetKeys]).toEqual([assetGroupKey(groupA)])

    act(() => result.current.toggleAsset(assetGroupKey(groupA)))
    expect(result.current.expandedAssetKeys.size).toBe(0)
  })

  it('expandAllAssets opens every asset and collapseAllAssets closes them', async () => {
    const groups = [buildAsset({ assetName: 'Asset A' }), buildAsset({ assetName: 'Asset B' })]
    getTaxWorkbookOptionsMock.mockResolvedValue(OPTIONS)
    getTaxWorkbookMock.mockResolvedValue(buildWorkbook({ assets: groups }))

    const { result } = renderHook(() => useTaxWorkbook())
    await waitFor(() => expect(result.current.hasAssets).toBe(true))

    act(() => result.current.expandAllAssets())
    expect([...result.current.expandedAssetKeys]).toEqual(groups.map(assetGroupKey))

    act(() => result.current.collapseAllAssets())
    expect(result.current.expandedAssetKeys.size).toBe(0)
  })

  it('selecting another tax year drops the previous workbook and shows the new one collapsed', async () => {
    const nextYear = deferred<TaxWorkbookDto>()
    getTaxWorkbookOptionsMock.mockResolvedValue(OPTIONS)
    getTaxWorkbookMock.mockResolvedValueOnce(buildWorkbook({ assets: [buildAsset()] })).mockReturnValueOnce(nextYear.promise)

    const { result } = renderHook(() => useTaxWorkbook())
    await waitFor(() => expect(result.current.hasAssets).toBe(true))
    act(() => result.current.expandAllAssets())

    act(() => result.current.selectTaxYear('2026'))

    expect(result.current.workbook).toBeNull()
    expect(result.current.hasAssets).toBe(false)

    act(() => nextYear.resolve(buildWorkbook({ taxYear: '2026', assets: [buildAsset()] })))

    await waitFor(() => expect(result.current.workbook?.taxYear).toBe('2026'))
    expect(result.current.expandedAssetKeys.size).toBe(0)
  })

  it('ignores a workbook that arrives after a newer selection', async () => {
    const firstYear = deferred<TaxWorkbookDto>()
    getTaxWorkbookOptionsMock.mockResolvedValue(OPTIONS)
    getTaxWorkbookMock
      .mockReturnValueOnce(firstYear.promise)
      .mockResolvedValueOnce(buildWorkbook({ taxYear: '2026' }))

    const { result } = renderHook(() => useTaxWorkbook())
    await waitFor(() => expect(getTaxWorkbookMock).toHaveBeenCalledTimes(1))

    act(() => result.current.selectTaxYear('2026'))
    await waitFor(() => expect(result.current.workbook?.taxYear).toBe('2026'))

    await act(async () => firstYear.resolve(buildWorkbook({ taxYear: '2025' })))

    expect(result.current.workbook?.taxYear).toBe('2026')
  })

  it('assetGroupKey tells apart the same asset in the active and historic trees', () => {
    expect(assetGroupKey(buildAsset({ scope: 'Active' }))).not.toBe(assetGroupKey(buildAsset({ scope: 'Historic' })))
  })

  it('reports the workbook loading only while it loads', async () => {
    const pendingWorkbook = deferred<TaxWorkbookDto>()
    getTaxWorkbookOptionsMock.mockResolvedValue(OPTIONS)
    getTaxWorkbookMock.mockReturnValue(pendingWorkbook.promise)

    const { result } = renderHook(() => useTaxWorkbook())
    expect(result.current.isLoadingWorkbook).toBe(false)

    await waitFor(() => expect(result.current.isLoadingWorkbook).toBe(true))
    pendingWorkbook.resolve(buildWorkbook())
    await waitFor(() => expect(result.current.workbook).not.toBeNull())
    expect(result.current.isLoadingWorkbook).toBe(false)
  })
})
