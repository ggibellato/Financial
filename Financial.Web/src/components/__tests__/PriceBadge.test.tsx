import { fireEvent, render, screen } from '../../test/renderWithFluent'
import { describe, expect, it } from 'vitest'
import PriceBadge from '../PriceBadge'

describe('PriceBadge', () => {
  it('lets a keyboard or touch user focus the badge and read its meaning', async () => {
    render(<PriceBadge abbreviation="S" meaning="Balance as of 01/10/2026 (61 days ago)" className="badge" />)

    const trigger = screen.getByText('(S)').parentElement!
    expect(trigger).toHaveAttribute('tabindex', '0')
    expect(trigger.closest('.badge')).not.toBeNull()

    fireEvent.focus(trigger)

    expect(await screen.findByRole('tooltip')).toHaveTextContent('Balance as of 01/10/2026 (61 days ago)')
  })
})
