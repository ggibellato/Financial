import type { PortfolioBreakdownItemDto } from '../api/types'

type AssetBreakdown = PortfolioBreakdownItemDto['assets'][number]

export function assetBreakdown(overrides: Partial<AssetBreakdown> = {}): AssetBreakdown {
  return { assetName: 'BBAS3', totalInvested: 100, marketValue: 120, segment: null, ...overrides }
}

export function portfolioBreakdown(overrides: Partial<PortfolioBreakdownItemDto> = {}): PortfolioBreakdownItemDto {
  return { portfolioName: 'Acoes', arcaBucket: null, totalInvested: 100, marketValue: 120, assets: [assetBreakdown()], ...overrides }
}
