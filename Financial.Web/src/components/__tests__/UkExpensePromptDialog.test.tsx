import { fireEvent, render, screen } from '../../test/renderWithFluent'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import UkExpensePromptDialog from '../UkExpensePromptDialog'
import type { BankOption, CategoryDto, RecurringBillDto } from '../../api/types'
import { pinDate } from '../../test-utils/pinDate'
import { setStoredDefault } from '../../utils/createFormDefaults'

const BILL: RecurringBillDto = {
  id: 'b1',
  dueDay: 1,
  description: 'Council Tax',
  value: 120,
  area: 'UK',
  note: '',
  nitNumber: null,
  minimumWageValue: null,
  lastPaidCategoryId: null,
  status: 'Unset',
}

const BANKS: BankOption[] = [
  { id: 'bank-1', name: 'Barclays', roundUpEnabled: false, isActive: true },
]

const CATEGORIES: CategoryDto[] = [
  { id: 'cat-1', name: 'Bills', active: true, isInvestment: false, isTithe: false, hasReferences: false },
]

function renderDialog(overrides: Partial<React.ComponentProps<typeof UkExpensePromptDialog>> = {}) {
  return render(
    <UkExpensePromptDialog
      bill={BILL}
      banks={BANKS}
      categories={CATEGORIES}
      isSaving={false}
      error={null}
      onConfirm={vi.fn()}
      onSkip={vi.fn()}
      onCancel={vi.fn()}
      {...overrides}
    />,
  )
}

