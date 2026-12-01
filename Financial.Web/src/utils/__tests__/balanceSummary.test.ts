import { describe, expect, it } from 'vitest'
import { netFlowsNote } from '../balanceSummary'

describe('netFlowsNote', () => {
  it('[AC P69-F04-balance-holding-valuation-and-performance-01] adds net deposits since the balance', () => {
    const note = netFlowsNote('2026-11-01', 1000, 'BRL')

    expect(note?.lead).toBe('Balance of 01/11/2026 plus')
    expect(note?.amount).toMatch(/^R\$\s?1,000\.00$/)
    expect(note?.trail).toBe('net deposits since.')
  })

  it('subtracts net withdrawals since the balance', () => {
    const note = netFlowsNote('2026-11-01', -500, 'BRL')

    expect(note?.lead).toBe('Balance of 01/11/2026 minus')
    expect(note?.amount).toMatch(/^R\$\s?500\.00$/)
    expect(note?.trail).toBe('net withdrawals since.')
  })

  it('has no note without flows since the balance or without a balance', () => {
    expect(netFlowsNote('2026-11-01', 0, 'BRL')).toBeNull()
    expect(netFlowsNote('2026-11-01', null, 'BRL')).toBeNull()
    expect(netFlowsNote(null, 1000, 'BRL')).toBeNull()
  })
})
