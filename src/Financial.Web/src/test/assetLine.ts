import type { AssetLineDto } from '../api/types'

export function assetLine(fields: Pick<AssetLineDto, 'id' | 'name'> & Partial<AssetLineDto>): AssetLineDto {
  return { section: 'UnitedKingdom', currency: 'GBP', note: null, isActive: true, hasValues: false, sourceAccountId: null, ...fields }
}
