import { Table, TableBody, TableRow } from '@fluentui/react-components'
import { describe, expect, it, vi } from 'vitest'
import { fireEvent, render, screen } from '../../../test/renderWithFluent'
import ExpandToggleCell from '../ExpandToggleCell'

function renderCell(props: { isExpanded: boolean; hasDetail?: boolean }) {
  const onToggle = vi.fn()
  render(
    <Table>
      <TableBody>
        <TableRow>
          <ExpandToggleCell detailLabel="events for Itaúsa" detailId="events-1" onToggle={onToggle} {...props} />
        </TableRow>
      </TableBody>
    </Table>,
  )
  return { onToggle }
}

describe('ExpandToggleCell', () => {
  it('offers to show a collapsed detail and reports it collapsed', () => {
    renderCell({ isExpanded: false })

    const toggle = screen.getByRole('button', { name: 'Show events for Itaúsa' })
    expect(toggle).toHaveAttribute('aria-expanded', 'false')
    expect(toggle).toHaveAttribute('aria-controls', 'events-1')
  })

  it('offers to hide an expanded detail and reports it expanded', () => {
    renderCell({ isExpanded: true })

    expect(screen.getByRole('button', { name: 'Hide events for Itaúsa' })).toHaveAttribute('aria-expanded', 'true')
  })

  it('shows the button label as a tooltip', async () => {
    renderCell({ isExpanded: true })

    fireEvent.focus(screen.getByRole('button', { name: 'Hide events for Itaúsa' }))

    expect(await screen.findByRole('tooltip')).toHaveTextContent('Hide events for Itaúsa')
  })

  it('calls onToggle from the button', () => {
    const { onToggle } = renderCell({ isExpanded: false })

    fireEvent.click(screen.getByRole('button', { name: 'Show events for Itaúsa' }))

    expect(onToggle).toHaveBeenCalledOnce()
  })

  it('labels the cell for the stacked mobile card', () => {
    renderCell({ isExpanded: false })

    expect(screen.getByRole('cell')).toHaveTextContent(/^Details:$/)
  })

  it('leaves the cell empty and hides it in the stacked mobile card when the row has no detail', () => {
    renderCell({ isExpanded: false, hasDetail: false })

    const cell = screen.getByRole('cell')
    expect(cell).toBeEmptyDOMElement()
    expect(cell).toHaveClass('data-table__col--expand', 'data-table__cell--no-total')
  })
})
