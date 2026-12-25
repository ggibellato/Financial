import { describe, expect, it, vi } from 'vitest'
import { fireEvent, render, screen } from '../../test/renderWithFluent'
import CategoryNameCell from '../CategoryNameCell'

function renderCell(props: Partial<Parameters<typeof CategoryNameCell>[0]> = {}) {
  const onToggle = vi.fn()
  const { container } = render(
    <CategoryNameCell name="Clothes" path="Gleison › Clothes" depth={1} onToggle={onToggle} reservesArrow={false} {...props} />,
  )
  return { onToggle, cell: container.querySelector('div[style]')! }
}

describe('CategoryNameCell', () => {
  it('calls onToggle from its arrow, and reserves no second space beside it', () => {
    const { onToggle, cell } = renderCell({ isExpanded: false, reservesArrow: true })

    expect(cell.children).toHaveLength(3)
    fireEvent.click(screen.getByRole('button', { name: 'Show sub-categories of Gleison › Clothes' }))

    expect(onToggle).toHaveBeenCalledOnce()
  })

  it('has no arrow when it cannot expand, and keeps its space only when asked to', () => {
    const { cell } = renderCell()
    const { cell: aligned } = renderCell({ reservesArrow: true })

    expect(screen.queryByRole('button')).not.toBeInTheDocument()
    expect(cell.children).toHaveLength(2)
    expect(aligned.children).toHaveLength(3)
  })

  it('hides the parent path from assistive technology, and has none at the top level', () => {
    const { cell: topLevel } = renderCell({ name: 'Gleison', path: 'Gleison', depth: 0 })
    renderCell()

    expect(topLevel).toHaveTextContent(/^Gleison$/)
    expect(screen.getByText('Gleison ›')).toHaveAttribute('aria-hidden', 'true')
  })
})
