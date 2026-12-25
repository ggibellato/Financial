import type { AssetPriceSnapshotDto } from '../api/types'

export type PriceSource = AssetPriceSnapshotDto['source']

export const SOURCE_LABELS: Record<PriceSource, string> = {
  Unknown: 'Unknown',
  Manual: 'Manual',
  ProviderValuation: 'Provider valuation',
  Google: 'Google',
  Yahoo: 'Yahoo',
  StatusInvest: 'StatusInvest',
  DicionarioDoInvestidor: 'Dicionario do Investidor',
  Redentia: 'Redentia',
  TesouroTransparente: 'Tesouro Transparente',
  Cvm: 'CVM',
}
