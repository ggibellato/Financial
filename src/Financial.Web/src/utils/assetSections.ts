export interface AssetSection {
  value: string
  label: string
  currencies: readonly string[]
  initialCurrency: string
}

export const ASSET_SECTIONS: readonly AssetSection[] = [
  { value: 'Brazil', label: 'Brazil', currencies: ['BRL'], initialCurrency: 'BRL' },
  { value: 'UnitedKingdom', label: 'United Kingdom', currencies: ['GBP'], initialCurrency: 'GBP' },
  { value: 'LifeInsurance', label: 'Life insurance', currencies: ['BRL', 'GBP'], initialCurrency: 'GBP' },
]

export function assetSection(value: string): AssetSection {
  return ASSET_SECTIONS.find((section) => section.value === value) ?? ASSET_SECTIONS[0]
}
