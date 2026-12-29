import { renderAsViewer } from '../../test/renderAsViewer'
import { expectReadOnlyGrid } from '../../test/expectReadOnlyGrid'
import { fireEvent, render, screen, waitFor, within } from '../../test/renderWithFluent'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import MensaisPage from '../MensaisPage'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { CategoryDto, RecurringBillDto } from '../../api/types'
import { account } from '../../test/account'
import { confirmDelete, requestDelete } from '../../test-utils/confirmDelete'
import { findErrorAlert } from '../../test-utils/errorAlert'
import { never } from '../../test-utils/deferred'
import { getStoredDefault } from '../../utils/createFormDefaults'
import { category } from '../../test/category'
import { chooseCategory } from '../../test-utils/categoryCombobox'
import { findDialog } from '../../test-utils/findDialog'

const {
  getMensaisBillsMock,
  createMensaisBillMock,
  updateMensaisBillMock,
  updateMensaisBillStatusMock,
  deleteMensaisBillMock,
  resetMensaisToUnsetMock,
  getAccountsMock,
  getCategoriesMock,
  markMensaisBillPaidMock,
} = vi.hoisted(() => ({
  getMensaisBillsMock: vi.fn<FinancialApiClient['getMensaisBills']>(),
  createMensaisBillMock: vi.fn<FinancialApiClient['createMensaisBill']>(),
  updateMensaisBillMock: vi.fn<FinancialApiClient['updateMensaisBill']>(),
  updateMensaisBillStatusMock: vi.fn<FinancialApiClient['updateMensaisBillStatus']>(),
  deleteMensaisBillMock: vi.fn<FinancialApiClient['deleteMensaisBill']>(),
  resetMensaisToUnsetMock: vi.fn<FinancialApiClient['resetMensaisToUnset']>(),
  getAccountsMock: vi.fn<FinancialApiClient['getAccounts']>(),
  getCategoriesMock: vi.fn<FinancialApiClient['getCategories']>(),
  markMensaisBillPaidMock: vi.fn<FinancialApiClient['markMensaisBillPaid']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: {
    getMensaisBills: getMensaisBillsMock,
    createMensaisBill: createMensaisBillMock,
    updateMensaisBill: updateMensaisBillMock,
    updateMensaisBillStatus: updateMensaisBillStatusMock,
    deleteMensaisBill: deleteMensaisBillMock,
    resetMensaisToUnset: resetMensaisToUnsetMock,
    getAccounts: getAccountsMock,
    getCategories: getCategoriesMock,
    markMensaisBillPaid: markMensaisBillPaidMock,
  } as Partial<FinancialApiClient>,
}))

const BILLS: RecurringBillDto[] = [
  {
    id: 'b1',
    dueDay: 10,
    description: 'INSS',
    area: 'Brasil',
    note: 'Paga via boleto',
    nitNumber: null,
    minimumWageValue: null,
    lastPaidCategoryId: null,
    value: 850,
    status: 'Unset',
  },
  {
    id: 'b2',
    dueDay: 15,
    description: 'Council Tax',
    area: 'UK',
    note: 'Direct debit',
    nitNumber: null,
    minimumWageValue: null,
    lastPaidCategoryId: null,
    value: 120,
    status: 'Unset',
  },
]

const ACCOUNTS = [account({ id: 'bank-1', name: 'Barclays' })]

const CATEGORIES: CategoryDto[] = [
  category('cat-1', 'Bills'),
]

const INSS_NAME = 'bill INSS'

async function requestReset() {
  fireEvent.click(await screen.findByRole('button', { name: 'Reset all to Unset' }))
  return findDialog('Reset all bills to Unset')
}

