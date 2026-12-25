import type { BensEDireitosRequest } from '../api/financialApiClient'
import type { BensEDireitosDto } from '../api/types'

export const BTCI11_TEXT =
  'BTCI11, BTG PACTUAL CREDITO IMOBILIARIO - FUNDO DE CRI, BTG PACTUAL SERVICOS FINANCEIROS 59.281.253/0001-23, ' +
  'XP INVESTIMENTOS CCTVM S/A 02.332.886/0001-04. CUSTO MEDIO: R$ 10,26 TOTAL DE COTAS: 365'

export function bensEDireitosRequest(overrides: Partial<BensEDireitosRequest> = {}): BensEDireitosRequest {
  return {
    brokerName: 'XPI',
    portfolioName: 'FII',
    assetName: 'BTCI11',
    scope: 'Historic',
    jurisdiction: 'BR',
    taxYear: '2025',
    ...overrides,
  }
}

export function bensEDireitos(overrides: Partial<BensEDireitosDto> = {}): BensEDireitosDto {
  return {
    ticker: 'BTCI11',
    fundCnpj: '09552812000114',
    variation: 'A',
    text: BTCI11_TEXT,
    message: null,
    yearEnd: { date: '2025-12-31', quantity: 365, averageCost: 10.26, situationValue: 3744.9 },
    previousYearEnd: { date: '2024-12-31', quantity: 300, averageCost: 10.1, situationValue: 3030 },
    combinedAssets: ['BTCI11'],
    warnings: [],
    ...overrides,
  }
}
