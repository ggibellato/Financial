import { Table, TableHeader, TableRow } from '@fluentui/react-components'
import { describe, expect, it } from 'vitest'
import { render, screen } from '../../../test/renderWithFluent'
import ExpandColumnHeader from '../ExpandColumnHeader'

describe('ExpandColumnHeader', () => {
  it('names the expand column for assistive technology without visible text', () => {
    render(
      <Table>
        <TableHeader>
          <TableRow>
            <ExpandColumnHeader />
          </TableRow>
        </TableHeader>
      </Table>,
    )

    const header = screen.getByRole('columnheader', { name: 'Details' })
    expect(header.textContent).toBe('')
    expect(header).toHaveClass('data-table__col--expand')
  })
})
