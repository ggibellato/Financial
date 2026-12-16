import { describe, expect, it, vi } from 'vitest'
import type { RecordCardPaymentForm as RecordCardPaymentFormState } from '../../hooks/useRecordCardPaymentForm'
import { account } from '../../test/account'
import { fireEvent, render, screen, within } from '../../test/renderWithFluent'
import { getErrorAlert } from '../../test-utils/errorAlert'
import RecordCardPaymentForm from '../RecordCardPaymentForm'

const BARCLAYS = account({ id: 'barclays', name: 'Barclays' })
const CLOSED_BANK = account({ id: 'closed', name: 'Old Bank', isActive: false })

function formState(overrides: Partial<RecordCardPaymentFormState> = {}): RecordCardPaymentFormState {
  return {
    isOpen: true,
    isEditing: false,
    cardName: 'PayPal Credit',
    currency: 'GBP',
    banks: [BARCLAYS, CLOSED_BANK],
    openedBankId: '',
    values: { date: '2026-11-17', amount: '52.93', bankId: '', note: '' },
    offersFirstUntil: null,
    isLoading: false,
    loadError: null,
    retry: vi.fn(),
    isSaving: false,
    saveError: null,
    fieldErrors: {},
    isDirty: false,
    open: vi.fn(),
    openEdit: vi.fn(),
    cancel: vi.fn(),
    setField: vi.fn(),
    submit: vi.fn(),
    ...overrides,
  }
}

function renderForm(overrides: Partial<RecordCardPaymentFormState> = {}) {
  const paymentForm = formState(overrides)
  const onCancel = vi.fn()
  render(<RecordCardPaymentForm paymentForm={paymentForm} onCancel={onCancel} />)
  return { paymentForm, onCancel }
}

