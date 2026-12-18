import { fireEvent, render, screen, waitFor, within } from '../../test/renderWithFluent'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import AssetsPage from '../AssetsPage'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { AssetAdminDto, BrokerDto, PortfolioDto } from '../../api/types'
import { never } from '../../test-utils/deferred'
import { optionNames } from '../../test-utils/optionNames'
import { duplicateNameRejection, expectDuplicateUnderName } from '../../test-utils/duplicateName'

const {
  getAdminAssetsMock,
  createAssetMock,
  updateAssetMock,
  archiveAssetMock,
  getAdminBrokersMock,
  getAdminPortfoliosMock,
} = vi.hoisted(() => ({
  getAdminAssetsMock: vi.fn<FinancialApiClient['getAdminAssets']>(),
  createAssetMock: vi.fn<FinancialApiClient['createAsset']>(),
  updateAssetMock: vi.fn<FinancialApiClient['updateAsset']>(),
  archiveAssetMock: vi.fn<FinancialApiClient['archiveAsset']>(),
  getAdminBrokersMock: vi.fn<FinancialApiClient['getAdminBrokers']>(),
  getAdminPortfoliosMock: vi.fn<FinancialApiClient['getAdminPortfolios']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: {
    getAdminAssets: getAdminAssetsMock,
    createAsset: createAssetMock,
    updateAsset: updateAssetMock,
    archiveAsset: archiveAssetMock,
    getAdminBrokers: getAdminBrokersMock,
    getAdminPortfolios: getAdminPortfoliosMock,
  } as Partial<FinancialApiClient>,
}))

const ASSETS: AssetAdminDto[] = [
  {
    name: 'BCIA11',
    brokerName: 'XPI',
    portfolioName: 'Default',
    brokerStatus: 'Active',
    isin: 'BR0000000001',
    cnpj: null,
    exchange: 'BVMF',
    ticker: 'BCIA11T',
    country: 'BR',
    localTypeCode: 'FII',
    class: 'RealEstate',
    valuationMethod: 'Unspecified',
    isTrackedByBalance: false,
    hasRecords: false,
    incomePolicy: 'Unknown',
    segment: null,
    pickSource: null,
    quantity: 100,
    positionType: 'Long',
  },
  {
    name: 'CLOSEDASSET',
    brokerName: 'XPI',
    portfolioName: 'Uncategorized',
    brokerStatus: 'Historic',
    isin: '',
    cnpj: null,
    exchange: '',
    ticker: 'CLOSEDT',
    country: 'Unknown',
    localTypeCode: '',
    class: 'Unknown',
    valuationMethod: 'Unspecified',
    isTrackedByBalance: false,
    hasRecords: false,
    incomePolicy: 'Unknown',
    segment: null,
    pickSource: null,
    quantity: 0,
    positionType: 'Flat',
  },
]

const BROKERS: BrokerDto[] = [
  { name: 'XPI', currency: 'BRL', status: 'Active', portfolioCount: 1, costBasisMethod: 'AverageCost', legalName: null, cnpj: null, includeInTithe: false },
]
const PORTFOLIOS: PortfolioDto[] = [{ name: 'Default', brokerName: 'XPI', brokerStatus: 'Active', assetCount: 1, arcaBucket: null }]

