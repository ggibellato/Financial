import { cloneElement, type ReactElement } from 'react'
import { render } from '../../../test/renderWithFluent'
import { expect, it, vi } from 'vitest'
import AllocationPieChart, { type AllocationBasis } from '../AllocationPieChart'

vi.mock('recharts', async (importOriginal) => ({
  ...(await importOriginal<typeof import('recharts')>()),
  ResponsiveContainer: ({ children }: { children: ReactElement<{ width: number; height: number }> }) =>
    cloneElement(children, { width: 200, height: 200 }),
}))

const chart = (basis: AllocationBasis) => (
  <AllocationPieChart
    title="All assets"
    basis={basis}
    entries={[
      { label: 'BBAS3', marketValue: 75, percentage: 75, invested: { value: 10, percentage: 10 } },
      { label: 'KLBN4', marketValue: 25, percentage: 25, invested: { value: 90, percentage: 90 } },
    ]}
  />
)

const drawnSlices = (container: HTMLElement) =>
  [...container.querySelectorAll('.recharts-pie-sector path')].map((slice) => slice.getAttribute('d'))

it('redraws_the_slices_when_the_chosen_amount_changes', async () => {
  const { container, rerender } = render(chart('market'))
  await vi.waitFor(() => expect(drawnSlices(container)).toHaveLength(2))
  const byCurrentValue = drawnSlices(container)

  rerender(chart('invested'))

  await vi.waitFor(() => expect(drawnSlices(container)[0]).not.toBe(byCurrentValue[0]))
})
