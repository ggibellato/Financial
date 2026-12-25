import { Table, TableBody } from '@fluentui/react-components'
import { describe, expect, it } from 'vitest'
import { render, screen } from '../../../test/renderWithFluent'
import ExpandedDetailRow from '../ExpandedDetailRow'

describe('ExpandedDetailRow', () => {
  it('spans the grid and names its content after the title', () => {
    render(
      <Table aria-label="Assets">
        <TableBody>
          <ExpandedDetailRow detailId="events-1" title="Events for Itaúsa" colSpan={12}>
            {(titleId) => <section aria-labelledby={titleId} />}
          </ExpandedDetailRow>
        </TableBody>
      </Table>,
    )

    expect(screen.getByRole('cell')).toHaveAttribute('colspan', '12')
    expect(screen.getByRole('region', { name: 'Events for Itaúsa' }).parentElement).toHaveAttribute('id', 'events-1')
  })
})
