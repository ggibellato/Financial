import { act, renderHook } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { account } from '../../test/account'
import { assetLine, assetLineBroker } from '../../test/assetLine'
import { useAssetLineSource } from '../useAssetLineSource'

const CHASE = account({ id: 'a1', name: 'Chase' })
const TRADING = assetLineBroker('Trading 212', 'GBP', ['ETF', 'ETF ISA'])
const ISA = assetLine({ id: 'l1', name: 'ISA', sourceBroker: { name: 'Trading 212', portfolios: ['ETF ISA'] } })

const renderSource = (line = ISA) => renderHook(() => useAssetLineSource(line, 'GBP', [CHASE], [TRADING])).result

describe('useAssetLineSource', () => {
  it('starts from the saved link, without the portfolios added since', () => {
    const result = renderSource()

    expect(result.current.selected).toBe('broker:Trading 212')
    expect(result.current.tickedPortfolios).toEqual(['ETF ISA'])
    expect(result.current.link).toEqual({ sourceAccountId: null, sourceBroker: ISA.sourceBroker })
  })

  it('gives the ticked portfolios in the order of the broker, whatever order they were ticked in', () => {
    const result = renderSource()

    act(() => result.current.togglePortfolio('ETF', true))

    expect(result.current.link.sourceBroker?.portfolios).toEqual(['ETF', 'ETF ISA'])
  })

  it('asks for a portfolio only while a broker is chosen', () => {
    const result = renderSource()

    act(() => result.current.togglePortfolio('ETF ISA', false))
    expect(result.current.portfoliosMessage).toBe('Choose at least one portfolio.')

    act(() => result.current.choose(''))
    expect(result.current.portfoliosMessage).toBe('')
    expect(result.current.link).toEqual({ sourceAccountId: null, sourceBroker: null })
  })

  it('ticks every portfolio of a broker chosen again', () => {
    const result = renderSource()

    act(() => result.current.choose('a1'))
    expect(result.current.link).toEqual({ sourceAccountId: 'a1', sourceBroker: null })

    act(() => result.current.choose('broker:Trading 212'))
    expect(result.current.tickedPortfolios).toEqual(['ETF', 'ETF ISA'])
  })
})
