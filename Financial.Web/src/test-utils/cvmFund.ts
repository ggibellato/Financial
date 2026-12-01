import type { AssetDetailsDto, AssetPriceSeriesDto, AssetPriceSnapshotDto, TransactionDto } from '../api/types'

function buy(id: string, date: string, quantity: number, unitPrice: number, fees: number): TransactionDto {
  return {
    id,
    date: `${date}T00:00:00`,
    type: 'Buy',
    quantity,
    unitPrice,
    fees,
    withheld: 0,
    netCash: -(quantity * unitPrice + fees),
    currency: 'BRL',
    fxRateSnapshot: null,
    amount: null,
    balanceBefore: null,
    realisedGain: null,
  }
}

function manualPrice(date: string, price: number): AssetPriceSnapshotDto {
  return {
    date,
    price,
    currency: 'BRL',
    isManual: true,
    netFlowsSincePrevious: null,
    retrievedAt: `${date}T12:00:00Z`,
    source: 'Manual',
    sourceReference: null,
    valuationMethod: 'Unspecified',
  }
}

export const FIRST_BUY_ID = 'buy-first'
export const SECOND_BUY_ID = 'buy-second'

export function recalculableFund(overrides: Partial<AssetDetailsDto> = {}): AssetDetailsDto {
  return {
    name: 'GUEP',
    brokerName: 'XPI',
    portfolioName: 'Fundos',
    ticker: 'GUEP',
    isin: '',
    cnpj: '11222333000181',
    administratorCnpj: null,
    exchange: 'BVMF',
    currency: 'BRL',
    country: 'BR',
    localTypeCode: '',
    class: 'Fund',
    valuationMethod: 'Unspecified',
    isTrackedByBalance: false,
    isPricedFromCvm: true,
    canRecalculateQuotas: true,
    incomePolicy: 'Unknown',
    quantity: 150,
    averagePrice: 2.33,
    averageSellPrice: null,
    positionType: 'Long',
    totalBought: 355,
    totalSold: 0,
    totalCredits: 0,
    realisedGainLoss: 0,
    realisedGainLossSharesOnly: 0,
    marketValue: null,
    costOfUnitsHeld: 350,
    unrealisedGain: null,
    resultPercent: null,
    resultWithCreditsPercent: null,
    priceAsOfDate: null,
    marketStatus: 'Current',
    priceOnlyReturn: null,
    totalReturn: null,
    transactions: [buy(FIRST_BUY_ID, '2026-09-01', 100, 2, 5), buy(SECOND_BUY_ID, '2026-09-15', 50, 3, 0)],
    credits: [],
    priceSnapshots: [manualPrice('2026-09-27', 9), manualPrice('2026-09-30', 9), manualPrice('2026-11-27', 9)],
    realisedGains: [],
    corporateActions: [],
    costBasisMethod: 'AverageCost',
    taxJurisdictions: [],
    realisedGainGross: null,
    netFlowsSinceBalance: null,
    ...overrides,
  }
}

export const RECALCULATION_TODAY = '2026-11-27T12:00:00Z'

export const OPENING_MONTHS = ['2026-08', '2026-09', '2026-11']

export const OPENING_SERIES: AssetPriceSeriesDto = {
  prices: [
    { date: '2026-09-01', price: 2.5 },
    { date: '2026-09-15', price: 3 },
    { date: '2026-09-30', price: 3.25 },
    { date: '2026-11-26', price: 3.5 },
  ],
  issue: null,
}
