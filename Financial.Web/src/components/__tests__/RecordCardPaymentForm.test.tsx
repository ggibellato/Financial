import { describe, expect, it, vi } from 'vitest'
import type { RecordCardPaymentForm as RecordCardPaymentFormState } from '../../hooks/useRecordCardPaymentForm'
import { account } from '../../test/account'
import { fireEvent, render, screen } from '../../test/renderWithFluent'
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
    submit: vi.fn(() => null),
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

    expect(screen.getByRole('form', { name: 'Edit payment' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Save' })).toBeInTheDocument()
    expect(screen.getByRole('combobox', { name: /^From/ })).toHaveDisplayValue('Old Bank (inactive)')
  })

  it('explains under the date that the offers are paid first', () => {
    renderForm({ offersFirstUntil: '2026-12-05' })

    expect(screen.getByLabelText(/^Date/)).toHaveAccessibleDescription(
      "Paid before the statement closes, this goes to your 0% offers first. To clear the statement's standard balance, pay after 5 Dec 2026.",
    )
  })

  it('gives no hint when the payment does not go to the offers first', () => {
    renderForm()

    expect(screen.queryByText(/^Paid before the statement closes/)).not.toBeInTheDocument()
  })

  it('says when no bank can pay this card', () => {
    renderForm({ banks: [] })

    expect(screen.getByText('No bank in GBP can pay this card.')).toBeInTheDocument()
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

  it.each([
    ['date', () => screen.getByLabelText(/^Date/)],
    ['amount', () => screen.getByRole('textbox', { name: /^Amount/ })],
    ['bankId', () => screen.getByRole('combobox', { name: /^From/ })],
  ] as const)('focuses %s when it is the first invalid field, with its message', (field, control) => {
    renderForm({ submit: vi.fn(() => field), fieldErrors: { [field]: 'Fix this.' } })

    fireEvent.click(screen.getByRole('button', { name: 'Record payment' }))

    expect(control()).toHaveFocus()
    expect(control()).toBeInvalid()
    expect(screen.getByText('Fix this.')).toBeInTheDocument()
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