describe('RecordCardPaymentForm', () => {
  it('names the card, the amount’s currency and the active banks', () => {
    renderForm()

    expect(screen.getByRole('form', { name: 'Record payment' })).toBeInTheDocument()
    expect(screen.getByText('PayPal Credit')).toBeInTheDocument()
    expect(screen.getByRole('textbox', { name: /^Amount \(GBP\)/ })).toHaveValue('52.93')
    expect(screen.getAllByRole('option').map((option) => option.textContent)).toEqual(['Select a bank', 'Barclays'])
  })

  it('titles an edit, keeping the bank it was paid from even when that is now inactive', () => {
    renderForm({ isEditing: true, openedBankId: 'closed', values: { date: '2026-11-17', amount: '5', bankId: 'closed', note: '' } })

    expect(screen.getByRole('form', { name: 'Edit card payment' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Save' })).toBeInTheDocument()
    expect(screen.getByRole('combobox', { name: /^From/ })).toHaveDisplayValue('Old Bank (inactive)')
  })

  it('explains, for the date and in a status, that the offers are paid first', () => {
    renderForm({ offersFirstUntil: '2026-12-05' })

    expect(screen.getByLabelText(/^Date/)).toHaveAccessibleDescription(
      "Paid before the statement closes, this goes to your 0% offers first. To clear the statement's standard balance, pay after 5 Dec 2026.",
    )
    expect(screen.getAllByRole('status').map((status) => status.textContent)).toContainEqual(expect.stringMatching(/pay after 5 Dec 2026\.$/))
  })

  it('gives no hint when the payment does not go to the offers first', () => {
    renderForm()

    expect(screen.queryByText(/^Paid before the statement closes/)).not.toBeInTheDocument()
    expect(screen.getByLabelText(/^Date/)).not.toHaveAccessibleDescription()
  })

  it.each([
    ['there is none', []],
    ['the only one is inactive', [CLOSED_BANK]],
  ])('says that no active bank can pay this card, and blocks saving, when %s', (_, banks) => {
    renderForm({ banks })

    expect(screen.getByText('No active bank in GBP can pay this card.')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Record payment' })).toBeDisabled()
  })

  it.each([
    ['waits for the suggested amount', { values: { date: '2026-11-17', amount: '', bankId: '', note: '' } }, true],
    ['saves an amount typed before the statements load', {}, false],
    ['saves an edit before the statements load', { isEditing: true }, false],
    ['stops waiting once the statements loaded without an amount to suggest', { isLoading: false, values: { date: '2026-11-17', amount: '', bankId: '', note: '' } }, false],
  ])('%s', (_, overrides, isWaiting) => {
    renderForm({ isLoading: true, ...overrides })

    const save = screen.getByRole('button', { name: /^(Record payment|Save)$/ })
    const amount = screen.getByRole('textbox', { name: /^Amount/ })
    expect(save.hasAttribute('disabled')).toBe(isWaiting)
    expect(amount).toHaveAttribute('aria-busy', String(isWaiting))
    expect(amount.getAttribute('placeholder')).toBe(isWaiting ? 'Loading…' : null)
  })

  it('submits without leaving the page', () => {
    const { paymentForm } = renderForm()

    const notPrevented = fireEvent.submit(screen.getByRole('form', { name: 'Record payment' }))

    expect(notPrevented).toBe(false)
    expect(paymentForm.submit).toHaveBeenCalledOnce()
  })

  it('passes every change on', () => {
    const { paymentForm, onCancel } = renderForm()

    fireEvent.change(screen.getByLabelText(/^Date/), { target: { value: '2026-11-16' } })
    fireEvent.change(screen.getByRole('textbox', { name: /^Amount/ }), { target: { value: '10' } })
    fireEvent.change(screen.getByRole('combobox', { name: /^From/ }), { target: { value: 'barclays' } })
    fireEvent.change(screen.getByRole('textbox', { name: 'Note' }), { target: { value: 'extra' } })
    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }))

    expect(vi.mocked(paymentForm.setField).mock.calls).toEqual([
      ['date', '2026-11-16'],
      ['amount', '10'],
      ['bankId', 'barclays'],
      ['note', 'extra'],
    ])
    expect(onCancel).toHaveBeenCalledTimes(1)
  })

  it('focuses the only invalid field, with its message', () => {
    renderForm({ fieldErrors: { bankId: 'Select a bank.' } })

    fireEvent.click(screen.getByRole('button', { name: 'Record payment' }))

    expect(screen.getByRole('combobox', { name: /^From/ })).toHaveFocus()
    expect(screen.getByRole('combobox', { name: /^From/ })).toBeInvalid()
    expect(screen.queryByText(/^Fix \d fields/)).not.toBeInTheDocument()
  })

  it('lists several invalid fields in the order they are shown', () => {
    renderForm({ fieldErrors: { amount: 'Enter an amount greater than 0.', bankId: 'Select a bank.' } })

    fireEvent.click(screen.getByRole('button', { name: 'Record payment' }))

    expect(screen.getByText('Fix 2 fields before saving')).toBeInTheDocument()
    expect(within(screen.getByRole('list')).getAllByRole('button').map((link) => link.textContent)).toEqual(['Select a bank.', 'Enter an amount greater than 0.'])
  })

  it('announces a failed save', () => {
    renderForm({ saveError: "The payment couldn't be saved. Try again." })

    expect(getErrorAlert()).toHaveTextContent("The payment couldn't be saved. Try again.")
  })

  it('still records when the statements failed to load, and retries them', () => {
    const { paymentForm } = renderForm({ loadError: 'Unable to load the statements.' })

    fireEvent.click(screen.getByRole('button', { name: 'Try again' }))

    expect(paymentForm.retry).toHaveBeenCalledTimes(1)
    expect(screen.getByRole('textbox', { name: /^Amount/ })).toHaveFocus()
    expect(screen.getByRole('button', { name: 'Record payment' })).toBeEnabled()
  })

  it('disables the fields while saving', () => {
    renderForm({ isSaving: true })

    expect(screen.getByRole('textbox', { name: /^Amount/ })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Saving…' })).toHaveAttribute('aria-disabled', 'true')
  })
})
