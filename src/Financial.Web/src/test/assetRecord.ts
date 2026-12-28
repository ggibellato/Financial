import type { AssetRecordDto, AssetRecordLineDto } from '../api/types'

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
