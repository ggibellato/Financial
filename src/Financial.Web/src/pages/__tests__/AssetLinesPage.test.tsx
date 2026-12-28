import userEvent from '@testing-library/user-event'
import { fireEvent, render, screen, waitFor, within } from '../../test/renderWithFluent'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { FinancialApiClient } from '../../api/financialApiClient'
import { account } from '../../test/account'
import { assetLine, assetLineBroker } from '../../test/assetLine'
import { confirmDelete, requestDelete } from '../../test-utils/confirmDelete'
import { deferred, never } from '../../test-utils/deferred'
import { findErrorAlert } from '../../test-utils/errorAlert'
import { findDialog } from '../../test-utils/findDialog'
import AssetLinesPage from '../AssetLinesPage'

const { getAssetLinesMock, getAccountsMock, getAssetLineBrokersMock, createAssetLineMock, updateAssetLineMock, moveAssetLineMock, deleteAssetLineMock } = vi.hoisted(() => ({
  getAssetLinesMock: vi.fn<FinancialApiClient['getAssetLines']>(),
  getAccountsMock: vi.fn<FinancialApiClient['getAccounts']>(),
  getAssetLineBrokersMock: vi.fn<FinancialApiClient['getAssetLineBrokers']>(),
  createAssetLineMock: vi.fn<FinancialApiClient['createAssetLine']>(),
  updateAssetLineMock: vi.fn<FinancialApiClient['updateAssetLine']>(),
  moveAssetLineMock: vi.fn<FinancialApiClient['moveAssetLine']>(),
  deleteAssetLineMock: vi.fn<FinancialApiClient['deleteAssetLine']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: {
    getAssetLines: getAssetLinesMock,
    getAccounts: getAccountsMock,
    getAssetLineBrokers: getAssetLineBrokersMock,
    createAssetLine: createAssetLineMock,
    updateAssetLine: updateAssetLineMock,
    moveAssetLine: moveAssetLineMock,
    deleteAssetLine: deleteAssetLineMock,
  } as Partial<FinancialApiClient>,
}))

const XP = assetLine({ id: 'b1', name: 'XP', section: 'Brazil', currency: 'BRL', isActive: false })
const CHIP = assetLine({ id: 'u1', name: 'Chip', note: 'Two ISA accounts' })
const BARCLAYS = assetLine({ id: 'u2', name: 'Barclays' })
const XE = assetLine({ id: 'u3', name: 'XE' })
const LINES = [XP, CHIP, BARCLAYS, XE]

const ukTable = () => screen.findByRole('table', { name: 'United Kingdom' })
const bodyRows = (table: HTMLElement) =>
  within(table).getAllByRole('row', { hidden: true }).slice(1).map((row) => within(row).getAllByRole('cell', { hidden: true }).slice(0, 4).map((cell) => cell.textContent))
const names = (table: HTMLElement) => bodyRows(table).map(([name]) => name)
const button = (name: string) => screen.getByRole('button', { name })

