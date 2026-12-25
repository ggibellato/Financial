import type { CostBasisMethod } from '../api/types'

export const COST_BASIS_METHOD_LABELS: Record<CostBasisMethod, string> = {
  AverageCost: 'Average cost',
  FIFO: 'FIFO',
  SpecificId: 'Specific ID',
  ProportionalCost: 'Proportional cost',
}

export const COST_BASIS_METHODS: CostBasisMethod[] = ['AverageCost', 'FIFO', 'SpecificId']
