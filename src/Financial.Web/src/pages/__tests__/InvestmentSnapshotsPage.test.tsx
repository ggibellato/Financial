import { renderAsViewer } from '../../test/renderAsViewer'
import { expectReadOnlyGrid } from '../../test/expectReadOnlyGrid'
import { fireEvent, render, screen, waitFor } from '../../test/renderWithFluent'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import InvestmentSnapshotsPage from '../InvestmentSnapshotsPage'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { InvestmentSnapshotDto } from '../../api/types'

const { getInvestmentSnapshotsMock, saveInvestmentSnapshotValueMock, getInvestmentSnapshotSuggestionsMock } = vi.hoisted(() => ({
  getInvestmentSnapshotsMock: vi.fn<FinancialApiClient['getInvestmentSnapshots']>(),
  saveInvestmentSnapshotValueMock: vi.fn<FinancialApiClient['saveInvestmentSnapshotValue']>(),
  getInvestmentSnapshotSuggestionsMock: vi.fn<FinancialApiClient['getInvestmentSnapshotSuggestions']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: {
    getInvestmentSnapshots: getInvestmentSnapshotsMock,
    saveInvestmentSnapshotValue: saveInvestmentSnapshotValueMock,
    getInvestmentSnapshotSuggestions: getInvestmentSnapshotSuggestionsMock,
  } as Partial<FinancialApiClient>,
}))

const SNAPSHOTS: InvestmentSnapshotDto[] = Array.from({ length: 11 }, (_, i) => ({
  accountId: `a${i}`,
  accountName: `Account${i}`,
  isLiability: i === 1,
  year: 2026,
  month: 7,
  value: 100 * i,
}))