describe('AssetsPage', () => {
  beforeEach(() => {
    getAdminAssetsMock.mockReset()
    createAssetMock.mockReset()
    updateAssetMock.mockReset()
    archiveAssetMock.mockReset()
    getAdminBrokersMock.mockReset()
    getAdminPortfoliosMock.mockReset()
    getAdminAssetsMock.mockResolvedValue(ASSETS)
    getAdminBrokersMock.mockResolvedValue(BROKERS)
    getAdminPortfoliosMock.mockResolvedValue(PORTFOLIOS)
  })

  it('renders the asset list once loaded', async () => {
    render(<AssetsPage />)

    await waitFor(() => expect(screen.getByText('BCIA11')).toBeInTheDocument())
    expect(screen.getByText('CLOSEDASSET')).toBeInTheDocument()
  })

  it('shows Not applicable in the quantity cell of a balance-tracked holding', async () => {
    getAdminAssetsMock.mockResolvedValue([{ ...ASSETS[0], name: 'GRAO', isTrackedByBalance: true, quantity: 0 }])
    render(<AssetsPage />)

    const row = (await screen.findByText('GRAO')).closest('tr')!
    expect(within(row).getByRole('img', { name: 'Not applicable, tracked by balance' })).toBeInTheDocument()
    expect(screen.getByText('Not applicable: a holding tracked by balance has no quantity or unit price.')).toBeInTheDocument()
  })

  it('says no asset matches when only the filters hide every asset', async () => {
    getAdminAssetsMock.mockResolvedValue([ASSETS[0], { ...ASSETS[1], brokerName: 'Clear' }])
    render(<AssetsPage />)
    await screen.findByRole('table', { name: 'Assets' })

    fireEvent.change(screen.getByRole('combobox', { name: 'Filter by broker' }), { target: { value: 'Clear' } })
    fireEvent.change(screen.getByRole('combobox', { name: 'Filter by class' }), { target: { value: 'RealEstate' } })

    expect(await screen.findByText('No assets match these filters.')).toBeInTheDocument()
    expect(screen.queryByText('No assets yet — create one to get started.')).not.toBeInTheDocument()
  })

  it('shows the empty state when there are no assets', async () => {
    getAdminAssetsMock.mockResolvedValue([])
    render(<AssetsPage />)

    expect(await screen.findByText('No assets yet — create one to get started.')).toBeInTheDocument()
  })

  it('shows an error state with retry on load failure', async () => {
    getAdminAssetsMock.mockRejectedValue(new Error('Network down'))
    render(<AssetsPage />)

    expect(await screen.findByRole('alert')).toHaveTextContent('Network down')
  })

  it("offers only the active broker's portfolios when a historic broker has the same name", async () => {
    getAdminPortfoliosMock.mockResolvedValue([
      ...PORTFOLIOS,
      { name: 'Shares', brokerName: 'XPI', brokerStatus: 'Historic', assetCount: 2, arcaBucket: null },
      { name: 'Default', brokerName: 'XPI', brokerStatus: 'Historic', assetCount: 1, arcaBucket: null },
    ])
    render(<AssetsPage />)
    await waitFor(() => expect(screen.getByText('BCIA11')).toBeInTheDocument())

    fireEvent.click(screen.getByRole('button', { name: 'New asset' }))

    await waitFor(() => expect(optionNames(screen.getByLabelText(/^Portfolio/))).toEqual(['Select a portfolio', 'Default']))
  })

  it('creates an asset through the New asset dialog', async () => {
    createAssetMock.mockResolvedValue({ ...ASSETS[0], name: 'NEWASSET', quantity: 0 })
    render(<AssetsPage />)
    await waitFor(() => expect(screen.getByText('BCIA11')).toBeInTheDocument())

    fireEvent.click(screen.getByRole('button', { name: 'New asset' }))
    fireEvent.change(screen.getByLabelText(/^Portfolio/), { target: { value: 'Default' } })
    fireEvent.change(screen.getByLabelText(/^Name/), { target: { value: 'NEWASSET' } })
    fireEvent.click(screen.getByRole('button', { name: 'Add asset' }))

    await waitFor(() =>
      expect(createAssetMock).toHaveBeenCalledWith(
        expect.objectContaining({ brokerName: 'XPI', portfolioName: 'Default', name: 'NEWASSET' }),
      ),
    )
    await waitFor(() => expect(screen.queryByRole('heading', { name: 'New asset' })).not.toBeInTheDocument())
  })

  it('shows a loading state before data arrives', () => {
    getAdminAssetsMock.mockReturnValue(never())
    render(<AssetsPage />)

    expect(screen.getByRole('status')).toHaveTextContent('Loading')
  })

  it('keeps the New asset dialog open with the duplicate under Name when the create is refused', async () => {
    createAssetMock.mockRejectedValue(duplicateNameRejection('Portfolio "Default" already has an asset named "NEWASSET".'))
    render(<AssetsPage />)
    await waitFor(() => expect(screen.getByText('BCIA11')).toBeInTheDocument())

    fireEvent.click(screen.getByRole('button', { name: 'New asset' }))
    fireEvent.change(screen.getByLabelText(/^Portfolio/), { target: { value: 'Default' } })
    fireEvent.change(screen.getByLabelText(/^Name/), { target: { value: 'NEWASSET' } })
    fireEvent.click(screen.getByRole('button', { name: 'Add asset' }))

    await expectDuplicateUnderName('Portfolio "Default" already has an asset named "NEWASSET".')
    expect(screen.getByRole('heading', { name: 'New asset' })).toBeInTheDocument()
  })

  it('edits an asset through its row action', async () => {
    updateAssetMock.mockResolvedValue({ ...ASSETS[0], name: 'BCIA11B' })
    render(<AssetsPage />)
    await waitFor(() => expect(screen.getByText('BCIA11')).toBeInTheDocument())

    fireEvent.click(screen.getByRole('button', { name: 'Edit BCIA11' }))
    expect(screen.getByRole('heading', { name: 'Edit asset' })).toBeInTheDocument()
    fireEvent.change(screen.getByLabelText(/^Name/), { target: { value: 'BCIA11B' } })
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() =>
      expect(updateAssetMock).toHaveBeenCalledWith('XPI', 'Default', 'BCIA11', expect.objectContaining({ name: 'BCIA11B' }), 'active'),
    )
  })

  it('sends a null class when editing with the class picker left at Unknown, so the backend re-derives it', async () => {
    // FR-072: correcting an unclassified holding's country/local type code must re-derive its
    // class server-side; sending 'Unknown' verbatim would leave it unclassified with no reason why.
    updateAssetMock.mockResolvedValue({ ...ASSETS[1], localTypeCode: 'FII' })
    render(<AssetsPage />)
    await waitFor(() => expect(screen.getByText('CLOSEDASSET')).toBeInTheDocument())

    fireEvent.click(screen.getByRole('button', { name: 'Edit CLOSEDASSET' }))
    fireEvent.change(screen.getByLabelText(/^Local type code/), { target: { value: 'FII' } })
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() =>
      expect(updateAssetMock).toHaveBeenCalledWith('XPI', 'Uncategorized', 'CLOSEDASSET', expect.objectContaining({ class: null }), 'historic'),
    )
  })

  it('sends ProviderValue when creating a Balance holding', async () => {
    createAssetMock.mockResolvedValue({ ...ASSETS[0], name: 'NEWASSET', quantity: 0 })
    render(<AssetsPage />)
    await waitFor(() => expect(screen.getByText('BCIA11')).toBeInTheDocument())

    fireEvent.click(screen.getByRole('button', { name: 'New asset' }))
    fireEvent.change(screen.getByLabelText(/^Portfolio/), { target: { value: 'Default' } })
    fireEvent.change(screen.getByLabelText(/^Name/), { target: { value: 'NEWASSET' } })
    fireEvent.click(screen.getByRole('radio', { name: 'Balance' }))
    fireEvent.click(screen.getByRole('button', { name: 'Add asset' }))

    await waitFor(() => expect(createAssetMock).toHaveBeenCalledWith(expect.objectContaining({ valuationMethod: 'ProviderValue' })))
  })

  it('sends null when the tracking mode is unchanged', async () => {
    updateAssetMock.mockResolvedValue(ASSETS[0])
    render(<AssetsPage />)
    await waitFor(() => expect(screen.getByText('BCIA11')).toBeInTheDocument())

    fireEvent.click(screen.getByRole('button', { name: 'Edit BCIA11' }))
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() =>
      expect(updateAssetMock).toHaveBeenCalledWith('XPI', 'Default', 'BCIA11', expect.objectContaining({ valuationMethod: null }), 'active'),
    )
  })

  it('sends Unspecified when switching a Balance holding to Quantity and price', async () => {
    const balance = { ...ASSETS[0], valuationMethod: 'ProviderValue' as const, isTrackedByBalance: true }
    getAdminAssetsMock.mockResolvedValue([balance, ASSETS[1]])
    updateAssetMock.mockResolvedValue(balance)
    render(<AssetsPage />)
    await waitFor(() => expect(screen.getByText('BCIA11')).toBeInTheDocument())

    fireEvent.click(screen.getByRole('button', { name: 'Edit BCIA11' }))
    fireEvent.click(screen.getByRole('radio', { name: 'Quantity and price' }))
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() =>
      expect(updateAssetMock).toHaveBeenCalledWith('XPI', 'Default', 'BCIA11', expect.objectContaining({ valuationMethod: 'Unspecified' }), 'active'),
    )
  })

  it('sends null for a cleared CNPJ', async () => {
    const stored = { ...ASSETS[0], country: 'BR' as const, class: 'Fund' as const, cnpj: '11222333000181' }
    getAdminAssetsMock.mockResolvedValue([stored, ASSETS[1]])
    updateAssetMock.mockResolvedValue(stored)
    render(<AssetsPage />)
    await waitFor(() => expect(screen.getByText('BCIA11')).toBeInTheDocument())

    fireEvent.click(screen.getByRole('button', { name: 'Edit BCIA11' }))
    fireEvent.change(screen.getByRole('textbox', { name: /^CNPJ/ }), { target: { value: '' } })
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() =>
      expect(updateAssetMock).toHaveBeenCalledWith('XPI', 'Default', 'BCIA11', expect.objectContaining({ cnpj: null }), 'active'),
    )
  })

  it('sends a masked CNPJ as digits when creating an asset', async () => {
    createAssetMock.mockResolvedValue({ ...ASSETS[0], name: 'NEWASSET', quantity: 0 })
    render(<AssetsPage />)
    await waitFor(() => expect(screen.getByText('BCIA11')).toBeInTheDocument())

    fireEvent.click(screen.getByRole('button', { name: 'New asset' }))
    fireEvent.change(screen.getByLabelText(/^Portfolio/), { target: { value: 'Default' } })
    fireEvent.change(screen.getByLabelText(/^Name/), { target: { value: 'NEWASSET' } })
    fireEvent.change(screen.getByRole('combobox', { name: 'Country' }), { target: { value: 'BR' } })
    fireEvent.change(screen.getByRole('textbox', { name: /^CNPJ/ }), { target: { value: '11.222.333/0001-81' } })
    fireEvent.click(screen.getByRole('button', { name: 'Add asset' }))

    await waitFor(() => expect(createAssetMock).toHaveBeenCalledWith(expect.objectContaining({ cnpj: '11222333000181' })))
  })

  it('sends the segment and pick source, and null for a pick source left as Not set', async () => {
    updateAssetMock.mockResolvedValue(ASSETS[0])
    render(<AssetsPage />)
    await waitFor(() => expect(screen.getByText('BCIA11')).toBeInTheDocument())

    fireEvent.click(screen.getByRole('button', { name: 'Edit BCIA11' }))
    fireEvent.change(screen.getByRole('combobox', { name: 'Segment' }), { target: { value: 'Logistics' } })
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() =>
      expect(updateAssetMock).toHaveBeenCalledWith(
        'XPI',
        'Default',
        'BCIA11',
        expect.objectContaining({ segment: 'Logistics', pickSource: null }),
        'active',
      ),
    )
  })

  it.each([
    ['a share holding with a position', {}, 'Still holds a position of 100.00000000. Close the position first.'],
    [
      'a balance holding with money invested and zero quantity',
      { isTrackedByBalance: true, quantity: 0 },
      'Still has money invested. Withdraw the remaining balance first.',
    ],
  ] as const)('blocks the delete of %s on the row and says why', async (_, overrides, reason) => {
    getAdminAssetsMock.mockResolvedValue([{ ...ASSETS[0], name: 'TARGET', ...overrides }])
    render(<AssetsPage />)
    await waitFor(() => expect(screen.getByText('TARGET')).toBeInTheDocument())

    const deleteButton = screen.getByRole('button', { name: 'Delete TARGET' })
    fireEvent.click(deleteButton)

    expect(deleteButton).toHaveAttribute('aria-disabled', 'true')
    expect(deleteButton).toHaveAccessibleDescription(reason)
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  })

  it('confirms the archive of a fully withdrawn balance holding', async () => {
    getAdminAssetsMock.mockResolvedValue([{ ...ASSETS[0], name: 'TARGET', isTrackedByBalance: true, quantity: 0, positionType: 'Flat' }])
    render(<AssetsPage />)
    await waitFor(() => expect(screen.getByText('TARGET')).toBeInTheDocument())

    fireEvent.click(screen.getByRole('button', { name: 'Delete TARGET' }))

    expect(screen.getByText('\u201cTARGET\u201d has no money invested and will be archived into historic investments.')).toBeInTheDocument()
    const confirmButtons = screen.getAllByRole('button', { name: 'Delete' })
    expect(confirmButtons[confirmButtons.length - 1]).toBeEnabled()
  })

  it('deletes (archives) an asset with zero quantity', async () => {
    archiveAssetMock.mockResolvedValue({} as never)
    render(<AssetsPage />)
    await waitFor(() => expect(screen.getByText('CLOSEDASSET')).toBeInTheDocument())

    fireEvent.click(screen.getByRole('button', { name: 'Delete CLOSEDASSET' }))

    expect(screen.getByText(/will be archived into historic investments/)).toBeInTheDocument()
    const confirmButtons = screen.getAllByRole('button', { name: 'Delete' })
    fireEvent.click(confirmButtons[confirmButtons.length - 1])

    await waitFor(() =>
      expect(archiveAssetMock).toHaveBeenCalledWith({
        brokerName: 'XPI',
        sourcePortfolioName: 'Uncategorized',
        assetName: 'CLOSEDASSET',
        destinationPortfolioName: 'Uncategorized',
      }),
    )
  })
})
