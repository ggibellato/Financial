import { fireEvent, render, screen, waitFor } from '../../test/renderWithFluent'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import BrokersPage from '../BrokersPage'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { BrokerDto } from '../../api/types'
import { confirmDelete } from '../../test-utils/confirmDelete'
import { findErrorAlert } from '../../test-utils/errorAlert'
import { deferred } from '../../test-utils/deferred'
import { optionNames } from '../../test-utils/optionNames'

const { getAdminBrokersMock, createBrokerMock, updateBrokerMock, setCostBasisMethodMock, deleteBrokerMock } =
  vi.hoisted(() => ({
    getAdminBrokersMock: vi.fn<FinancialApiClient['getAdminBrokers']>(),
    createBrokerMock: vi.fn<FinancialApiClient['createBroker']>(),
    updateBrokerMock: vi.fn<FinancialApiClient['updateBroker']>(),
    setCostBasisMethodMock: vi.fn<FinancialApiClient['setCostBasisMethod']>(),
    deleteBrokerMock: vi.fn<FinancialApiClient['deleteBroker']>(),
  }))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: {
    getAdminBrokers: getAdminBrokersMock,
    createBroker: createBrokerMock,
    updateBroker: updateBrokerMock,
    setCostBasisMethod: setCostBasisMethodMock,
    deleteBroker: deleteBrokerMock,
  } as Partial<FinancialApiClient>,
}))

const BROKERS: BrokerDto[] = [
  { name: 'XPI', currency: 'BRL', status: 'Active', portfolioCount: 2, costBasisMethod: 'AverageCost', legalName: null, cnpj: null, includeInTithe: false },
  { name: 'Avenue', currency: 'USD', status: 'Active', portfolioCount: 0, costBasisMethod: 'AverageCost', legalName: null, cnpj: null, includeInTithe: false },
]