describe('AssetLinesPage', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    getAssetLinesMock.mockResolvedValue(LINES)
    getAccountsMock.mockResolvedValue([account({ id: 'a1', name: 'Chase' })])
    getAssetLineBrokersMock.mockResolvedValue([assetLineBroker('XPI', 'BRL', ['FII'])])
    createAssetLineMock.mockResolvedValue(XE)
    updateAssetLineMock.mockResolvedValue(CHIP)
    moveAssetLineMock.mockResolvedValue(undefined)
    deleteAssetLineMock.mockResolvedValue(undefined)
  })

  it('shows one table per section in order, and a section with no line keeps its heading', async () => {
    render(<AssetLinesPage />)

    expect(bodyRows(await ukTable())).toEqual([
      ['Name:Chip', 'Currency:GBP', 'Note:Two ISA accounts', 'Active:Yes'],
      ['Name:Barclays', 'Currency:GBP', 'Note:—', 'Active:Yes'],
      ['Name:XE', 'Currency:GBP', 'Note:—', 'Active:Yes'],
    ])
    expect(screen.getAllByRole('heading', { level: 3 }).map((heading) => heading.textContent)).toEqual(['Brazil', 'United Kingdom', 'Life insurance'])
    expect(screen.getAllByRole('table')).toHaveLength(2)
    expect(screen.getByText('No lines in this section.')).toBeInTheDocument()
  })

  it('[AC P78-F01-asset-lines-06] shows whether a line is active and reactivates it through Edit', async () => {
    render(<AssetLinesPage />)
    const brazil = await screen.findByRole('table', { name: 'Brazil' })
    expect(bodyRows(brazil)[0][3]).toBe('Active:No')
    getAssetLinesMock.mockResolvedValue([{ ...XP, isActive: true }])

    fireEvent.click(button('Edit XP'))
    fireEvent.click(screen.getByRole('switch', { name: 'Active' }))
    fireEvent.click(button('Save'))

    await waitFor(() => expect(bodyRows(screen.getByRole('table', { name: 'Brazil', hidden: true }))[0][3]).toBe('Active:Yes'))
    expect(updateAssetLineMock).toHaveBeenCalledWith('b1', expect.objectContaining({ isActive: true }))
  })

  it('creates a line through the New asset line dialog', async () => {
    render(<AssetLinesPage />)
    await ukTable()

    fireEvent.click(button('New asset line'))
    fireEvent.change(screen.getByLabelText(/^Name/), { target: { value: 'Apartamento' } })
    fireEvent.click(button('Add asset line'))

    await waitFor(() => expect(screen.queryByRole('heading', { name: 'New asset line' })).not.toBeInTheDocument())
    expect(createAssetLineMock).toHaveBeenCalledWith({ name: 'Apartamento', section: 'Brazil', currency: 'BRL', sourceAccountId: null, sourceBroker: null, note: null, isActive: true })
    expect(updateAssetLineMock).not.toHaveBeenCalled()
  })

  it('[AC P78-F01-asset-lines-04] moves a line with the keyboard, keeps the focus on its button and says the new place', async () => {
    render(<AssetLinesPage />)
    await ukTable()
    getAssetLinesMock.mockResolvedValue([XP, CHIP, XE, BARCLAYS])

    button('Move XE up').focus()
    await userEvent.keyboard('{Enter}')

    expect(await screen.findByText('XE moved up. Now 2 of 3 in United Kingdom.')).toHaveAttribute('role', 'status')
    expect(moveAssetLineMock).toHaveBeenCalledWith('u3', { direction: 'Up' })
    expect(names(await ukTable())).toEqual(['Name:Chip', 'Name:XE', 'Name:Barclays'])
    expect(button('Move XE up')).toHaveFocus()
  })

  it('says the new place after a move down', async () => {
    render(<AssetLinesPage />)
    await ukTable()

    fireEvent.click(button('Move Chip down'))

    expect(await screen.findByText('Chip moved down. Now 2 of 3 in United Kingdom.')).toBeInTheDocument()
    expect(moveAssetLineMock).toHaveBeenCalledWith('u1', { direction: 'Down' })
  })

  it('drops the message about a move once a line is deleted', async () => {
    render(<AssetLinesPage />)
    await ukTable()
    fireEvent.click(button('Move Chip down'))
    await screen.findByText(/Chip moved down/)

    await confirmDelete('Chip', 'asset line')

    await waitFor(() => expect(screen.queryByText(/Chip moved down/)).not.toBeInTheDocument())
  })

  it('drops the message about a move once a line is saved', async () => {
    render(<AssetLinesPage />)
    await ukTable()
    fireEvent.click(button('Move Chip down'))
    await screen.findByText(/Chip moved down/)

    fireEvent.click(button('Edit Chip'))
    fireEvent.click(button('Save'))

    await waitFor(() => expect(screen.queryByText(/Chip moved down/)).not.toBeInTheDocument())
  })

  it('blocks a move past the edge of the section, with the reason', async () => {
    render(<AssetLinesPage />)
    await ukTable()

    for (const [name, reason] of [
      ['Move Chip up', 'Already first in its section.'],
      ['Move XE down', 'Already last in its section.'],
      ['Move XP up', 'Already first in its section.'],
      ['Move XP down', 'Already last in its section.'],
    ]) {
      expect(button(name)).toHaveAttribute('aria-disabled', 'true')
      expect(button(name)).toHaveAccessibleDescription(reason)
      fireEvent.click(button(name))
    }

    expect(button('Move Barclays up')).not.toHaveAttribute('aria-disabled')
    expect(button('Move Barclays down')).not.toHaveAttribute('aria-disabled')
    expect(moveAssetLineMock).not.toHaveBeenCalled()
  })

  it('shows progress on the pressed button and blocks every move while one runs', async () => {
    const moving = deferred<void>()
    moveAssetLineMock.mockReturnValue(moving.promise)
    render(<AssetLinesPage />)
    await ukTable()

    fireEvent.click(button('Move XE up'))
    expect(within(button('Move XE up')).getByRole('progressbar')).toBeInTheDocument()
    expect(screen.getAllByRole('progressbar')).toHaveLength(1)
    expect(button('Move Barclays up')).toHaveAccessibleDescription('A move is in progress.')
    fireEvent.click(button('Move Barclays up'))
    moving.resolve()

    await waitFor(() => expect(button('Move Barclays up')).not.toHaveAttribute('aria-disabled'))
    expect(screen.queryByRole('progressbar')).not.toBeInTheDocument()
    expect(moveAssetLineMock).toHaveBeenCalledTimes(1)
  })

  it('[AC P78-F01-asset-lines-08] shows a failed move above the tables and keeps the list', async () => {
    moveAssetLineMock.mockRejectedValue('unknown')
    render(<AssetLinesPage />)
    await ukTable()

    fireEvent.click(button('Move XE up'))

    expect(await findErrorAlert()).toHaveTextContent('The asset line could not be moved. Try again.')
    expect(names(await ukTable())).toEqual(['Name:Chip', 'Name:Barclays', 'Name:XE'])
    expect(screen.queryByText(/moved up/)).not.toBeInTheDocument()
  })

  it('[AC P78-F01-asset-lines-05] deletes a line only after the confirmation', async () => {
    render(<AssetLinesPage />)
    const dialog = await requestDelete('Chip', 'asset line')
    expect(dialog).toHaveTextContent('“Chip” in United Kingdom will be permanently removed.')
    expect(deleteAssetLineMock).not.toHaveBeenCalled()
    fireEvent.click(within(dialog).getByRole('button', { name: 'Cancel', hidden: true }))
    getAssetLinesMock.mockResolvedValue([XP, BARCLAYS, XE])

    await confirmDelete('Chip', 'asset line')

    await waitFor(() => expect(screen.queryByText('Chip')).not.toBeInTheDocument())
    expect(deleteAssetLineMock).toHaveBeenCalledExactlyOnceWith('u1')
  })

  it('[AC P78-F02-asset-records-10] says why a line with values stays and deactivates it instead', async () => {
    const used = { ...CHIP, hasValues: true, sourceAccountId: 'a1' }
    getAssetLinesMock.mockResolvedValue([used, BARCLAYS])
    render(<AssetLinesPage />)
    await ukTable()

    fireEvent.click(button('Delete Chip'))
    const dialog = await findDialog("Can't delete Chip")
    expect(dialog).toHaveTextContent('Chip in United Kingdom has values in saved records and cannot be deleted. Deactivate it instead.')
    getAssetLinesMock.mockResolvedValue([{ ...used, isActive: false }, BARCLAYS])
    fireEvent.click(within(dialog).getByRole('button', { name: 'Deactivate', hidden: true }))

    await waitFor(() => expect(screen.queryByRole('dialog', { hidden: true })).not.toBeInTheDocument())
    expect(updateAssetLineMock).toHaveBeenCalledWith('u1', {
      name: 'Chip', section: 'UnitedKingdom', currency: 'GBP', note: 'Two ISA accounts', sourceAccountId: 'a1', sourceBroker: null, isActive: false,
    })
    expect(deleteAssetLineMock).not.toHaveBeenCalled()
    expect(bodyRows(screen.getByRole('table', { name: 'United Kingdom', hidden: true }))[0][3]).toBe('Active:No')
  })

  it('[AC P78-F05-suggested-values-from-investment-brokers-06] keeps the broker link of a line it deactivates', async () => {
    const sourceBroker = { name: 'Old broker', portfolios: ['ETF'] }
    getAssetLinesMock.mockResolvedValue([{ ...CHIP, hasValues: true, sourceBroker }])
    render(<AssetLinesPage />)
    await ukTable()

    fireEvent.click(button('Delete Chip'))
    fireEvent.click(await screen.findByRole('button', { name: 'Deactivate', hidden: true }))

    await waitFor(() => expect(updateAssetLineMock).toHaveBeenCalledWith('u1', expect.objectContaining({ sourceBroker, isActive: false })))
  })

  it('keeps the dialog open with the message when the line could not be deactivated', async () => {
    getAssetLinesMock.mockResolvedValue([{ ...CHIP, hasValues: true }])
    updateAssetLineMock.mockRejectedValue('unknown')
    render(<AssetLinesPage />)
    await ukTable()

    fireEvent.click(button('Delete Chip'))
    fireEvent.click(await screen.findByRole('button', { name: 'Deactivate', hidden: true }))

    expect(await findErrorAlert({ hidden: true })).toHaveTextContent('The asset line could not be deactivated. Try again.')
    expect(screen.getByRole('button', { name: 'Deactivate', hidden: true })).toBeEnabled()
  })

  it('offers only Close for a line with values that is already inactive', async () => {
    getAssetLinesMock.mockResolvedValue([{ ...CHIP, hasValues: true, isActive: false }])
    render(<AssetLinesPage />)
    await ukTable()

    fireEvent.click(button('Delete Chip'))
    const dialog = await findDialog("Can't delete Chip")

    expect(dialog).toHaveTextContent('It is already inactive.')
    expect(within(dialog).getAllByRole('button', { hidden: true }).map((control) => control.textContent)).toEqual(['Close'])
    fireEvent.click(within(dialog).getByRole('button', { name: 'Close', hidden: true }))
    await waitFor(() => expect(screen.queryByRole('dialog', { hidden: true })).not.toBeInTheDocument())
  })

  it('[AC P78-F01-asset-lines-08] shows a failed delete above the tables', async () => {
    deleteAssetLineMock.mockRejectedValue('unknown')
    render(<AssetLinesPage />)

    await confirmDelete('Chip', 'asset line')

    expect(await findErrorAlert({ hidden: true })).toHaveTextContent('The asset line could not be deleted. Try again.')
    expect(screen.getByText('Chip')).toBeInTheDocument()
  })

  it('[AC P78-F01-asset-lines-08] shows the loading state', () => {
    getAssetLinesMock.mockReturnValue(never())
    render(<AssetLinesPage />)

    expect(screen.getByText(/Loading/)).toBeInTheDocument()
  })

  it('[AC P78-F01-asset-lines-07] shows the empty state when there is no line', async () => {
    getAssetLinesMock.mockResolvedValue([])
    render(<AssetLinesPage />)

    expect(await screen.findByText('No lines yet. Add the first one.')).toBeInTheDocument()
    expect(screen.queryByRole('heading', { level: 3 })).not.toBeInTheDocument()
  })

  it('[AC P78-F01-asset-lines-08] shows a load error and loads the lines on Try again', async () => {
    getAssetLinesMock.mockRejectedValueOnce(new Error('Network down'))
    render(<AssetLinesPage />)
    expect(await screen.findByRole('alert')).toHaveTextContent('Network down')

    fireEvent.click(button('Try again'))

    expect(await ukTable()).toBeInTheDocument()
  })
})