describe('InvestmentSnapshotsPage', () => {
  beforeEach(() => {
    getInvestmentSnapshotsMock.mockReset()
    saveInvestmentSnapshotValueMock.mockReset()
    getInvestmentSnapshotSuggestionsMock.mockReset()
    getInvestmentSnapshotsMock.mockResolvedValue(SNAPSHOTS)
    getInvestmentSnapshotSuggestionsMock.mockResolvedValue({ suggestions: [], notUpdated: [] })
  })

  it('shows a loading state before data arrives', () => {
    render(<InvestmentSnapshotsPage />)

    expect(screen.getByText('Loading…')).toBeInTheDocument()
  })

  it('shows an error state with retry when the fetch fails', async () => {
    getInvestmentSnapshotsMock.mockRejectedValue(new Error('Network down'))

    render(<InvestmentSnapshotsPage />)

    await waitFor(() => expect(screen.getByRole('alert')).toBeInTheDocument())
    expect(screen.getByText('Network down')).toBeInTheDocument()
  })

  it('renders all 11 accounts with their values once loaded', async () => {
    render(<InvestmentSnapshotsPage />)

    await waitFor(() => expect(screen.getByText('Account0')).toBeInTheDocument())
    expect(screen.getAllByRole('row')).toHaveLength(13)
    expect(screen.getByText('Account1 (liability)')).toBeInTheDocument()
  })

  it('renders the total value net of liability accounts', async () => {
    render(<InvestmentSnapshotsPage />)

    await waitFor(() => expect(screen.getByText('Account0')).toBeInTheDocument())
    // values 0..1000 step 100 sum to 5500; Account1 (value 100) is a liability, so it is subtracted twice: 5500 - 200 = 5300
    expect(screen.getByText('5,300.00')).toBeInTheDocument()
  })

  it('edits a row value and saves, updating the displayed row', async () => {
    saveInvestmentSnapshotValueMock.mockResolvedValue({ ...SNAPSHOTS[0], value: 999 })
    render(<InvestmentSnapshotsPage />)

    await waitFor(() => expect(screen.getByText('Account0')).toBeInTheDocument())

    expect(screen.getByRole('button', { name: 'Edit snapshot Account1 (liability)' })).toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Edit snapshot Account0' }))

    expect(screen.getByRole('heading', { name: 'Edit snapshot – July 2026' })).toBeInTheDocument()
    const valueInput = screen.getByDisplayValue('0.00')
    fireEvent.change(valueInput, { target: { value: '999' } })

    getInvestmentSnapshotsMock.mockResolvedValue([{ ...SNAPSHOTS[0], value: 999 }, ...SNAPSHOTS.slice(1)])
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(saveInvestmentSnapshotValueMock).toHaveBeenCalledWith(2026, 7, 'a0', { value: 999 }))
    await waitFor(() => expect(screen.getByText('999.00')).toBeInTheDocument())
  })

  it('shows the account being edited in a read-only Account field', async () => {
    render(<InvestmentSnapshotsPage />)

    await waitFor(() => expect(screen.getByText('Account0')).toBeInTheDocument())
    fireEvent.click(screen.getAllByRole('button', { name: /^Edit snapshot\b/ })[0])

    const accountInput = screen.getByLabelText('Account')
    expect(accountInput).toHaveValue('Account0')
    expect(accountInput).toHaveAttribute('readonly')
    expect(accountInput).toBeEnabled()
  })

  it('keeps naming the month being edited when another month is shown', async () => {
    render(<InvestmentSnapshotsPage />)
    await waitFor(() => expect(screen.getByText('Account0')).toBeInTheDocument())
    fireEvent.click(screen.getByRole('button', { name: 'Edit snapshot Account0' }))

    fireEvent.change(screen.getByLabelText('Month'), { target: { value: '2026-09' } })

    await waitFor(() => expect(getInvestmentSnapshotsMock).toHaveBeenLastCalledWith(2026, 9))
    expect(screen.getByRole('heading', { name: 'Edit snapshot – July 2026' })).toBeInTheDocument()
  })

  it('sorts rows by clicking the Value column header, keeping the totals row fixed as the last row', async () => {
    const { container } = render(<InvestmentSnapshotsPage />)

    await waitFor(() => expect(screen.getByText('Account0')).toBeInTheDocument())

    fireEvent.click(screen.getByRole('button', { name: 'Value' }))

    const dataRows = container.querySelectorAll('.investment-snapshots-page__section tbody tr')
    expect(dataRows).toHaveLength(11)
    expect(dataRows[0]).toHaveTextContent('Account0')
    expect(dataRows[10]).toHaveTextContent('Account10')

    fireEvent.click(screen.getByRole('button', { name: 'Value' }))

    const dataRowsDesc = container.querySelectorAll('.investment-snapshots-page__section tbody tr')
    expect(dataRowsDesc[0]).toHaveTextContent('Account10')
    expect(dataRowsDesc[10]).toHaveTextContent('Account0')

    const allRows = screen.getAllByRole('row')
    expect(allRows).toHaveLength(13)
    expect(allRows[allRows.length - 1]).toHaveTextContent('5,300.00')
    expect(screen.getAllByRole('table')).toHaveLength(1)
    expect(allRows[allRows.length - 1].closest('tfoot')).not.toBeNull()
  })

  it('opening suggest values panel closes an open edit snapshot panel and vice versa', async () => {
    render(<InvestmentSnapshotsPage />)
    await waitFor(() => expect(screen.getByText('Account0')).toBeInTheDocument())

    const editButtons = screen.getAllByRole('button', { name: /^Edit snapshot\b/ })
    fireEvent.click(editButtons[0])
    expect(screen.getByRole('heading', { name: 'Edit snapshot – July 2026' })).toBeInTheDocument()

    fireEvent.click(screen.getByRole('button', { name: 'Suggest values' }))
    await waitFor(() => expect(screen.queryByRole('heading', { name: 'Edit snapshot – July 2026' })).not.toBeInTheDocument())
    expect(screen.getByText('No suggestions available for this month.')).toBeInTheDocument()

    fireEvent.click(editButtons[0])
    expect(screen.queryByText('No suggestions available for this month.')).not.toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'Edit snapshot – July 2026' })).toBeInTheDocument()
  })
})

describe('InvestmentSnapshotsPage as a viewer', () => {
  it('[AC P79-F03-read-only-screens-02] shows the values and the total with nothing to change', async () => {
    getInvestmentSnapshotsMock.mockReset().mockResolvedValue(SNAPSHOTS)
    renderAsViewer(<InvestmentSnapshotsPage />)

    const table = await screen.findByRole('table', { name: 'Investment snapshots' })
    expectReadOnlyGrid(table)
    expect(table.querySelectorAll('col')).toHaveLength(2)
    expect(table.querySelectorAll('tfoot td')).toHaveLength(2)
    expect(screen.queryByRole('button', { name: /suggest|edit/i })).not.toBeInTheDocument()
    expect(screen.getByLabelText('Month')).toBeEnabled()
  })
})