describe('BrokersPage', () => {
  beforeEach(() => {
    getAdminBrokersMock.mockReset()
    createBrokerMock.mockReset()
    updateBrokerMock.mockReset()
    setCostBasisMethodMock.mockReset()
    deleteBrokerMock.mockReset()
    getAdminBrokersMock.mockResolvedValue(BROKERS)
  })

  it('renders the broker list once loaded', async () => {
    render(<BrokersPage />)

    await waitFor(() => expect(screen.getByText('XPI')).toBeInTheDocument())
    expect(screen.getByText('Avenue')).toBeInTheDocument()
  })

  it('lists an active and a historic broker of the same name as two rows without a duplicate-key warning', async () => {
    const consoleError = vi.spyOn(console, 'error').mockImplementation(() => {})
    getAdminBrokersMock.mockResolvedValue([
      BROKERS[0],
      { ...BROKERS[0], status: 'Historic', portfolioCount: 0 },
    ])
    render(<BrokersPage />)

    await waitFor(() => expect(screen.getAllByText('XPI')).toHaveLength(2))
    expect(screen.getByText('Historic')).toBeInTheDocument()
    expect(consoleError.mock.calls.flat().join(' ')).not.toMatch(/same key/)
    consoleError.mockRestore()
  })

  it('shows the empty state when there are no brokers', async () => {
    getAdminBrokersMock.mockResolvedValue([])
    render(<BrokersPage />)

    expect(await screen.findByText('No brokers yet — create one to get started.')).toBeInTheDocument()
  })

  it('shows an error state with retry on load failure', async () => {
    getAdminBrokersMock.mockRejectedValue(new Error('Network down'))
    render(<BrokersPage />)

    expect(await screen.findByRole('alert')).toHaveTextContent('Network down')
  })

  it('creates a broker through the New broker dialog', async () => {
    createBrokerMock.mockResolvedValue({
      name: 'New Broker',
      currency: 'BRL',
      status: 'Active',
      portfolioCount: 0,
      costBasisMethod: 'AverageCost',
      legalName: null,
      cnpj: null,
      includeInTithe: false,
    })
    render(<BrokersPage />)
    await waitFor(() => expect(screen.getByText('XPI')).toBeInTheDocument())

    fireEvent.click(screen.getByRole('button', { name: 'New broker' }))
    fireEvent.change(screen.getByLabelText(/^Name/), { target: { value: 'New Broker' } })
    fireEvent.click(screen.getByRole('button', { name: 'Add broker' }))

    await waitFor(() =>
      expect(createBrokerMock).toHaveBeenCalledWith({
        name: 'New Broker',
        currency: 'BRL',
        costBasisMethod: 'AverageCost',
        legalName: null,
        cnpj: null,
        includeInTithe: false,
      }),
    )
    await waitFor(() => expect(screen.queryByRole('heading', { name: 'New broker' })).not.toBeInTheDocument())
  })

  it('[AC P73-F02-broker-legal-name-and-cnpj-01] creates a BRL broker with its legal name and CNPJ', async () => {
    createBrokerMock.mockResolvedValue({ ...BROKERS[0], name: 'Inter', portfolioCount: 0 })
    render(<BrokersPage />)
    await waitFor(() => expect(screen.getByText('XPI')).toBeInTheDocument())

    fireEvent.click(screen.getByRole('button', { name: 'New broker' }))
    fireEvent.change(screen.getByLabelText(/^Name/), { target: { value: 'Inter' } })
    fireEvent.change(screen.getByRole('textbox', { name: /^Legal name/ }), { target: { value: ' XP INVESTIMENTOS CCTVM S/A ' } })
    fireEvent.change(screen.getByRole('textbox', { name: /^CNPJ/ }), { target: { value: '02.332.886/0001-04' } })
    fireEvent.click(screen.getByRole('button', { name: 'Add broker' }))

    await waitFor(() =>
      expect(createBrokerMock).toHaveBeenCalledWith({
        name: 'Inter',
        currency: 'BRL',
        costBasisMethod: 'AverageCost',
        legalName: 'XP INVESTIMENTOS CCTVM S/A',
        cnpj: '02332886000104',
        includeInTithe: false,
      }),
    )
  })

  it('edits a broker through its row action', async () => {
    updateBrokerMock.mockResolvedValue({
      name: 'XPI Renamed',
      currency: 'BRL',
      status: 'Active',
      portfolioCount: 2,
      costBasisMethod: 'AverageCost',
      legalName: null,
      cnpj: null,
      includeInTithe: false,
    })
    render(<BrokersPage />)
    await waitFor(() => expect(screen.getByText('XPI')).toBeInTheDocument())

    fireEvent.click(screen.getByRole('button', { name: 'Edit XPI' }))
    expect(screen.getByRole('heading', { name: 'Edit broker' })).toBeInTheDocument()
    fireEvent.change(screen.getByLabelText(/^Name/), { target: { value: 'XPI Renamed' } })
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() =>
      expect(updateBrokerMock).toHaveBeenCalledWith('XPI', { name: 'XPI Renamed', currency: 'BRL', legalName: null, cnpj: null, includeInTithe: false }, 'active'),
    )
    expect(setCostBasisMethodMock).not.toHaveBeenCalled()
  })

  it('[AC P73-F02-broker-legal-name-and-cnpj-05] saves the legal name and CNPJ typed for a historic broker, forwarding scope=historic', async () => {
    const historic: BrokerDto = { ...BROKERS[0], status: 'Historic', portfolioCount: 0 }
    const typed = { legalName: 'XP INVESTIMENTOS CCTVM S/A', cnpj: '02332886000104', includeInTithe: false }
    getAdminBrokersMock.mockResolvedValue([historic])
    updateBrokerMock.mockResolvedValue({ ...historic, ...typed })
    render(<BrokersPage />)
    await waitFor(() => expect(screen.getByText('XPI')).toBeInTheDocument())

    fireEvent.click(screen.getByRole('button', { name: 'Edit XPI' }))
    fireEvent.change(screen.getByRole('textbox', { name: /^Legal name/ }), { target: { value: typed.legalName } })
    fireEvent.change(screen.getByRole('textbox', { name: /^CNPJ/ }), { target: { value: '02.332.886/0001-04' } })
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() =>
      expect(updateBrokerMock).toHaveBeenCalledWith('XPI', { name: 'XPI', currency: 'BRL', ...typed, includeInTithe: false }, 'historic'),
    )
  })

  it('keeps the dialog open with the typed legal name and CNPJ when the save fails', async () => {
    updateBrokerMock.mockRejectedValue(new Error('Server unavailable'))
    render(<BrokersPage />)
    await waitFor(() => expect(screen.getByText('XPI')).toBeInTheDocument())

    fireEvent.click(screen.getByRole('button', { name: 'Edit XPI' }))
    fireEvent.change(screen.getByRole('textbox', { name: /^Legal name/ }), { target: { value: 'XP INVESTIMENTOS CCTVM S/A' } })
    fireEvent.change(screen.getByRole('textbox', { name: /^CNPJ/ }), { target: { value: '02.332.886/0001-04' } })
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByText('Server unavailable')).toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'Edit broker' })).toBeInTheDocument()
    expect(screen.getByRole('textbox', { name: /^Legal name/ })).toHaveValue('XP INVESTIMENTOS CCTVM S/A')
    expect(screen.getByRole('textbox', { name: /^CNPJ/ })).toHaveValue('02.332.886/0001-04')
  })

  it('edits a historic broker through its row action, forwarding scope=historic', async () => {
    // Regression: the same broker name can have both an Active and a Historic record; without
    // forwarding the row's own status as the scope, this would resolve to the wrong (Active) one.
    getAdminBrokersMock.mockResolvedValue([
      ...BROKERS,
      { name: 'Closed Broker', currency: 'GBP', status: 'Historic', portfolioCount: 0, costBasisMethod: 'AverageCost', legalName: null, cnpj: null, includeInTithe: false },
    ])
    updateBrokerMock.mockResolvedValue({
      name: 'Closed Broker Renamed',
      currency: 'GBP',
      status: 'Historic',
      portfolioCount: 0,
      costBasisMethod: 'AverageCost',
      legalName: null,
      cnpj: null,
      includeInTithe: false,
    })
    render(<BrokersPage />)
    await waitFor(() => expect(screen.getByText('Closed Broker')).toBeInTheDocument())

    fireEvent.click(screen.getByRole('button', { name: 'Edit Closed Broker' }))
    fireEvent.change(screen.getByLabelText(/^Name/), { target: { value: 'Closed Broker Renamed' } })
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() =>
      expect(updateBrokerMock).toHaveBeenCalledWith(
        'Closed Broker',
        { name: 'Closed Broker Renamed', currency: 'GBP', legalName: null, cnpj: null, includeInTithe: false },
        'historic',
      ),
    )
  })

  it('[AC P50-F04-react-disposals-and-cost-basis-04] also calls setCostBasisMethod when editing changes the cost basis method', async () => {
    updateBrokerMock.mockResolvedValue({
      name: 'XPI',
      currency: 'BRL',
      status: 'Active',
      portfolioCount: 2,
      costBasisMethod: 'AverageCost',
      legalName: null,
      cnpj: null,
      includeInTithe: false,
    })
    setCostBasisMethodMock.mockResolvedValue({
      name: 'XPI',
      currency: 'BRL',
      status: 'Active',
      portfolioCount: 2,
      costBasisMethod: 'FIFO',
      legalName: null,
      cnpj: null,
      includeInTithe: false,
    })
    render(<BrokersPage />)
    await waitFor(() => expect(screen.getByText('XPI')).toBeInTheDocument())

    fireEvent.click(screen.getByRole('button', { name: 'Edit XPI' }))
    expect(optionNames(screen.getByRole('combobox', { name: /^Cost basis method/ }))).toEqual(['Average cost', 'FIFO', 'Specific ID'])
    fireEvent.change(screen.getByRole('combobox', { name: /^Cost basis method/ }), { target: { value: 'FIFO' } })
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(setCostBasisMethodMock).toHaveBeenCalledWith('XPI', { method: 'FIFO' }, 'active'))
  })

  it('reports a partial-success error (not a full-failure one) when the rename commits but the method change fails', async () => {
    updateBrokerMock.mockResolvedValue({
      name: 'XPI Renamed',
      currency: 'BRL',
      status: 'Active',
      portfolioCount: 2,
      costBasisMethod: 'AverageCost',
      legalName: null,
      cnpj: null,
      includeInTithe: false,
    })
    setCostBasisMethodMock.mockRejectedValue(new Error('Regeneration failed'))
    render(<BrokersPage />)
    await waitFor(() => expect(screen.getByText('XPI')).toBeInTheDocument())

    fireEvent.click(screen.getByRole('button', { name: 'Edit XPI' }))
    fireEvent.change(screen.getByLabelText(/^Name/), { target: { value: 'XPI Renamed' } })
    fireEvent.change(screen.getByRole('combobox', { name: /^Cost basis method/ }), { target: { value: 'FIFO' } })
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByText(/"XPI Renamed" was saved, but its cost basis method could not be changed/)).toBeInTheDocument()
    // The dialog must still be open, targeting the already-renamed broker - not the old name,
    // which no longer exists server-side after the partial success.
    expect(screen.getByRole('heading', { name: 'Edit broker' })).toBeInTheDocument()
  })

  it('disables delete confirmation when the broker still has portfolios', async () => {
    render(<BrokersPage />)
    await waitFor(() => expect(screen.getByText('XPI')).toBeInTheDocument())

    fireEvent.click(screen.getByRole('button', { name: 'Delete XPI' }))

    expect(screen.getByText(/still has 2 portfolio\(s\) and cannot be deleted/)).toBeInTheDocument()
    const confirmButtons = screen.getAllByRole('button', { name: 'Delete' })
    expect(confirmButtons[confirmButtons.length - 1]).toBeDisabled()
  })

  it('deletes an empty Active broker and shows the Historic-archive wording', async () => {
    deleteBrokerMock.mockResolvedValue(undefined)
    render(<BrokersPage />)
    await waitFor(() => expect(screen.getByText('Avenue')).toBeInTheDocument())

    fireEvent.click(screen.getByRole('button', { name: 'Delete Avenue' }))

    expect(screen.getByText(/will move to the Historic list/)).toBeInTheDocument()
    const confirmButtons = screen.getAllByRole('button', { name: 'Delete' })
    fireEvent.click(confirmButtons[confirmButtons.length - 1])

    await waitFor(() => expect(deleteBrokerMock).toHaveBeenCalledWith('Avenue'))
  })

  it('keeps focus on the list after a delete reloads it', async () => {
    deleteBrokerMock.mockResolvedValue(undefined)
    render(<BrokersPage />)
    const deleteAvenue = await screen.findByRole('button', { name: 'Delete Avenue' })
    getAdminBrokersMock.mockResolvedValue([BROKERS[0]])

    deleteAvenue.focus()
    fireEvent.click(deleteAvenue)
    const confirmButtons = screen.getAllByRole('button', { name: 'Delete' })
    fireEvent.click(confirmButtons[confirmButtons.length - 1])

    await waitFor(() => expect(screen.getByRole('button', { name: 'Delete XPI', hidden: true })).toHaveFocus())
  })

  it('keeps focus on the deleting row, then moves it to the next row once the delete completes', async () => {
    const pendingDelete = deferred<void>()
    deleteBrokerMock.mockReturnValue(pendingDelete.promise)
    getAdminBrokersMock.mockResolvedValue([...BROKERS, INTER])
    render(<BrokersPage />)
    await confirmDelete('Avenue', 'broker')

    await waitFor(() => expect(screen.getByRole('button', { name: 'Deleting Avenue', hidden: true })).toHaveFocus())

    getAdminBrokersMock.mockResolvedValue([BROKERS[0], INTER])
    pendingDelete.resolve()

    await waitFor(() => expect(screen.getByRole('button', { name: 'Delete Inter', hidden: true })).toHaveFocus())
  })

  it('moves focus to the announced error when a delete fails', async () => {
    deleteBrokerMock.mockRejectedValue(new Error('Avenue could not be deleted.'))
    render(<BrokersPage />)
    await confirmDelete('Avenue', 'broker')

    const alert = await findErrorAlert({ hidden: true })
    expect(alert).toHaveTextContent('Avenue could not be deleted.')
    await waitFor(() => expect(alert).toHaveFocus())
  })

  it('[AC P77-F01-uk-investment-income-in-the-tithe-base-01] saves Include in tithe ticked on a GBP broker', async () => {
    const gbpBroker: BrokerDto = { ...BROKERS[0], name: 'Trading 212', currency: 'GBP' }
    getAdminBrokersMock.mockResolvedValue([gbpBroker])
    updateBrokerMock.mockResolvedValue({ ...gbpBroker, includeInTithe: true })
    render(<BrokersPage />)
    await waitFor(() => expect(screen.getByText('Trading 212')).toBeInTheDocument())

    fireEvent.click(screen.getByRole('button', { name: 'Edit Trading 212' }))
    fireEvent.click(screen.getByRole('checkbox', { name: 'Include in tithe' }))
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() =>
      expect(updateBrokerMock).toHaveBeenCalledWith(
        'Trading 212',
        { name: 'Trading 212', currency: 'GBP', legalName: null, cnpj: null, includeInTithe: true },
        'active',
      ),
    )
  })
})

const INTER: BrokerDto = { name: 'Inter', currency: 'BRL', status: 'Active', portfolioCount: 0, costBasisMethod: 'AverageCost', legalName: null, cnpj: null, includeInTithe: false }
