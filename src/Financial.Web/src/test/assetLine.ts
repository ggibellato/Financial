import type { AssetLineBrokerDto, AssetLineDto } from '../api/types'

export function assetLine(fields: Pick<AssetLineDto, 'id' | 'name'> & Partial<AssetLineDto>): AssetLineDto {
  return { section: 'UnitedKingdom', currency: 'GBP', note: null, isActive: true, hasValues: false, sourceAccountId: null, sourceBroker: null, ...fields }
}

export function assetLineBroker(name: string, currency: string, portfolios: string[], historic: string[] = []): AssetLineBrokerDto {
  return {
    name,
    currency,
    portfolios: [...portfolios.map((portfolio) => ({ name: portfolio, isHistoric: false })), ...historic.map((portfolio) => ({ name: portfolio, isHistoric: true }))],
  }
}