describe('UkExpensePromptDialog', () => {
  beforeEach(() => {
    pinDate('2026-07-01T00:30:00+01:00')
    sessionStorage.clear()
  })

  it('renders prefilled Description, Value, and today\'s Date', () => {
    renderDialog()

    expect(screen.getByLabelText(/^Description/)).toHaveValue('Council Tax')
    expect(screen.getByLabelText(/^Value/)).toHaveValue('120.00')
    expect(screen.getByLabelText(/^Date/)).toHaveValue('2026-07-01')
  })

  it('pre-selects the category the bill was last paid with', () => {
    renderDialog({ bill: { ...BILL, lastPaidCategoryId: 'cat-1' } })

    expect(screen.getByLabelText(/^Category/)).toHaveValue('cat-1')
  })

  it('defaults the date to the last cash-flow date used, like the account screen', () => {
    setStoredDefault('cashflow.date', '2026-06-28')
    renderDialog()

    expect(screen.getByLabelText(/^Date/)).toHaveValue('2026-06-28')
  })

  it('names each missing field when Generate expense is pressed, without calling onConfirm', () => {
    const onConfirm = vi.fn()
    renderDialog({ onConfirm })

    fireEvent.click(screen.getByRole('button', { name: 'Generate expense' }))

    expect(onConfirm).not.toHaveBeenCalled()
    expect(screen.getAllByText('Choose a bank.').length).toBeGreaterThan(0)
    expect(screen.getAllByText('Choose a category.').length).toBeGreaterThan(0)
    expect(screen.getByLabelText(/^Bank/)).toHaveAttribute('aria-invalid', 'true')
  })

  it('focuses the only invalid field and clears its message once it is fixed', () => {
    renderDialog()
    fireEvent.change(screen.getByLabelText(/^Bank/), { target: { value: 'bank-1' } })

    fireEvent.click(screen.getByRole('button', { name: 'Generate expense' }))

    expect(screen.getByLabelText(/^Category/)).toHaveFocus()
    fireEvent.change(screen.getByLabelText(/^Category/), { target: { value: 'cat-1' } })
    expect(screen.queryByText('Choose a category.')).not.toBeInTheDocument()
  })

  it('calls onConfirm with the form values', () => {
    const onConfirm = vi.fn()
    renderDialog({ onConfirm })

    fireEvent.change(screen.getByLabelText(/^Bank/), { target: { value: 'bank-1' } })
    fireEvent.change(screen.getByLabelText(/^Category/), { target: { value: 'cat-1' } })
    fireEvent.click(screen.getByRole('button', { name: 'Generate expense' }))

    expect(onConfirm).toHaveBeenCalledWith({
      description: 'Council Tax',
      value: 120,
      date: '2026-07-01',
      bankId: 'bank-1',
      categoryId: 'cat-1',
    })
  })

  it('calls onSkip when Mark paid without expense is clicked', () => {
    const onSkip = vi.fn()
    renderDialog({ onSkip })

    fireEvent.click(screen.getByRole('button', { name: 'Mark paid without expense' }))

    expect(onSkip).toHaveBeenCalled()
  })

  it('calls onCancel when Cancel is clicked', () => {
    const onCancel = vi.fn()
    renderDialog({ onCancel })

    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }))

    expect(onCancel).toHaveBeenCalled()
  })

  it('shows the error inline and keeps the form editable for another attempt', () => {
    renderDialog({ error: 'Category is required.' })

    expect(screen.getByText('Category is required.')).toBeInTheDocument()
    expect(screen.getByLabelText(/^Bank/)).toBeEnabled()
  })

  it('moves focus to an error that appears after a failed save', () => {
    const props = { bill: BILL, banks: BANKS, categories: CATEGORIES, isSaving: false, onConfirm: vi.fn(), onSkip: vi.fn(), onCancel: vi.fn() }
    const { rerender } = render(<UkExpensePromptDialog {...props} error={null} />)

    rerender(<UkExpensePromptDialog {...props} error="Category is required." />)

    expect(screen.getByRole('group', { name: 'Category is required.', hidden: true })).toHaveFocus()
  })

  it('disables every action while saving and shows progress on Generate expense', () => {
    renderDialog({ isSaving: true })

    expect(screen.getByRole('button', { name: 'Saving…' })).toHaveAttribute('aria-disabled', 'true')
    expect(screen.getByRole('button', { name: 'Mark paid without expense' })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Cancel' })).toBeDisabled()
  })

  it('shows progress on Mark paid without expense when that is the action saving', () => {
    const onSkip = vi.fn()
    const props = { bill: BILL, banks: BANKS, categories: CATEGORIES, error: null, onConfirm: vi.fn(), onSkip, onCancel: vi.fn() }
    const { rerender } = render(<UkExpensePromptDialog {...props} isSaving={false} />)
    fireEvent.click(screen.getByRole('button', { name: 'Mark paid without expense' }))

    rerender(<UkExpensePromptDialog {...props} isSaving />)

    expect(screen.getByRole('button', { name: 'Generate expense' })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Saving…' })).toHaveAttribute('aria-disabled', 'true')
    fireEvent.click(screen.getByRole('button', { name: 'Saving…' }))
    expect(onSkip).toHaveBeenCalledTimes(1)
  })

  it('ignores Escape while saving', () => {
    const onCancel = vi.fn()
    renderDialog({ isSaving: true, onCancel })

    fireEvent.keyDown(screen.getByRole('dialog'), { key: 'Escape' })

    expect(onCancel).not.toHaveBeenCalled()
  })

  it('asks before discarding edited values on Cancel', () => {
    const onCancel = vi.fn()
    renderDialog({ onCancel })
    fireEvent.change(screen.getByLabelText(/^Bank/), { target: { value: 'bank-1' } })

    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }))

    expect(onCancel).not.toHaveBeenCalled()
    fireEvent.click(screen.getByRole('button', { name: 'Discard', hidden: true }))
    expect(onCancel).toHaveBeenCalled()
  })

  it('shows which bill is being paid, with its due day and amount', () => {
    renderDialog()

    expect(screen.getByText(/Due 1 · Council Tax · £120\.00/)).toBeInTheDocument()
  })

  it('rejects a value the number field cannot read', () => {
    const onConfirm = vi.fn()
    renderDialog({ onConfirm })
    fireEvent.change(screen.getByLabelText(/^Bank/), { target: { value: 'bank-1' } })
    fireEvent.change(screen.getByLabelText(/^Category/), { target: { value: 'cat-1' } })
    fireEvent.change(screen.getByLabelText(/^Value/), { target: { value: 'Infinity' } })

    fireEvent.click(screen.getByRole('button', { name: 'Generate expense' }))

    expect(onConfirm).not.toHaveBeenCalled()
    expect(screen.getByLabelText(/^Value/)).toHaveAttribute('aria-invalid', 'true')
    expect(screen.getByText('Enter a number, for example 1,234.56.')).toBeInTheDocument()
  })
})
