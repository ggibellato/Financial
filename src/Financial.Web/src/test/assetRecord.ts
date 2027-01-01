import type { AssetComparisonLineDto, AssetFigureDto, AssetRecordComparisonDto, AssetRecordDto, AssetRecordLineDto } from '../api/types'
import type { AssetSuggestions } from '../hooks/useAssetSuggestions'

export function assetRecordLine(fields: Pick<AssetRecordLineDto, 'assetLineId' | 'name'> & Partial<AssetRecordLineDto>): AssetRecordLineDto {
  return { section: 'UnitedKingdom', currency: 'GBP', note: null, isActive: true, value: null, ...fields }
}

export function assetRecord(fields: Partial<AssetRecordDto> = {}): AssetRecordDto {
  return {
    id: 'r1',
    date: '2026-07-01',
    lines: [],
    totals: [
      { section: 'Brazil', currency: 'BRL', total: null },
      { section: 'UnitedKingdom', currency: 'GBP', total: null },
    ],
    ...fields,
  }
}

export function assetFigure(amount: number | null, changePercent: number | null = null): AssetFigureDto {
  return { amount, changePercent }
}

export function assetComparisonLine(
  fields: Pick<AssetComparisonLineDto, 'assetLineId' | 'name' | 'figures'> & Partial<AssetComparisonLineDto>,
): AssetComparisonLineDto {
  return { section: 'UnitedKingdom', currency: 'GBP', note: null, isActive: true, ...fields }
}

export function assetRecordComparison(fields: Partial<AssetRecordComparisonDto> = {}): AssetRecordComparisonDto {
  return { records: [], lines: [], totals: [], hasLaterRecords: false, ...fields }
}

export const NOTHING_SUGGESTED: AssetSuggestions = { suggestions: [], notSuggested: [], isLoading: false, hasFailed: false, retry: () => {} }

export function chipSuggestion(suggestedValue: number) {
  return { assetLineId: 'l1', suggestedValue, sourceDescription: 'Chase balance on 1 Jan 2027' }
}

export const CHIP_LINE = assetRecordLine({ assetLineId: 'l1', name: 'Chip', note: 'Two ISA accounts' })
export const COVER_LINE = assetRecordLine({ assetLineId: 'l2', name: 'Cover', section: 'LifeInsurance' })
export const JANUARY_RECORD = assetRecord({ id: 'r2', date: '2027-01-01', lines: [{ ...CHIP_LINE, value: 200 }, COVER_LINE] })
export const JULY_RECORD = assetRecord({ id: 'r1', date: '2026-07-01', lines: [{ ...CHIP_LINE, value: 100 }, COVER_LINE] })
export const NEW_ASSET_RECORD = assetRecord({ id: null, date: null, lines: [CHIP_LINE, COVER_LINE] })
export const STARTED_ASSET_RECORD = assetRecord({ id: null, date: null, lines: [{ ...CHIP_LINE, value: 200 }, COVER_LINE] })
export const RECORD_SUMMARIES = [
  { id: 'r2', date: '2027-01-01' },
  { id: 'r1', date: '2026-07-01' },
]
