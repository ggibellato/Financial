import { render, screen } from '../../test/renderWithFluent'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { pinDate } from '../../test-utils/pinDate'
import MarketStatusBadge from '../MarketStatusBadge'

const SHARE = { marketStatus: 'Current', isTrackedByBalance: false, priceAsOfDate: '2026-11-27' } as const

describe('MarketStatusBadge', () => {
  afterEach(() => {
    vi.useRealTimers()
  })

  it('shows nothing for a current holding', () => {
    render(<MarketStatusBadge holding={SHARE} className="badge" />)

    expect(screen.queryByText(/\((S|U)\)/)).not.toBeInTheDocument()
  })

  it('marks a stale share price with the weekday meaning', () => {
    render(<MarketStatusBadge holding={{ ...SHARE, marketStatus: 'Stale' }} className="badge" />)

    expect(screen.getByText('(S)')).toBeInTheDocument()
    expect(screen.getByText('This price is older than the most recent weekday.')).toBeInTheDocument()
  })

  it('marks a stale balance with its date and age', () => {
    pinDate('2026-11-30T12:00:00Z')

    render(<MarketStatusBadge holding={{ marketStatus: 'Stale', isTrackedByBalance: true, priceAsOfDate: '2026-10-25' }} className="badge" />)

    expect(screen.getByText('Balance as of 25/10/2026 (36 days ago)').closest('.badge')).not.toBeNull()
  })

  it('marks an unavailable value as no price or no balance by tracking mode', () => {
    const { rerender } = render(<MarketStatusBadge holding={{ ...SHARE, marketStatus: 'Unavailable' }} className="badge" />)
    expect(screen.getByText('(U)')).toBeInTheDocument()
    expect(screen.getByText('No price or value has been recorded for this holding yet.')).toBeInTheDocument()

    rerender(<MarketStatusBadge holding={{ ...SHARE, marketStatus: 'Unavailable', isTrackedByBalance: true }} className="badge" />)
    expect(screen.getByText('No balance recorded.')).toBeInTheDocument()
  })
})
