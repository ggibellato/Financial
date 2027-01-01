import { describe, expect, it } from 'vitest'
import { portfolioBreakdown } from '../../test/portfolioBreakdown'
import { groupByArcaBucket, sumAmounts, toChartEntries } from '../brokerBreakdown'

describe('sumAmounts', () => {
  it('leaves holdings without a current value out of the current value only', () => {
    expect(
      sumAmounts([
        { totalInvested: 100, marketValue: 150 },
        { totalInvested: 40, marketValue: null },
      ]),
    ).toEqual({ totalInvested: 140, marketValue: 150 })
  })

  it('has no current value when no holding has one', () => {
    expect(sumAmounts([{ totalInvested: 40, marketValue: null }])).toEqual({ totalInvested: 40, marketValue: null })
  })
})

describe('toChartEntries', () => {
  it('works out each share against its own total', () => {
    const entries = toChartEntries([
      { name: 'A', totalInvested: 100, marketValue: 300 },
      { name: 'B', totalInvested: 300, marketValue: 100 },
      { name: 'C', totalInvested: 0, marketValue: null },
    ])

    expect(entries.map((entry) => [entry.label, entry.percentage, entry.invested?.percentage])).toEqual([
      ['A', 75, 25],
      ['B', 25, 75],
      ['C', null, 0],
    ])
  })

  it('gives a zero share when the total is zero', () => {
    const [entry] = toChartEntries([{ name: 'A', totalInvested: 0, marketValue: 0 }])

    expect([entry.percentage, entry.invested?.percentage]).toEqual([0, 0])
  })
})

describe('groupByArcaBucket', () => {
  it('orders the groups A, R, C, Pension, Reserve fund, then not in ARCA, and skips empty ones', () => {
    const groups = groupByArcaBucket([
      portfolioBreakdown({ portfolioName: 'Other' }),
      portfolioBreakdown({ portfolioName: 'Reserva', arcaBucket: 'ReserveFund' }),
      portfolioBreakdown({ portfolioName: 'FII', arcaBucket: 'RealEstate' }),
      portfolioBreakdown({ portfolioName: 'Acoes', arcaBucket: 'Shares' }),
      portfolioBreakdown({ portfolioName: 'BDR', arcaBucket: 'Shares' }),
    ])

    expect(groups.map((group) => [group.bucket, group.portfolios.map((portfolio) => portfolio.portfolioName)])).toEqual([
      ['Shares', ['Acoes', 'BDR']],
      ['RealEstate', ['FII']],
      ['ReserveFund', ['Reserva']],
      [null, ['Other']],
    ])
  })
})
