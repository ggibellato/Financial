import { renderAsViewer } from '../../test/renderAsViewer'
import { MemoryRouter } from 'react-router-dom'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { FinancialApiClient } from '../../api/financialApiClient'
import { assetComparisonLine, assetFigure, assetRecordComparison } from '../../test/assetRecord'
import { render, screen, waitFor, within } from '../../test/renderWithFluent'
import AssetRecordsTab from '../AssetRecordsTab'

const { getAssetRecordComparisonMock } = vi.hoisted(() => ({
  getAssetRecordComparisonMock: vi.fn<FinancialApiClient['getAssetRecordComparison']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: { getAssetRecordComparison: getAssetRecordComparisonMock } as Partial<FinancialApiClient>,
}))

const NOTHING = assetFigure(null)
const SECTIONS = ['Brazil (BRL)', 'United Kingdom (GBP)', 'Life insurance']

const COMPARISON = assetRecordComparison({
  records: [
    { id: 'r3', date: '2027-01-01' },
    { id: 'r2', date: '2026-07-01' },
    { id: 'r1', date: '2026-01-01' },
  ],
  lines: [
    assetComparisonLine({ assetLineId: 'flat', name: 'Flat', section: 'Brazil', currency: 'BRL', isActive: false, figures: [assetFigure(0, -100), assetFigure(1000), NOTHING] }),
    assetComparisonLine({ assetLineId: 'chip', name: 'Chip', note: 'Two ISA accounts', figures: [assetFigure(1234.5, 12.3), assetFigure(1099.29, -5), assetFigure(1157.15)] }),
    assetComparisonLine({ assetLineId: 'barclays', name: 'Barclays', figures: [NOTHING, NOTHING, NOTHING] }),
    assetComparisonLine({ assetLineId: 'cover', name: 'Cover', section: 'LifeInsurance', figures: [assetFigure(328000), NOTHING, NOTHING] }),
  ],
  totals: [
    { section: 'Brazil', currency: 'BRL', figures: [assetFigure(0, -100), assetFigure(1000), NOTHING] },
    { section: 'UnitedKingdom', currency: 'GBP', figures: [assetFigure(1234.5, 12.3), assetFigure(1099.29, -5), assetFigure(1157.15)] },
  ],
})

function renderTab() {
  return render(<AssetRecordsTab year={2027} />, { wrapper: MemoryRouter })
}

async function renderLoadedTab(comparison = COMPARISON) {
  getAssetRecordComparisonMock.mockResolvedValue(comparison)
  renderTab()
  await screen.findAllByRole('table')
}

const rowOf = (name: string | RegExp) => screen.getByText(name).closest('tr')!
const cellsOf = (row: HTMLElement) => within(row).getAllByRole('cell')
const tableOf = (section: string) => screen.getByRole('table', { name: section })
const namesIn = (section: string) =>
  within(tableOf(section))
    .getAllByRole('row')
    .slice(1)
    .map((row) => cellsOf(row)[0].textContent?.replace(/^(Line|Total):/, ''))