describe('MensaisPage', () => {
  beforeEach(() => {
    sessionStorage.clear()
    getMensaisBillsMock.mockReset()
    createMensaisBillMock.mockReset()
    updateMensaisBillMock.mockReset()
    updateMensaisBillStatusMock.mockReset()
    deleteMensaisBillMock.mockReset()
    getAccountsMock.mockReset()
    getCategoriesMock.mockReset()
    markMensaisBillPaidMock.mockReset()
    getAccountsMock.mockResolvedValue(ACCOUNTS)
    getCategoriesMock.mockResolvedValue(CATEGORIES)
    resetMensaisToUnsetMock.mockReset()
    getMensaisBillsMock.mockResolvedValue(BILLS)
  })

  it('shows a loading state before data arrives', () => {
    render(<MensaisPage />)

    expect(screen.getByText('Loading…')).toBeInTheDocument()
  })

  it('shows an error state with retry when the fetch fails', async () => {
    getMensaisBillsMock.mockRejectedValue(new Error('Network down'))

    render(<MensaisPage />)

    await waitFor(() => expect(screen.getByRole('alert')).toBeInTheDocument())
    expect(screen.getByText('Network down')).toBeInTheDocument()
  })

  it('moves focus into the reloaded page after Try again succeeds', async () => {
    getMensaisBillsMock.mockRejectedValueOnce(new Error('Network down'))
    render(<MensaisPage />)

    fireEvent.click(await screen.findByRole('button', { name: 'Try again' }))

    const brasilBills = await screen.findByRole('table', { name: 'Brasil bills' })
    await waitFor(() => expect(brasilBills).toContainElement(document.activeElement as HTMLElement))
  })

  it('renders Brasil and UK as two separate grouped sections', async () => {
    render(<MensaisPage />)

    await waitFor(() => expect(screen.getByText('INSS')).toBeInTheDocument())
    // Rendered in source order: Brasil's table first, UK's second.
    const tables = screen.getAllByRole('table')
    expect(tables).toHaveLength(2)
    expect(within(tables[0]).getByText('INSS')).toBeInTheDocument()
    expect(within(tables[0]).getByText('NIT')).toBeInTheDocument()
    expect(within(tables[1]).getByText('Council Tax')).toBeInTheDocument()
    expect(within(tables[1]).queryByText('NIT')).not.toBeInTheDocument()
  })

  it('edits a row status/value via the toggled panel and saves, updating the displayed row', async () => {
    updateMensaisBillMock.mockResolvedValue({ ...BILLS[0], status: 'Paid', value: 900 })
    render(<MensaisPage />)

    await waitFor(() => expect(screen.getByText('INSS')).toBeInTheDocument())

    fireEvent.click(screen.getByRole('button', { name: 'Edit bill INSS' }))

    expect(screen.getByText('Edit bill')).toBeInTheDocument()
    const valueInput = screen.getByDisplayValue('850.00')
    fireEvent.change(valueInput, { target: { value: '900' } })
    const statusSelect = screen.getByRole('combobox')
    fireEvent.change(statusSelect, { target: { value: 'Paid' } })

    getMensaisBillsMock.mockResolvedValue([{ ...BILLS[0], status: 'Paid', value: 900 }, BILLS[1]])
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() =>
      expect(updateMensaisBillMock).toHaveBeenCalledWith('b1', {
        dueDay: 10,
        description: 'INSS',
        value: 900,
        area: 'Brasil',
        note: 'Paga via boleto',
        nitNumber: null,
        minimumWageValue: null,
        status: 'Paid',
      }),
    )
    await waitFor(() => expect(screen.getByText('Paid')).toBeInTheDocument())
  })

  it('changes a bill status via the inline status menu, without opening the edit drawer', async () => {
    updateMensaisBillStatusMock.mockResolvedValue({ ...BILLS[0], status: 'Paid' })
    render(<MensaisPage />)

    await waitFor(() => expect(screen.getByText('INSS')).toBeInTheDocument())

    const statusButtons = screen.getAllByRole('button', { name: /^Status: Unset/ })
    fireEvent.click(statusButtons[0])
    fireEvent.click(await screen.findByRole('menuitem', { name: 'Paid' }))

    await waitFor(() => expect(updateMensaisBillStatusMock).toHaveBeenCalledWith('b1', { status: 'Paid' }))
    await waitFor(() => expect(screen.getByRole('button', { name: /^Status: Paid/ })).toBeInTheDocument())
    expect(screen.queryByText('Edit bill')).not.toBeInTheDocument()
  })

  it('marking a UK bill Paid opens the expense prompt instead of calling the status API', async () => {
    render(<MensaisPage />)

    await waitFor(() => expect(screen.getByText('Council Tax')).toBeInTheDocument())

    const statusButtons = screen.getAllByRole('button', { name: /^Status: Unset/ })
    fireEvent.click(statusButtons[1])
    fireEvent.click(await screen.findByRole('menuitem', { name: 'Paid' }))

    expect(await screen.findByRole('heading', { name: 'Generate expense for this payment?' })).toBeInTheDocument()
    expect(updateMensaisBillStatusMock).not.toHaveBeenCalled()
  })

  it('marking a Brasil bill Paid never opens the expense prompt', async () => {
    updateMensaisBillStatusMock.mockResolvedValue({ ...BILLS[0], status: 'Paid' })
    render(<MensaisPage />)

    await waitFor(() => expect(screen.getByText('INSS')).toBeInTheDocument())

    const statusButtons = screen.getAllByRole('button', { name: /^Status: Unset/ })
    fireEvent.click(statusButtons[0])
    fireEvent.click(await screen.findByRole('menuitem', { name: 'Paid' }))

    await waitFor(() => expect(updateMensaisBillStatusMock).toHaveBeenCalledWith('b1', { status: 'Paid' }))
    expect(screen.queryByRole('heading', { name: 'Generate expense for this payment?' })).not.toBeInTheDocument()
  })

  it('confirming the expense prompt marks the bill Paid with its expense in one call and closes the prompt', async () => {
    markMensaisBillPaidMock.mockResolvedValue({ ...BILLS[1], status: 'Paid' })
    render(<MensaisPage />)

    await waitFor(() => expect(screen.getByText('Council Tax')).toBeInTheDocument())
    const statusButtons = screen.getAllByRole('button', { name: /^Status: Unset/ })
    fireEvent.click(statusButtons[1])
    fireEvent.click(await screen.findByRole('menuitem', { name: 'Paid' }))
    await screen.findByRole('heading', { name: 'Generate expense for this payment?', hidden: true })

    fireEvent.change(screen.getByLabelText(/^Bank/), { target: { value: 'bank-1' } })
    chooseCategory('Bills')
    fireEvent.click(await screen.findByRole('button', { name: 'Generate expense', hidden: true }))

    await waitFor(() => expect(markMensaisBillPaidMock).toHaveBeenCalledTimes(1))
    expect(markMensaisBillPaidMock).toHaveBeenCalledWith(
      'b2',
      expect.objectContaining({
        expense: expect.objectContaining({ categoryId: 'cat-1', paymentSourceBankId: 'bank-1', value: 120 }),
      }),
    )
    expect(updateMensaisBillStatusMock).not.toHaveBeenCalled()
    await waitFor(() =>
      expect(screen.queryByRole('heading', { name: 'Generate expense for this payment?', hidden: true })).not.toBeInTheDocument(),
    )
    expect(getStoredDefault('cashflow.date')).toBe(markMensaisBillPaidMock.mock.calls[0][1].expense?.date)
  })

  it('disables the expense prompt while it marks the bill Paid', async () => {
    markMensaisBillPaidMock.mockReturnValue(never())
    render(<MensaisPage />)

    await waitFor(() => expect(screen.getByText('Council Tax')).toBeInTheDocument())
    fireEvent.click(screen.getAllByRole('button', { name: /^Status: Unset/ })[1])
    fireEvent.click(await screen.findByRole('menuitem', { name: 'Paid' }))
    await screen.findByRole('heading', { name: 'Generate expense for this payment?', hidden: true })
    fireEvent.change(screen.getByLabelText(/^Bank/), { target: { value: 'bank-1' } })
    chooseCategory('Bills')
    fireEvent.click(screen.getByRole('button', { name: 'Generate expense', hidden: true }))

    expect(await screen.findByRole('button', { name: 'Saving…', hidden: true })).toHaveAttribute('aria-disabled', 'true')
    expect(screen.getByRole('button', { name: 'Cancel', hidden: true })).toBeDisabled()
  })

  it("disables a bill's status menu while its status is being changed", async () => {
    updateMensaisBillStatusMock.mockReturnValue(never())
    render(<MensaisPage />)

    await waitFor(() => expect(screen.getByText('INSS')).toBeInTheDocument())
    fireEvent.click(screen.getAllByRole('button', { name: /^Status: Unset/ })[0])
    fireEvent.click(await screen.findByRole('menuitem', { name: 'Paid' }))

    await waitFor(() => expect(screen.getAllByRole('button', { name: /^Status: Unset/, hidden: true })[0]).toBeDisabled())
    expect(screen.getAllByRole('button', { name: /^Status: Unset/, hidden: true })[1]).toBeEnabled()
  })

  it('canceling the expense prompt makes no API calls', async () => {
    render(<MensaisPage />)

    await waitFor(() => expect(screen.getByText('Council Tax')).toBeInTheDocument())
    const statusButtons = screen.getAllByRole('button', { name: /^Status: Unset/ })
    fireEvent.click(statusButtons[1])
    fireEvent.click(await screen.findByRole('menuitem', { name: 'Paid' }))
    await screen.findByRole('heading', { name: 'Generate expense for this payment?', hidden: true })

    fireEvent.click(await screen.findByRole('button', { name: 'Cancel', hidden: true }))

    await waitFor(() => expect(screen.queryByRole('heading', { name: 'Generate expense for this payment?', hidden: true })).not.toBeInTheDocument())
    expect(markMensaisBillPaidMock).not.toHaveBeenCalled()
    expect(updateMensaisBillStatusMock).not.toHaveBeenCalled()
  })

  it('shows an error and leaves the status unchanged when the status update fails', async () => {
    updateMensaisBillStatusMock.mockRejectedValue(new Error('Status is not recognized.'))
    render(<MensaisPage />)

    await waitFor(() => expect(screen.getByText('INSS')).toBeInTheDocument())

    const statusButtons = screen.getAllByRole('button', { name: /^Status: Unset/ })
    fireEvent.click(statusButtons[0])
    fireEvent.click(await screen.findByRole('menuitem', { name: 'Paid' }))

    const alert = await findErrorAlert({ hidden: true })
    expect(alert).toHaveTextContent('Status is not recognized.')
    await waitFor(() => expect(alert).toHaveFocus())
    expect(screen.getAllByRole('button', { name: /^Status: Unset/ })).toHaveLength(2)
  })

  it('names the Brasil and UK grids with headings and shows an empty state for an area with no bills', async () => {
    getMensaisBillsMock.mockResolvedValue([BILLS[0]])
    render(<MensaisPage />)

    await screen.findByText('INSS')
    expect(screen.getByRole('region', { name: 'Brasil bills' })).toBeInTheDocument()
    const ukBills = screen.getByRole('region', { name: 'UK bills' })
    expect(within(ukBills).getByText('No UK bills yet. Add one with New bill.')).toBeInTheDocument()
    expect(within(ukBills).queryByRole('table')).not.toBeInTheDocument()
  })

  it('disables every other Delete while one bill is being deleted', async () => {
    deleteMensaisBillMock.mockReturnValue(never())
    render(<MensaisPage />)
    await screen.findByText('INSS')

    await confirmDelete(INSS_NAME, 'bill')

    await screen.findByRole('button', { name: `Deleting ${INSS_NAME}`, hidden: true })
    const otherDeletes = screen.getAllByRole('button', { name: /^Delete bill/, hidden: true })
    expect(otherDeletes.length).toBeGreaterThan(0)
    otherDeletes.forEach((button) => {
      expect(button).toHaveAttribute('aria-disabled', 'true')
      expect(button).toHaveAccessibleDescription('Another delete is in progress.')
    })
    expect(deleteMensaisBillMock).toHaveBeenCalledOnce()
  })

  it('shows each bill\'s Note in both the Brasil and UK grids', async () => {
    render(<MensaisPage />)

    await waitFor(() => expect(screen.getByText('INSS')).toBeInTheDocument())
    expect(screen.getAllByText('Note')).toHaveLength(2)
    expect(screen.getByText('Paga via boleto')).toBeInTheDocument()
    expect(screen.getByText('Direct debit')).toBeInTheDocument()
  })

  it('names each bills table after its section heading', async () => {
    render(<MensaisPage />)
    await screen.findByText('INSS')

    expect(within(screen.getByRole('table', { name: 'Brasil bills' })).getByText('INSS')).toBeInTheDocument()
    expect(within(screen.getByRole('table', { name: 'UK bills' })).getByText('Council Tax')).toBeInTheDocument()
  })

  it('names a missing NIT None and a missing Min. Wage Not available instead of leaving the cells blank', async () => {
    render(<MensaisPage />)
    await screen.findByText('INSS')

    const inssRow = screen.getByText('INSS').closest('tr') as HTMLElement
    expect(within(inssRow).getByRole('img', { name: 'None' })).toBeInTheDocument()
    expect(within(inssRow).getByRole('img', { name: 'Not available' })).toBeInTheDocument()
  })

  it('shows NIT and Min. Wage columns only in the Brasil section', async () => {
    render(<MensaisPage />)

    await waitFor(() => expect(screen.getByText('INSS')).toBeInTheDocument())

    expect(screen.getAllByText('NIT')).toHaveLength(1)
    expect(screen.getAllByText('Min. Wage')).toHaveLength(1)
  })

  it('adds a new bill via the New bill form', async () => {
    createMensaisBillMock.mockResolvedValue({
      id: 'b3',
      dueDay: 5,
      description: 'Aluguel',
      value: 1000,
      area: 'Brasil',
      note: '',
      nitNumber: null,
      minimumWageValue: null,
      lastPaidCategoryId: null,
      status: 'Unset',
    })
    render(<MensaisPage />)

    await waitFor(() => expect(screen.getByText('INSS')).toBeInTheDocument())

    fireEvent.click(screen.getByRole('button', { name: 'New bill' }))
    fireEvent.change(screen.getByLabelText(/^Description/), { target: { value: 'Aluguel' } })
    fireEvent.change(screen.getByLabelText(/^Due day/), { target: { value: '5' } })
    fireEvent.change(screen.getByLabelText(/^Value/), { target: { value: '1000' } })

    getMensaisBillsMock.mockResolvedValue([
      ...BILLS,
      { ...BILLS[0], id: 'b3', description: 'Aluguel', dueDay: 5, value: 1000 },
    ])
    const addBillFormPanel = screen.getByRole('heading', { name: 'New bill' }).closest('div') as HTMLElement
    fireEvent.click(within(addBillFormPanel).getByRole('button', { name: 'Add bill' }))

    await waitFor(() =>
      expect(createMensaisBillMock).toHaveBeenCalledWith({
        dueDay: 5,
        description: 'Aluguel',
        value: 1000,
        area: 'Brasil',
        note: '',
      }),
    )
    await waitFor(() => expect(screen.getByText('Aluguel')).toBeInTheDocument())
  })

  it('lists the New bill fields in Area, Description, Due day, Value, Note order', async () => {
    render(<MensaisPage />)

    await waitFor(() => expect(screen.getByText('INSS')).toBeInTheDocument())
    fireEvent.click(screen.getByRole('button', { name: 'New bill' }))

    const addBillFormPanel = screen.getByRole('heading', { name: 'New bill' }).closest('div') as HTMLElement
    const fieldLabels = within(addBillFormPanel)
      .getAllByText(/^(Area|Description|Due day|Value|Note)\*?$/, { selector: 'label' })
      .map((label) => label.textContent?.replace(/\*$/, ''))
    expect(fieldLabels).toEqual(['Area', 'Description', 'Due day', 'Value', 'Note'])
  })

  it('creates a UK bill with a note using the Area and Note fields', async () => {
    createMensaisBillMock.mockResolvedValue({
      id: 'b3',
      dueDay: 20,
      description: 'Council Tax 2',
      value: 150,
      area: 'UK',
      note: 'Second property',
      nitNumber: null,
      minimumWageValue: null,
      lastPaidCategoryId: null,
      status: 'Unset',
    })
    render(<MensaisPage />)
    await waitFor(() => expect(screen.getByText('INSS')).toBeInTheDocument())

    fireEvent.click(screen.getByRole('button', { name: 'New bill' }))
    fireEvent.change(screen.getByLabelText(/^Area/), { target: { value: 'UK' } })
    fireEvent.change(screen.getByLabelText(/^Description/), { target: { value: 'Council Tax 2' } })
    fireEvent.change(screen.getByLabelText(/^Due day/), { target: { value: '20' } })
    fireEvent.change(screen.getByLabelText(/^Value/), { target: { value: '150' } })
    fireEvent.change(screen.getByLabelText(/^Note/), { target: { value: 'Second property' } })

    getMensaisBillsMock.mockResolvedValue([
      ...BILLS,
      { id: 'b3', dueDay: 20, description: 'Council Tax 2', area: 'UK', note: 'Second property', nitNumber: null, minimumWageValue: null, lastPaidCategoryId: null, value: 150, status: 'Unset' },
    ])
    const addBillFormPanel = screen.getByRole('heading', { name: 'New bill' }).closest('div') as HTMLElement
    fireEvent.click(within(addBillFormPanel).getByRole('button', { name: 'Add bill' }))

    await waitFor(() =>
      expect(createMensaisBillMock).toHaveBeenCalledWith({
        dueDay: 20,
        description: 'Council Tax 2',
        value: 150,
        area: 'UK',
        note: 'Second property',
      }),
    )
  })

  it('deletes a bill after the user confirms in the dialog', async () => {
    deleteMensaisBillMock.mockResolvedValue(undefined)
    render(<MensaisPage />)
    await screen.findByText('INSS')

    const dialog = await requestDelete(INSS_NAME, 'bill')
    expect(dialog).toHaveAccessibleDescription('Delete the bill "INSS"? This cannot be undone.')
    getMensaisBillsMock.mockResolvedValue([BILLS[1]])
    fireEvent.click(within(dialog).getByRole('button', { name: 'Delete', hidden: true }))

    await waitFor(() => expect(deleteMensaisBillMock).toHaveBeenCalledWith('b1'))
    await waitFor(() => expect(screen.queryByText('INSS')).not.toBeInTheDocument())
  })

  it('does not delete when the user cancels, and returns focus to the row delete', async () => {
    render(<MensaisPage />)
    await screen.findByText('INSS')

    const dialog = await requestDelete(INSS_NAME, 'bill')
    fireEvent.click(within(dialog).getByRole('button', { name: 'Cancel', hidden: true }))

    await waitFor(() => expect(screen.getByRole('button', { name: `Delete ${INSS_NAME}`, hidden: true })).toHaveFocus())
    expect(deleteMensaisBillMock).not.toHaveBeenCalled()
  })

  it('shows the bill as deleting and keeps focus on it while the delete is in progress', async () => {
    deleteMensaisBillMock.mockReturnValue(never())
    render(<MensaisPage />)
    await screen.findByText('INSS')

    await confirmDelete(INSS_NAME, 'bill')

    const deleting = await screen.findByRole('button', { name: `Deleting ${INSS_NAME}`, hidden: true })
    await waitFor(() => expect(deleting).toHaveFocus())
    expect(deleting).toHaveAttribute('aria-disabled', 'true')
  })

  it('moves focus to New bill after deleting the last bill of a grid', async () => {
    deleteMensaisBillMock.mockResolvedValue(undefined)
    render(<MensaisPage />)
    await screen.findByText('INSS')
    getMensaisBillsMock.mockResolvedValue([BILLS[1]])

    await confirmDelete(INSS_NAME, 'bill')

    await waitFor(() => expect(screen.getByRole('button', { name: 'New bill' })).toHaveFocus())
  })

  it('announces a failed delete and moves focus to it', async () => {
    deleteMensaisBillMock.mockRejectedValue(new Error('Failed to delete'))
    render(<MensaisPage />)
    await screen.findByText('INSS')

    await confirmDelete(INSS_NAME, 'bill')

    const alert = await findErrorAlert({ hidden: true })
    expect(alert).toHaveTextContent('Failed to delete')
    await waitFor(() => expect(alert).toHaveFocus())
    expect(screen.getByText('INSS')).toBeInTheDocument()
  })

  it('resets all bills to Unset after the user confirms in the dialog', async () => {
    resetMensaisToUnsetMock.mockResolvedValue([
      { ...BILLS[0], status: 'Unset' },
      { ...BILLS[1], status: 'Unset' },
    ])
    render(<MensaisPage />)
    await screen.findByText('INSS')

    const dialog = await requestReset()
    expect(dialog).toHaveAccessibleDescription('Set the status of every bill back to Unset for the new month?')
    expect(resetMensaisToUnsetMock).not.toHaveBeenCalled()
    fireEvent.click(within(dialog).getByRole('button', { name: 'Reset all to Unset', hidden: true }))

    await waitFor(() => expect(resetMensaisToUnsetMock).toHaveBeenCalledTimes(1))
  })

  it('does not reset when the user cancels, and returns focus to Reset All to Unset', async () => {
    render(<MensaisPage />)
    await screen.findByText('INSS')
    screen.getByRole('button', { name: 'Reset all to Unset' }).focus()

    const dialog = await requestReset()
    fireEvent.click(within(dialog).getByRole('button', { name: 'Cancel', hidden: true }))

    await waitFor(() => expect(screen.getByRole('button', { name: 'Reset all to Unset', hidden: true })).toHaveFocus())
    expect(resetMensaisToUnsetMock).not.toHaveBeenCalled()
  })

  it('keeps focus on the reset button while the reset is in progress', async () => {
    resetMensaisToUnsetMock.mockReturnValue(never())
    render(<MensaisPage />)
    await screen.findByText('INSS')
    screen.getByRole('button', { name: 'Reset all to Unset' }).focus()

    const dialog = await requestReset()
    fireEvent.click(within(dialog).getByRole('button', { name: 'Reset all to Unset', hidden: true }))

    const resetting = await screen.findByRole('button', { name: 'Resetting…', hidden: true })
    await waitFor(() => expect(resetting).toHaveFocus())
    expect(resetting).toHaveAttribute('aria-disabled', 'true')
  })

  it('announces a failed reset and moves focus to it', async () => {
    resetMensaisToUnsetMock.mockRejectedValue(new Error('Failed to reset bills.'))
    render(<MensaisPage />)
    await screen.findByText('INSS')

    const dialog = await requestReset()
    fireEvent.click(within(dialog).getByRole('button', { name: 'Reset all to Unset', hidden: true }))

    const alert = await findErrorAlert({ hidden: true })
    expect(alert).toHaveTextContent('Failed to reset bills.')
    await waitFor(() => expect(alert).toHaveFocus())
  })

  it('sorts the Brasil and UK grids independently by clicking their Description column headers', async () => {
    const bills: RecurringBillDto[] = [
      { id: 'b1', dueDay: 10, description: 'INSS', area: 'Brasil', note: '', nitNumber: null, minimumWageValue: null, lastPaidCategoryId: null, value: 850, status: 'Unset' },
      { id: 'b2', dueDay: 5, description: 'Aluguel', area: 'Brasil', note: '', nitNumber: null, minimumWageValue: null, lastPaidCategoryId: null, value: 1200, status: 'Unset' },
      { id: 'b3', dueDay: 15, description: 'Council Tax', area: 'UK', note: '', nitNumber: null, minimumWageValue: null, lastPaidCategoryId: null, value: 120, status: 'Unset' },
      { id: 'b4', dueDay: 1, description: 'Broadband', area: 'UK', note: '', nitNumber: null, minimumWageValue: null, lastPaidCategoryId: null, value: 40, status: 'Unset' },
    ]
    getMensaisBillsMock.mockResolvedValue(bills)

    render(<MensaisPage />)

    await waitFor(() => expect(screen.getByText('INSS')).toBeInTheDocument())

    const tables = screen.getAllByRole('table')
    const [brasilDescriptionHeader, ukDescriptionHeader] = screen.getAllByRole('button', { name: 'Description' })

    fireEvent.click(brasilDescriptionHeader)

    let brasilRows = within(tables[0]).getAllByRole('row').slice(1)
    expect(brasilRows.map((r) => r.textContent)).toEqual([
      expect.stringContaining('Aluguel'),
      expect.stringContaining('INSS'),
    ])
    let ukRows = within(tables[1]).getAllByRole('row').slice(1)
    expect(ukRows.map((r) => r.textContent)).toEqual([
      expect.stringContaining('Council Tax'),
      expect.stringContaining('Broadband'),
    ])

    fireEvent.click(ukDescriptionHeader)

    ukRows = within(tables[1]).getAllByRole('row').slice(1)
    expect(ukRows.map((r) => r.textContent)).toEqual([
      expect.stringContaining('Broadband'),
      expect.stringContaining('Council Tax'),
    ])
    brasilRows = within(tables[0]).getAllByRole('row').slice(1)
    expect(brasilRows.map((r) => r.textContent)).toEqual([
      expect.stringContaining('Aluguel'),
      expect.stringContaining('INSS'),
    ])
  })

  it('sorts the Brasil grid by Due day, Note, NIT, Min. Wage, Value and Status', async () => {
    const bills: RecurringBillDto[] = [
      { id: 'b1', dueDay: 10, description: 'INSS', area: 'Brasil', note: 'Boleto', nitNumber: '222', minimumWageValue: 1412, lastPaidCategoryId: null, value: 1500, status: 'Unset' },
      { id: 'b2', dueDay: 5, description: 'Aluguel', area: 'Brasil', note: 'Aviso', nitNumber: '111', minimumWageValue: 706, lastPaidCategoryId: null, value: 1200, status: 'Paid' },
    ]
    getMensaisBillsMock.mockResolvedValue(bills)

    render(<MensaisPage />)
    await waitFor(() => expect(screen.getByText('INSS')).toBeInTheDocument())

    const brasilTable = screen.getAllByRole('table')[0]
    const descriptionsOf = () =>
      within(brasilTable)
        .getAllByRole('row')
        .slice(1)
        .map((r) => r.querySelectorAll('td')[1].textContent!.replace('Description:', ''))

    const sortBy = (name: string) => {
      fireEvent.click(within(brasilTable).getByRole('button', { name }))
      return within(brasilTable).getByRole('button', { name }).closest('th')
    }

    expect(sortBy('Due day')).toHaveAttribute('aria-sort', 'ascending')
    expect(descriptionsOf()).toEqual(['Aluguel', 'INSS'])

    expect(sortBy('Description')).toHaveAttribute('aria-sort', 'ascending')
    expect(descriptionsOf()).toEqual(['Aluguel', 'INSS'])

    expect(sortBy('Note')).toHaveAttribute('aria-sort', 'ascending')
    expect(descriptionsOf()).toEqual(['Aluguel', 'INSS'])

    expect(sortBy('NIT')).toHaveAttribute('aria-sort', 'ascending')
    expect(descriptionsOf()).toEqual(['Aluguel', 'INSS'])

    expect(sortBy('Min. Wage')).toHaveAttribute('aria-sort', 'ascending')
    expect(descriptionsOf()).toEqual(['Aluguel', 'INSS'])

    expect(sortBy('Value')).toHaveAttribute('aria-sort', 'ascending')
    expect(descriptionsOf()).toEqual(['Aluguel', 'INSS'])

    expect(sortBy('Status')).toHaveAttribute('aria-sort', 'ascending')
    expect(descriptionsOf()).toEqual(['Aluguel', 'INSS'])
  })

  describe('bill forms', () => {
    async function openNewBill() {
      render(<MensaisPage />)
      fireEvent.click(await screen.findByRole('button', { name: 'New bill' }))
      return screen.findByRole('form', { name: 'New bill' })
    }

    async function openEditInss() {
      render(<MensaisPage />)
      fireEvent.click(await screen.findByRole('button', { name: 'Edit bill INSS' }))
      return screen.findByRole('form', { name: 'Edit bill' })
    }

    function fillNewBill() {
      fireEvent.change(screen.getByLabelText(/^Description/), { target: { value: 'Aluguel' } })
      fireEvent.change(screen.getByLabelText(/^Due day/), { target: { value: '5' } })
      fireEvent.change(screen.getByLabelText(/^Value/), { target: { value: '1000' } })
    }

    it('names the bill being edited and focuses Due day, the first field it can change', async () => {
      await openEditInss()

      expect(screen.getByLabelText('Bill')).toHaveValue('INSS · Brasil')
      expect(screen.getByLabelText('Bill')).toHaveAttribute('readonly')
      await waitFor(() => expect(screen.getByLabelText(/^Due day/)).toHaveFocus())
      expect(screen.getByLabelText(/^Due day/)).toHaveValue(10)
    })

    it('saves a changed due day', async () => {
      updateMensaisBillMock.mockResolvedValue({ ...BILLS[0], dueDay: 12 })
      const form = await openEditInss()

      fireEvent.change(screen.getByLabelText(/^Due day/), { target: { value: '12' } })
      fireEvent.click(within(form).getByRole('button', { name: 'Save' }))

      await waitFor(() =>
        expect(updateMensaisBillMock).toHaveBeenCalledWith('b1', expect.objectContaining({ dueDay: 12, value: 850 })),
      )
    })

    it('rejects a due day outside 1 to 31', async () => {
      const form = await openEditInss()

      fireEvent.change(screen.getByLabelText(/^Due day/), { target: { value: '32' } })
      fireEvent.click(within(form).getByRole('button', { name: 'Save' }))

      expect(await screen.findByText('Due day must be between 1 and 31.')).toBeInTheDocument()
      expect(updateMensaisBillMock).not.toHaveBeenCalled()
    })

    it('names a UK bill being edited', async () => {
      render(<MensaisPage />)
      fireEvent.click(await screen.findByRole('button', { name: 'Edit bill Council Tax' }))

      await screen.findByRole('form', { name: 'Edit bill' })
      expect(screen.getByLabelText('Bill')).toHaveValue('Council Tax · UK')
    })

    it('returns focus to the Edit it was opened from once the edit is saved', async () => {
      updateMensaisBillMock.mockResolvedValue({ ...BILLS[0], value: 900 })
      render(<MensaisPage />)
      const edit = await screen.findByRole('button', { name: 'Edit bill INSS' })
      edit.focus()
      fireEvent.click(edit)
      const form = await screen.findByRole('form', { name: 'Edit bill' })
      await waitFor(() => expect(screen.getByLabelText(/^Due day/)).toHaveFocus())

      fireEvent.click(within(form).getByRole('button', { name: 'Save' }))

      await waitFor(() => expect(screen.queryByRole('form', { name: 'Edit bill' })).not.toBeInTheDocument())
      await waitFor(() => expect(screen.getByRole('button', { name: 'Edit bill INSS' })).toHaveFocus())
    })

    it('keeps a saving Edit open and blocks New bill and the other Edits until it settles', async () => {
      updateMensaisBillMock.mockReturnValue(never())
      const form = await openEditInss()
      fireEvent.change(screen.getByLabelText(/^Value/), { target: { value: '900' } })
      fireEvent.click(within(form).getByRole('button', { name: 'Save' }))
      await within(form).findByRole('button', { name: 'Saving…', hidden: true })

      const otherEdit = screen.getByRole('button', { name: 'Edit bill Council Tax', hidden: true })
      const newBill = screen.getByRole('button', { name: 'New bill', hidden: true })
      fireEvent.click(otherEdit)
      fireEvent.click(newBill)

      expect(screen.getByRole('form', { name: 'Edit bill', hidden: true })).toBe(form)
      expect(screen.getByLabelText(/^Value/)).toHaveValue('900')
      expect(screen.queryByRole('form', { name: 'New bill', hidden: true })).not.toBeInTheDocument()
      expect(otherEdit).toHaveAttribute('aria-disabled', 'true')
      expect(otherEdit).toHaveAccessibleDescription('A bill is being saved.')
      expect(newBill).toHaveAttribute('aria-disabled', 'true')
      expect(newBill).toHaveAccessibleDescription('A bill is being saved.')
    })

    it('keeps a saving New bill open and blocks the row Edits', async () => {
      createMensaisBillMock.mockReturnValue(never())
      const form = await openNewBill()
      fillNewBill()
      fireEvent.click(within(form).getByRole('button', { name: 'Add bill' }))
      await within(form).findByRole('button', { name: 'Saving…', hidden: true })

      const edit = screen.getByRole('button', { name: 'Edit bill INSS', hidden: true })
      fireEvent.click(edit)

      expect(edit).toHaveAttribute('aria-disabled', 'true')
      expect(screen.queryByRole('dialog', { name: 'Discard unsaved changes?', hidden: true })).not.toBeInTheDocument()
      expect(screen.getByRole('form', { name: 'New bill', hidden: true })).toBe(form)
      expect(screen.queryByRole('form', { name: 'Edit bill', hidden: true })).not.toBeInTheDocument()
      expect(screen.getByLabelText(/^Description/)).toHaveValue('Aluguel')
    })

    it('focuses the first field when New bill opens', async () => {
      await openNewBill()

      await waitFor(() => expect(screen.getByLabelText(/^Area/)).toHaveFocus())
    })

    it('validates only after Save, then focuses the first invalid field', async () => {
      const form = await openNewBill()

      expect(screen.getByLabelText(/^Description/)).not.toHaveAttribute('aria-invalid', 'true')
      fireEvent.click(within(form).getByRole('button', { name: 'Add bill' }))

      expect(await screen.findByText('Description is required.')).toBeInTheDocument()
      expect(screen.getByText('Due day must be between 1 and 31.')).toBeInTheDocument()
      await waitFor(() => expect(screen.getByLabelText(/^Description/)).toHaveFocus())
      expect(createMensaisBillMock).not.toHaveBeenCalled()
    })

    it('submits from a field with Enter', async () => {
      createMensaisBillMock.mockReturnValue(never())
      await openNewBill()
      fillNewBill()

      fireEvent.submit(screen.getByLabelText(/^Value/))

      await waitFor(() => expect(createMensaisBillMock).toHaveBeenCalledTimes(1))
    })

    it('keeps Save focusable and reads Saving… while the bill is being added', async () => {
      createMensaisBillMock.mockReturnValue(never())
      const form = await openNewBill()
      fillNewBill()

      fireEvent.click(within(form).getByRole('button', { name: 'Add bill' }))

      const saving = await within(form).findByRole('button', { name: 'Saving…' })
      expect(saving).toHaveAttribute('aria-disabled', 'true')
      expect(saving).not.toBeDisabled()
      fireEvent.click(saving)
      expect(createMensaisBillMock).toHaveBeenCalledTimes(1)
    })

    it('closes a clean form on Cancel without asking and returns focus to New bill', async () => {
      const form = await openNewBill()

      fireEvent.click(within(form).getByRole('button', { name: 'Cancel' }))

      expect(screen.queryByRole('form', { name: 'New bill' })).not.toBeInTheDocument()
      expect(screen.queryByRole('dialog', { name: 'Discard unsaved changes?', hidden: true })).not.toBeInTheDocument()
      expect(screen.getByRole('button', { name: 'New bill' })).toHaveFocus()
    })

    it('asks before discarding a changed New bill on Cancel; Keep editing keeps the values', async () => {
      const form = await openNewBill()
      fireEvent.change(screen.getByLabelText(/^Description/), { target: { value: 'Aluguel' } })

      fireEvent.click(within(form).getByRole('button', { name: 'Cancel' }))
      const prompt = await findDialog('Discard unsaved changes?')
      fireEvent.click(within(prompt).getByRole('button', { name: 'Keep editing', hidden: true }))

      await waitFor(() => expect(screen.queryByRole('dialog', { hidden: true })).not.toBeInTheDocument())
      expect(screen.getByLabelText(/^Description/)).toHaveValue('Aluguel')
    })

    it('discards a changed New bill after confirming and returns focus to New bill', async () => {
      const form = await openNewBill()
      const area = screen.getByLabelText(/^Area/)
      fireEvent.change(area, { target: { value: (area as HTMLSelectElement).value === 'UK' ? 'Brasil' : 'UK' } })

      fireEvent.click(within(form).getByRole('button', { name: 'Cancel' }))
      const prompt = await findDialog('Discard unsaved changes?')
      fireEvent.click(within(prompt).getByRole('button', { name: 'Discard', hidden: true }))

      await waitFor(() => expect(screen.queryByRole('form', { name: 'New bill' })).not.toBeInTheDocument())
      await waitFor(() => expect(screen.getByRole('button', { name: 'New bill' })).toHaveFocus())
    })

    it('sends Escape on a changed form through the discard prompt, and closes a clean one', async () => {
      const form = await openEditInss()

      fireEvent.change(screen.getByLabelText(/^Value/), { target: { value: '900' } })
      fireEvent.keyDown(screen.getByLabelText(/^Value/), { key: 'Escape' })
      const prompt = await findDialog('Discard unsaved changes?')
      expect(form).toBeInTheDocument()

      fireEvent.click(within(prompt).getByRole('button', { name: 'Keep editing', hidden: true }))
      fireEvent.change(screen.getByLabelText(/^Value/), { target: { value: '850' } })
      fireEvent.keyDown(screen.getByLabelText(/^Value/), { key: 'Escape' })
      await waitFor(() => expect(screen.queryByRole('form', { name: 'Edit bill' })).not.toBeInTheDocument())
    })

    it('asks before opening another form over a changed one', async () => {
      await openEditInss()
      fireEvent.change(screen.getByLabelText(/^Value/), { target: { value: '900' } })

      fireEvent.click(screen.getByRole('button', { name: 'New bill' }))

      const prompt = await findDialog('Discard unsaved changes?')
      expect(screen.queryByRole('form', { name: 'New bill' })).not.toBeInTheDocument()
      fireEvent.click(within(prompt).getByRole('button', { name: 'Discard', hidden: true }))
      expect(await screen.findByRole('form', { name: 'New bill' })).toBeInTheDocument()
      expect(screen.queryByRole('form', { name: 'Edit bill' })).not.toBeInTheDocument()
    })

    it('keeps the entered values and moves focus to the server error when adding fails', async () => {
      createMensaisBillMock.mockRejectedValue(new Error('Server down'))
      const form = await openNewBill()
      fillNewBill()

      fireEvent.click(within(form).getByRole('button', { name: 'Add bill' }))

      const alert = await findErrorAlert()
      expect(alert).toHaveTextContent('Server down')
      await waitFor(() => expect(alert).toHaveFocus())
      expect(screen.getByLabelText(/^Description/)).toHaveValue('Aluguel')
    })
  })
})

describe('MensaisPage as a viewer', () => {
  beforeEach(() => {
    getAccountsMock.mockReset().mockResolvedValue(ACCOUNTS)
    getCategoriesMock.mockReset().mockResolvedValue(CATEGORIES)
  })

  it('[AC P79-F03-read-only-screens-02] shows the bills and their status with nothing to change', async () => {
    getMensaisBillsMock.mockReset().mockResolvedValue(BILLS)

    renderAsViewer(<MensaisPage />)

    for (const table of await screen.findAllByRole('table')) {
      expectReadOnlyGrid(table)
      expect(table).toHaveTextContent('Unset')
    }
    expect(screen.queryByRole('button', { name: /new bill|reset|edit|delete|status:/i })).not.toBeInTheDocument()
  })

  it('[AC P79-F03-read-only-screens-02] does not invite to add the first bill', async () => {
    getMensaisBillsMock.mockReset().mockResolvedValue([])

    renderAsViewer(<MensaisPage />)

    expect(await screen.findByText('No Brasil bills yet.')).toBeInTheDocument()
    expect(screen.getByText('No UK bills yet.')).toBeInTheDocument()
  })
})
