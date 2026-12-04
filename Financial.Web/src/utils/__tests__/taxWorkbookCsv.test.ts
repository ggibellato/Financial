import { afterEach, describe, expect, it, vi } from 'vitest'
import type { TaxWorkbookAssetDto, TaxWorkbookDto, TaxWorkbookEntryDto } from '../../api/types'
import { buildTaxWorkbookCsv, buildTaxWorkbookCsvFilename, downloadCsv } from '../taxWorkbookCsv'

function buildWorkbook(overrides: Partial<TaxWorkbookDto> = {}): TaxWorkbookDto {
  return {
    jurisdiction: 'BR',
    taxYear: '2026',
    entries: [],
    categoryTotals: [],
    assets: [],
    calculationStatus: null,
    ...overrides,
  }
}

function buildEntry(overrides: Partial<TaxWorkbookEntryDto> = {}): TaxWorkbookEntryDto {
  return {
    id: '1',
    date: '2026-01-01',
    eventCategory: 'Dividend',
    proceeds: null,
    costBasis: null,
    gainLoss: null,
    grossAmount: 10,
    withheldAmount: 0,
    netAmount: 10,
    calculationStatus: 'Final',
    evidenceReference: 'ev-1',
    taxRuleLabel: null,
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
    totalGrossAmount: null,
    totalWithheldAmount: null,
    totalNetAmount: null,
    entries: [buildEntry()],
    ...overrides,
  }
}

function dataRows(csv: string): string[] {
  return csv.split('\r\n').slice(1)
}

describe('buildTaxWorkbookCsv', () => {
  it('[AC P72-F02-tax-page-by-asset-08] produces the 15 columns in order, with asset, ticker and broker after the tax year', () => {
    const header = buildTaxWorkbookCsv(buildWorkbook()).split('\r\n')[0]

    expect(header.split(',')).toEqual([
      'Date',
      'Jurisdiction',
      'TaxYear',
      'Asset',
      'Ticker',
      'Broker',
      'EventCategory',
      'Proceeds',
      'CostBasis',
      'GainLoss',
      'GrossAmount',
      'WithheldAmount',
      'NetAmount',
      'Currency',
      'EvidenceReference',
    ])
  })

  it('[AC P51-F04-react-tax-reporting-03] [AC P72-F02-tax-page-by-asset-08] emits one row per event in asset order, then each asset\'s event order, naming its asset and keeping the evidence reference last', () => {
    const csv = buildTaxWorkbookCsv(
      buildWorkbook({
        assets: [
          buildAsset({
            assetName: 'Asset A',
            ticker: 'AAA',
            brokerName: 'XPI',
            entries: [
              buildEntry({ date: '2026-06-01', grossAmount: 100, withheldAmount: 10, netAmount: 90, evidenceReference: 'ev-1' }),
              buildEntry({
                date: '2026-07-01',
                eventCategory: 'CapitalGain',
                proceeds: 500,
                costBasis: 400,
                gainLoss: 100,
                grossAmount: null,
                withheldAmount: null,
                netAmount: null,
                evidenceReference: 'ev-2',
              }),
            ],
          }),
          buildAsset({
            assetName: 'Asset B',
            ticker: 'BBB',
            brokerName: 'Trading 212',
            entries: [buildEntry({ date: '2026-03-01', evidenceReference: 'ev-3' })],
          }),
        ],
      }),
    )

    expect(dataRows(csv)).toEqual([
      '2026-06-01,BR,2026,Asset A,AAA,XPI,Dividend,,,,100,10,90,BRL,ev-1',
      '2026-07-01,BR,2026,Asset A,AAA,XPI,CapitalGain,500,400,100,,,,BRL,ev-2',
      '2026-03-01,BR,2026,Asset B,BBB,Trading 212,Dividend,,,,10,0,10,BRL,ev-3',
    ])
  })

  it('derives GBP for UK and BRL for BR', () => {
    const ukCsv = buildTaxWorkbookCsv(buildWorkbook({ jurisdiction: 'UK', taxYear: '2025/26', assets: [buildAsset()] }))

    expect(dataRows(ukCsv)[0]).toContain(',GBP,')
  })

  it('quotes a field containing a comma', () => {
    const csv = buildTaxWorkbookCsv(buildWorkbook({ assets: [buildAsset({ assetName: 'Fundo, Classe A' })] }))

    expect(dataRows(csv)[0]).toContain(',"Fundo, Classe A",')
  })

  it('doubles a quote inside a field', () => {
    const csv = buildTaxWorkbookCsv(buildWorkbook({ assets: [buildAsset({ assetName: 'Fundo "Special"' })] }))

    expect(dataRows(csv)[0]).toContain(',"Fundo ""Special""",')
  })
})

describe('buildTaxWorkbookCsvFilename', () => {
  it('replaces a UK tax year\'s slash with a dash', () => {
    expect(buildTaxWorkbookCsvFilename('UK', '2025/26')).toBe('tax-workbook-UK-2025-26.csv')
  })

  it('leaves a BR tax year unchanged', () => {
    expect(buildTaxWorkbookCsvFilename('BR', '2026')).toBe('tax-workbook-BR-2026.csv')
  })
})

describe('downloadCsv', () => {
  const { createObjectURL, revokeObjectURL } = URL

  afterEach(() => {
    Object.assign(URL, { createObjectURL, revokeObjectURL })
    vi.restoreAllMocks()
  })

  it('saves the text as a CSV file of the given name and leaves nothing behind', async () => {
    const createObjectURL = vi.fn<(blob: Blob) => string>(() => 'blob:csv')
    const revokeObjectURL = vi.fn()
    Object.assign(URL, { createObjectURL, revokeObjectURL })
    const clicks: { download: string; href: string; attached: boolean }[] = []
    vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
      clicks.push({ download: this.download, href: this.href, attached: document.body.contains(this) })
    })

    downloadCsv('tax.csv', 'a,b')

    expect(clicks).toEqual([{ download: 'tax.csv', href: 'blob:csv', attached: true }])
    const blob = createObjectURL.mock.calls[0][0]
    expect(blob.type).toBe('text/csv;charset=utf-8;')
    expect(await blob.text()).toBe('a,b')
    expect(document.body.querySelector('a')).toBeNull()
    expect(revokeObjectURL).toHaveBeenCalledWith('blob:csv')
  })
})
