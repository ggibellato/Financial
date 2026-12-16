import { describe, expect, it } from 'vitest'
import type { ExpenseDto } from '../../api/types'
import { render } from '../../test/renderWithFluent'
import ChargeDescription from '../ChargeDescription'

const charge = (isPending: boolean, offerEndDate: string | null) => ({ id: 'c1', isPending, offerEndDate }) as ExpenseDto

const shownText = (expense: ExpenseDto | null) => render(<ChargeDescription text="Robert Dyas" expense={expense} />).container.textContent

describe('ChargeDescription', () => {
  it.each([
    ['a pending charge', charge(true, null), 'Robert DyasPending'],
    ['a 0% charge', charge(false, '2027-02-04'), 'Robert Dyas0% until 4 Feb 2027'],
    ['a pending 0% charge', charge(true, '2027-02-04'), 'Robert DyasPending0% until 4 Feb 2027'],
    ['a confirmed charge without an offer', charge(false, null), 'Robert Dyas'],
    ['a row that is not an expense', null, 'Robert Dyas'],
  ])('[AC P76-F02-pending-status-03] tags %s', (_, expense, expected) => {
    expect(shownText(expense)).toBe(expected)
  })
})