describe('AssetRecordsTab', () => {
  beforeEach(() => {
    getAssetRecordComparisonMock.mockReset()
  })

  it('puts one date per record, newest first, over its amount and its change, and over the amount alone for the oldest', async () => {
    await renderLoadedTab()

    for (const section of SECTIONS) {
      const headers = within(tableOf(section)).getAllByRole<HTMLTableCellElement>('columnheader')
      expect(headers.map((header) => [header.textContent, header.colSpan])).toEqual([
        ['Line', 1],
        ['1 Jan 2027, amount and change', 2],
        ['1 Jul 2026, amount and change', 2],
        ['1 Jan 2026', 1],
        ['Note', 1],
      ])
      expect(within(headers[0]).getByText('Line')).toHaveStyle({ position: 'absolute', width: '1px' })
    }
  })

  it('shows only the value of the only record', async () => {
    await renderLoadedTab(
      assetRecordComparison({
        records: [{ id: 'r1', date: '2026-01-01' }],
        lines: [assetComparisonLine({ assetLineId: 'chip', name: 'Chip', figures: [assetFigure(1)] })],
      }),
    )

    expect(screen.queryByText(/^Change/)).not.toBeInTheDocument()
    expect(cellsOf(rowOf('Chip'))).toHaveLength(2)
  })

  it('shows each section as a titled table of its own, with its lines in order and a total only for the totalled ones', async () => {
    await renderLoadedTab()

    expect(screen.getAllByRole('heading', { level: 2 }).map((title) => title.textContent)).toEqual(SECTIONS)
    expect(namesIn('Brazil (BRL)')).toEqual(['Flat (inactive)', 'Total Brazil'])
    expect(namesIn('United Kingdom (GBP)')).toEqual(['Chip', 'Barclays', 'Total United Kingdom'])
    expect(namesIn('Life insurance')).toEqual(['Cover (GBP)'])
  })

  it('keeps the currency and the inactive mark out of the text that is cut short', async () => {
    const name = 'Seguro de vida'
    await renderLoadedTab(
      assetRecordComparison({
        records: [{ id: 'r1', date: '2026-01-01' }],
        lines: [
          assetComparisonLine({ assetLineId: 'seguro', name, section: 'LifeInsurance', currency: 'BRL', isActive: false, figures: [assetFigure(1)] }),
        ],
      }),
    )

    const cutText = screen.getByText(name)
    expect(cutText).toHaveClass('truncated-text')
    expect(cutText.nextElementSibling).toHaveTextContent('(BRL) (inactive)')
  })

  it('leaves out a section without lines', async () => {
    await renderLoadedTab(assetRecordComparison({ ...COMPARISON, lines: COMPARISON.lines.filter((line) => line.section !== 'Brazil') }))

    expect(screen.queryByText('Brazil (BRL)')).not.toBeInTheDocument()
    expect(screen.queryByText('Total Brazil')).not.toBeInTheDocument()
  })

  it('shows the amount and the change of a line and of a total under their record, right-aligned', async () => {
    await renderLoadedTab()

    const expected = ['1 Jan 2027:1,234.50', 'Change, 1 Jan 2027:12.3%', '1 Jul 2026:1,099.29', 'Change, 1 Jul 2026:-5.0%', '1 Jan 2026:1,157.15']
    const chipFigures = cellsOf(rowOf('Chip')).slice(1, -1)
    const totalFigures = cellsOf(rowOf('Total United Kingdom')).slice(1, -1)
    expect(chipFigures.map((cell) => cell.textContent)).toEqual(expected)
    expect(totalFigures.map((cell) => cell.textContent)).toEqual(expected)
    for (const cell of [...chipFigures, ...totalFigures]) {
      expect(cell).toHaveClass('data-table__col--numeric')
    }
  })

  it('shows zero as an amount and a missing one as a named dash', async () => {
    await renderLoadedTab()

    const flat = cellsOf(rowOf('Flat'))
    const total = cellsOf(rowOf('Total Brazil'))
    expect(flat[1]).toHaveTextContent('0.00')
    expect(flat[2]).toHaveTextContent('-100.0%')
    expect(within(flat[5]).getByRole('img', { name: 'No value' })).toHaveTextContent('—')
    expect(within(total[5]).getByRole('img', { name: 'No values' })).toHaveTextContent('—')
  })

  it('leaves a change of 0.0% and one that is not available empty, and says which it is to a screen reader', async () => {
    await renderLoadedTab(
      assetRecordComparison({
        records: [
          { id: 'r2', date: '2026-07-01' },
          { id: 'r1', date: '2026-01-01' },
        ],
        lines: [
          assetComparisonLine({ assetLineId: 'same', name: 'Same', figures: [assetFigure(100, 0), assetFigure(100)] }),
          assetComparisonLine({ assetLineId: 'fell', name: 'Fell slightly', figures: [assetFigure(99.99, -0.01), assetFigure(100)] }),
          assetComparisonLine({ assetLineId: 'new', name: 'New', figures: [assetFigure(100), NOTHING] }),
        ],
      }),
    )

    expect(within(cellsOf(rowOf('Same'))[2]).getByText('No change')).toBeInTheDocument()
    expect(within(cellsOf(rowOf('Fell slightly'))[2]).getByText('No change')).toBeInTheDocument()
    expect(within(cellsOf(rowOf('New'))[2]).getByText('Change not available')).toBeInTheDocument()
    expect(screen.queryByText(/0\.0%/)).not.toBeInTheDocument()
  })

  it("shows a line's note in the last column", async () => {
    await renderLoadedTab()

    expect(cellsOf(rowOf('Chip')).at(-1)).toHaveTextContent('Note:Two ISA accounts')
  })

  it.each([
    ['Crypto', '62px'],
    ['a', '60px'],
    ['a'.repeat(500), '3520px'],
  ])('makes the note column wide enough for the longest note', async (note, width) => {
    await renderLoadedTab(assetRecordComparison({ ...COMPARISON, lines: COMPARISON.lines.map((line) => ({ ...line, note })) }))

    expect(screen.getByRole('region').querySelector<HTMLElement>('.asset-records-tab__sections')?.style.getPropertyValue('--note-width')).toBe(width)
  })

  it('has no note column when no line has a note', async () => {
    await renderLoadedTab(assetRecordComparison({ ...COMPARISON, lines: COMPARISON.lines.map((line) => ({ ...line, note: null })) }))

    expect(screen.queryByRole('columnheader', { name: 'Note' })).not.toBeInTheDocument()
    expect(cellsOf(rowOf('Chip'))).toHaveLength(6)
  })

  it('can take the focus, so the arrow keys scroll it', async () => {
    await renderLoadedTab()

    expect(screen.getByRole('region', { name: 'Records of assets and insurance' })).toHaveAttribute('tabindex', '0')
  })

  it('shows that it is loading', () => {
    getAssetRecordComparisonMock.mockReturnValue(new Promise(() => undefined))
    renderTab()

    expect(screen.getByRole('status')).toHaveTextContent('Loading…')
  })

  it('shows a load error and loads again on Try again', async () => {
    const user = userEvent.setup()
    getAssetRecordComparisonMock.mockRejectedValueOnce(new Error('Records down')).mockResolvedValue(COMPARISON)
    renderTab()
    expect(await screen.findByText('Records down')).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Try again' }))

    await waitFor(() => expect(screen.getByText('Chip')).toBeInTheDocument())
  })

  it('links to the page that adds records when there are none at all', async () => {
    getAssetRecordComparisonMock.mockResolvedValue(assetRecordComparison())
    renderTab()

    expect(await screen.findByText(/No records yet\./)).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Assets and insurance' })).toHaveAttribute('href', '/cashflow/assets-and-insurance')
  })

  it('says so when every record is later than the year', async () => {
    getAssetRecordComparisonMock.mockResolvedValue(assetRecordComparison({ hasLaterRecords: true }))
    renderTab()

    expect(await screen.findByText('There are no records up to this year.')).toBeInTheDocument()
    expect(screen.queryByText(/No records yet/)).not.toBeInTheDocument()
  })
})

describe('AssetRecordsTab as a viewer', () => {
  it('[AC P79-F03-read-only-screens-02] does not invite to add the first record', async () => {
    getAssetRecordComparisonMock.mockResolvedValue(assetRecordComparison({ records: [], lines: [], totals: [] }))

    renderAsViewer(<AssetRecordsTab year={2027} />, { wrapper: MemoryRouter })

    expect(await screen.findByText('No records yet.')).toBeInTheDocument()
    expect(screen.queryByRole('link')).not.toBeInTheDocument()
  })
})
