import { describe, expect, it, vi } from 'vitest'
import type { AccountStatementDto } from '../../api/types'
import type { MinimumPaymentFormState } from '../../hooks/useStatementMinimumPaymentForm'
import { fireEvent, render, screen, within } from '../../test/renderWithFluent'
import { UNTRACKED_STATEMENT_FIGURES } from '../../test/statement'
import StatementMinimumPaymentForm from '../StatementMinimumPaymentForm'

const TYPED_MINIMUM: AccountStatementDto = {
  id: 's-oct', year: 2026, month: 10, total: 210.45, creditIn: 0, outstandingTotal: 210.45, creditCarried: 0, status: 'Unpaid', isPaid: false, settledOn: null, dueDate: '2026-10-30', dueDateSource: null, dueDateEarliest: null, dueDateLatest: null, paidOn: null, paidAmount: null, paidFromAccountName: null, potLinkedTotal: null, investmentWithdrawalCount: 0, ...UNTRACKED_STATEMENT_FIGURES,
  minimumPayment: 7.5, minimumPaymentSource: 'FromStatement',
}

function renderForm(pendingAction: MinimumPaymentFormState['pendingAction'] = null) {
  const form = { statement: TYPED_MINIMUM, amount: '7.50', pendingAction, error: null, amountError: undefined }
  const minimumPaymentForm = { form, failedValidations: 0, isDirty: false, open: vi.fn(), close: vi.fn(), setAmount: vi.fn(), save: vi.fn(), clear: vi.fn() }
  render(<StatementMinimumPaymentForm form={form} minimumPaymentForm={minimumPaymentForm} currency="GBP" onCancel={vi.fn()} />)
  return minimumPaymentForm
}

const button = (name: string) => screen.getByRole('button', { name })

describe('StatementMinimumPaymentForm', () => {
  it('saves on submit without leaving the page', () => {
    const { save } = renderForm()

    const notPrevented = fireEvent.submit(screen.getByRole('form', { name: 'October 2026 minimum payment' }))

    expect(notPrevented).toBe(false)
    expect(save).toHaveBeenCalledOnce()
  })

  it('blocks Clear while it saves, without showing it as running', () => {
    renderForm('save')

    expect(button('Saving…')).toBeInTheDocument()
    expect(button('Clear minimum')).toBeDisabled()
    expect(within(button('Clear minimum')).queryByRole('progressbar')).not.toBeInTheDocument()
  })

  it('shows Clear as running, still focusable, and blocks Save and Cancel while it clears', () => {
    renderForm('clear')

    expect(button('Clearing…')).toHaveAttribute('aria-disabled', 'true')
    expect(button('Clearing…')).not.toHaveAttribute('disabled')
    expect(within(button('Clearing…')).getByRole('progressbar')).toBeInTheDocument()
    expect(button('Save minimum')).toBeDisabled()
    expect(button('Cancel')).toBeDisabled()
  })
})
