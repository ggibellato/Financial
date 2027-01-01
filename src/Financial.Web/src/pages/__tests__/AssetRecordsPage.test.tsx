import { createMemoryRouter, RouterProvider } from 'react-router-dom'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { act, fireEvent, render, screen, waitFor, within } from '../../test/renderWithFluent'
import type { FinancialApiClient } from '../../api/financialApiClient'
import { assetRecord, CHIP_LINE, chipSuggestion, COVER_LINE, JANUARY_RECORD, JULY_RECORD, NEW_ASSET_RECORD, RECORD_SUMMARIES, STARTED_ASSET_RECORD } from '../../test/assetRecord'
import { never } from '../../test-utils/deferred'
import { getErrorAlert } from '../../test-utils/errorAlert'
import { findDialog } from '../../test-utils/findDialog'
import { pinDate } from '../../test-utils/pinDate'
import AssetRecordsPage from '../AssetRecordsPage'

const { getAssetRecordsMock, getNewAssetRecordMock, getAssetRecordMock, getAssetSuggestionsMock, createAssetRecordMock, updateAssetRecordMock, deleteAssetRecordMock } =
  vi.hoisted(() => ({
    getAssetRecordsMock: vi.fn<FinancialApiClient['getAssetRecords']>(),
    getNewAssetRecordMock: vi.fn<FinancialApiClient['getNewAssetRecord']>(),
    getAssetRecordMock: vi.fn<FinancialApiClient['getAssetRecord']>(),
    getAssetSuggestionsMock: vi.fn<FinancialApiClient['getAssetSuggestions']>(),
    createAssetRecordMock: vi.fn<FinancialApiClient['createAssetRecord']>(),
    updateAssetRecordMock: vi.fn<FinancialApiClient['updateAssetRecord']>(),
    deleteAssetRecordMock: vi.fn<FinancialApiClient['deleteAssetRecord']>(),
  }))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: {
    getAssetRecords: getAssetRecordsMock,
    getNewAssetRecord: getNewAssetRecordMock,
    getAssetRecord: getAssetRecordMock,
    getAssetSuggestions: getAssetSuggestionsMock,
    createAssetRecord: createAssetRecordMock,
    updateAssetRecord: updateAssetRecordMock,
    deleteAssetRecord: deleteAssetRecordMock,
  } as Partial<FinancialApiClient>,
}))

function mockSavedRecords() {
  vi.resetAllMocks()
  getAssetRecordsMock.mockResolvedValue(RECORD_SUMMARIES)
  getNewAssetRecordMock.mockResolvedValue(NEW_ASSET_RECORD)
  getAssetRecordMock.mockImplementation((id) => Promise.resolve(id === 'r2' ? JANUARY_RECORD : JULY_RECORD))
  deleteAssetRecordMock.mockResolvedValue(undefined)
  getAssetSuggestionsMock.mockResolvedValue({ suggestions: [], notSuggested: [] })
}

const COVER_SUGGESTION = { assetLineId: 'l2', suggestedValue: 50, sourceDescription: 'Rainy day balance on 1 Jan 2027' }

function renderPage() {
  const router = createMemoryRouter([
    { path: '/', element: <AssetRecordsPage /> },
    { path: '/other', element: <p>Other page</p> },
  ])
  render(<RouterProvider router={router} />)
  return router
}

const chip = () => screen.findByRole('textbox', { name: 'Chip (GBP)', hidden: true })
const typeInChip = async (value: string) => fireEvent.change(await chip(), { target: { value } })
const click = (name: string) => fireEvent.click(screen.getByRole('button', { name, hidden: true }))
const updateJanuary = async () => {
  click('Save')
  fireEvent.click(within(await findDialog(UPDATE_JANUARY)).getByRole('button', { name: 'Update 1 Jan 2027', hidden: true }))
}
const picker = () => screen.getByLabelText<HTMLSelectElement>('Record')
const cover = () => screen.getByRole('textbox', { name: 'Cover (GBP)' })
const CHIP_SUGGESTED = /Chase balance on 1 Jan 2027/
const UPDATE_JANUARY = 'Update the record for 1 Jan 2027?'
const DISCARD = 'Discard unsaved changes?'

describe('AssetRecordsPage', () => {
  beforeEach(mockSavedRecords)
  afterEach(() => vi.useRealTimers())

  it('opens the newest record and lists every date, newest first', async () => {
    renderPage()

    expect(await screen.findByRole('form', { name: 'Record for 1 Jan 2027' })).toBeInTheDocument()
    expect(Array.from(picker().options).map((option) => option.textContent)).toEqual(['1 Jan 2027', '1 Jul 2026'])
  })

  it('[AC P78-F04-suggested-values-from-cashflow-accounts-03] fills an input with Use and saves it only on Save', async () => {
    getAssetSuggestionsMock.mockResolvedValue({ suggestions: [chipSuggestion(1234.5)], notSuggested: [] })
    updateAssetRecordMock.mockResolvedValue({ ...JANUARY_RECORD, lines: [{ ...CHIP_LINE, value: 1234.5 }, COVER_LINE] })
    renderPage()

    await screen.findByText(CHIP_SUGGESTED)
    click('Use the suggestion for Chip')

    expect(await chip()).toHaveValue('1,234.50')
    expect(await chip()).toHaveFocus()
    expect(screen.queryByRole('button', { name: 'Use the suggestion for Chip' })).not.toBeInTheDocument()
    expect(updateAssetRecordMock).not.toHaveBeenCalled()
    await updateJanuary()
    await waitFor(() =>
      expect(updateAssetRecordMock).toHaveBeenCalledWith('r2', { date: '2027-01-01', values: [{ assetLineId: 'l1', value: 1234.5 }] }),
    )
  })

  it('[AC P78-F04-suggested-values-from-cashflow-accounts-03] fills only the empty lines with Use all suggestions', async () => {
    getAssetSuggestionsMock.mockResolvedValue({ suggestions: [chipSuggestion(1234.5), COVER_SUGGESTION], notSuggested: [] })
    renderPage()

    await screen.findByText(CHIP_SUGGESTED)
    click('Use all suggestions')

    expect(await chip()).toHaveValue('200.00')
    expect(cover()).toHaveValue('50.00')
    expect(cover()).toHaveFocus()
    expect(screen.getByRole('button', { name: 'Use the suggestion for Chip' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Use all suggestions' })).not.toBeInTheDocument()
    expect(updateAssetRecordMock).not.toHaveBeenCalled()
  })

  it('[AC P78-CF-cross-feature-03] suggests for the date in the form', async () => {
    getAssetSuggestionsMock.mockImplementation((date) =>
      Promise.resolve(
        date === '2027-01-01'
          ? { suggestions: [chipSuggestion(300)], notSuggested: [] }
          : { suggestions: [], notSuggested: [{ assetLineId: 'l1', reason: "Chase's balance starts on 5 Nov 2026." }] },
      ),
    )
    renderPage()
    await screen.findByText(CHIP_SUGGESTED)
    expect(await chip()).toHaveAccessibleDescription('Suggested: £300.00 — Chase balance on 1 Jan 2027')

    fireEvent.change(screen.getByLabelText(/^Date/), { target: { value: '2025-01-01' } })

    expect(await screen.findByText("No suggestion: Chase's balance starts on 5 Nov 2026.")).toBeInTheDocument()
    expect(screen.queryByText(/^Suggested:/)).not.toBeInTheDocument()
  })

  it('[AC P78-CF-cross-feature-04] suggests a broker\'s value for the date in the form, with the same Use button', async () => {
    getAssetSuggestionsMock.mockImplementation((date) =>
      Promise.resolve(
        date === '2027-01-01'
          ? { suggestions: [{ assetLineId: 'l1', suggestedValue: 300, sourceDescription: 'FreeTrade holdings on 1 Jan 2027' }], notSuggested: [] }
          : { suggestions: [], notSuggested: [{ assetLineId: 'l1', reason: 'FreeTrade no longer exists.' }] },
      ),
    )
    renderPage()
    await screen.findByText(/FreeTrade holdings on 1 Jan 2027/)
    expect(await chip()).toHaveAccessibleDescription('Suggested: £300.00 — FreeTrade holdings on 1 Jan 2027')
    click('Use the suggestion for Chip')
    expect(await chip()).toHaveValue('300.00')

    fireEvent.change(screen.getByLabelText(/^Date/), { target: { value: '2025-01-01' } })

    expect(await screen.findByText('No suggestion: FreeTrade no longer exists.')).toBeInTheDocument()
  })

  it('[AC P78-F04-suggested-values-from-cashflow-accounts-06] [AC P78-F05-suggested-values-from-investment-brokers-04] still saves typed values when the suggestions fail', async () => {
    getAssetSuggestionsMock.mockRejectedValue(new Error('Down.'))
    updateAssetRecordMock.mockResolvedValue(JANUARY_RECORD)
    renderPage()
    expect(await screen.findByText("Suggestions couldn't be loaded.")).toBeInTheDocument()

    await typeInChip('7')
    await updateJanuary()

    await waitFor(() =>
      expect(updateAssetRecordMock).toHaveBeenCalledWith('r2', { date: '2027-01-01', values: [{ assetLineId: 'l1', value: 7 }] }),
    )
  })

  it('switches to the record picked', async () => {
    renderPage()
    await chip()

    fireEvent.change(picker(), { target: { value: 'r1' } })

    expect(await screen.findByRole('form', { name: 'Record for 1 Jul 2026' })).toBeInTheDocument()
    expect(await chip()).toHaveValue('100.00')
  })

  it('[AC P78-F02-asset-records-01] adds a record with the values typed and keeps it open', async () => {
    createAssetRecordMock.mockResolvedValue(assetRecord({ id: 'r3', date: '2025-07-01', lines: [{ ...CHIP_LINE, value: 0 }, COVER_LINE] }))
    renderPage()
    await chip()

    click('New record')
    await screen.findByRole('form', { name: 'New record' })
    fireEvent.change(screen.getByLabelText(/^Date/), { target: { value: '2025-07-01' } })
    await typeInChip('0')
    click('Add record')

    expect(await screen.findByRole('form', { name: 'Record for 1 Jul 2025' })).toBeInTheDocument()
    expect(createAssetRecordMock).toHaveBeenCalledWith({ date: '2025-07-01', values: [{ assetLineId: 'l1', value: 0 }] })
    expect(picker()).toHaveValue('r3')
    expect(await chip()).toHaveValue('0')
  })

  it('[AC P78-F02-asset-records-12] starts a new record with the values of the newest one, which Use all suggestions replaces', async () => {
    getNewAssetRecordMock.mockResolvedValue(STARTED_ASSET_RECORD)
    renderPage()
    await chip()

    click('New record')
    await screen.findByRole('form', { name: 'New record' })
    expect(await chip()).toHaveValue('200.00')
    expect(screen.getByText('Starts with the values of 1 Jan 2027. Change what is different.')).toBeInTheDocument()

    getAssetSuggestionsMock.mockResolvedValue({ suggestions: [chipSuggestion(1234.5)], notSuggested: [] })
    fireEvent.change(screen.getByLabelText(/^Date/), { target: { value: '2027-07-01' } })
    await screen.findByText(CHIP_SUGGESTED)
    click('Use all suggestions')

    expect(await chip()).toHaveValue('1,234.50')
    expect(createAssetRecordMock).not.toHaveBeenCalled()
  })

  it('[AC P78-F02-asset-records-13] can add the changes to a record as a new one, for today when its date is unchanged', async () => {
    pinDate('2027-02-03T12:00:00Z')
    createAssetRecordMock.mockResolvedValue(assetRecord({ id: 'r3', date: '2027-02-03', lines: [{ ...CHIP_LINE, value: 999 }, COVER_LINE] }))
    renderPage()
    await typeInChip('999')

    click('Save')
    const dialog = await findDialog(UPDATE_JANUARY)
    expect(dialog).toHaveTextContent('Updating replaces the values saved for 1 Jan 2027. To keep them, add these values as a new record for 3 Feb 2027.')
    fireEvent.click(within(dialog).getByRole('button', { name: 'Add as new record', hidden: true }))

    expect(await screen.findByRole('form', { name: 'Record for 3 Feb 2027', hidden: true })).toBeInTheDocument()
    expect(createAssetRecordMock).toHaveBeenCalledWith({ date: '2027-02-03', values: [{ assetLineId: 'l1', value: 999 }] })
    expect(updateAssetRecordMock).not.toHaveBeenCalled()
  })

  it('[AC P78-F02-asset-records-13] keeps what was typed when the update is cancelled', async () => {
    renderPage()
    await typeInChip('999')

    click('Save')
    fireEvent.click(within(await findDialog(UPDATE_JANUARY)).getByRole('button', { name: 'Cancel', hidden: true }))

    await waitFor(() => expect(screen.queryByText(UPDATE_JANUARY)).not.toBeInTheDocument())
    expect(await chip()).toHaveValue('999')
    expect(updateAssetRecordMock).not.toHaveBeenCalled()
  })

  it('[AC P78-F02-asset-records-02] refuses a date that has a record, next to the date', async () => {
    renderPage()
    await chip()

    fireEvent.change(screen.getByLabelText(/^Date/), { target: { value: '2026-07-01' } })
    click('Save')

    expect(screen.getByLabelText(/^Date/)).toHaveAccessibleDescription('There is already a record for 1 Jul 2026. Open it or choose another date.')
    expect(updateAssetRecordMock).not.toHaveBeenCalled()
  })

  it('[AC P78-F02-asset-records-03] refuses a record without values', async () => {
    renderPage()

    await typeInChip('')
    click('Save')

    expect(getErrorAlert()).toHaveTextContent('Enter at least one value.')
    expect(updateAssetRecordMock).not.toHaveBeenCalled()
  })

  it('[AC P78-F02-asset-records-07] saves a change, and deletes after a confirmation that names the date', async () => {
    updateAssetRecordMock.mockResolvedValue({ ...JANUARY_RECORD, lines: [{ ...CHIP_LINE, value: 5 }, COVER_LINE] })
    renderPage()
    await typeInChip('5')
    await updateJanuary()
    await waitFor(() => expect(updateAssetRecordMock).toHaveBeenCalledWith('r2', { date: '2027-01-01', values: [{ assetLineId: 'l1', value: 5 }] }))

    click('Delete record')
    const dialog = await findDialog('Delete record')
    expect(dialog).toHaveTextContent('The record for 1 Jan 2027 will be permanently removed.')
    expect(deleteAssetRecordMock).not.toHaveBeenCalled()
    fireEvent.click(within(dialog).getByRole('button', { name: 'Delete', hidden: true }))

    expect(await screen.findByRole('form', { name: 'Record for 1 Jul 2026', hidden: true })).toBeInTheDocument()
    expect(deleteAssetRecordMock).toHaveBeenCalledWith('r2')
  })

  it('[AC P78-F02-asset-records-09] asks before leaving the page, and keeps what was typed on Keep editing', async () => {
    const router = renderPage()
    await typeInChip('999')

    await act(() => router.navigate('/other'))
    await findDialog(DISCARD)
    click('Keep editing')
    await waitFor(() => expect(screen.queryByText(DISCARD)).not.toBeInTheDocument())
    expect(await chip()).toHaveValue('999')

    await act(() => router.navigate('/other'))
    await findDialog(DISCARD)
    click('Discard')
    expect(await screen.findByText('Other page')).toBeInTheDocument()
  })

  it.each([
    ['another record', () => fireEvent.change(picker(), { target: { value: 'r1' } }), 'Record for 1 Jul 2026', '100.00'],
    ['New record', () => click('New record'), 'New record', ''],
    ['Cancel', () => click('Cancel'), 'Record for 1 Jan 2027', '200.00'],
  ])('asks before %s drops what was typed', async (_, action, title, value) => {
    renderPage()
    await typeInChip('999')

    action()
    await findDialog(DISCARD)
    expect(await chip()).toHaveValue('999')
    click('Discard')

    expect(await screen.findByRole('form', { name: title, hidden: true })).toBeInTheDocument()
    expect(await chip()).toHaveValue(value)
  })

  it('puts the focus back in the field on Keep editing, when the link that was used is gone', async () => {
    const router = renderPage()
    const field = await chip()
    field.focus()
    await typeInChip('999')
    field.blur()

    await act(() => router.navigate('/other'))
    await findDialog(DISCARD)
    click('Keep editing')

    await waitFor(() => expect(field).toHaveFocus())
  })

  it('moves the focus to the picker when a new record is cancelled or a record deleted', async () => {
    renderPage()
    await chip()
    click('New record')
    await screen.findByRole('form', { name: 'New record' })
    screen.getByRole('button', { name: 'Cancel' }).focus()
    click('Cancel')
    await screen.findByRole('form', { name: 'Record for 1 Jan 2027' })
    await waitFor(() => expect(picker()).toHaveFocus())

    screen.getByRole('button', { name: 'Delete record' }).focus()
    click('Delete record')
    fireEvent.click(within(await findDialog('Delete record')).getByRole('button', { name: 'Delete', hidden: true }))
    await screen.findByRole('form', { name: 'Record for 1 Jul 2026', hidden: true })
    await waitFor(() => expect(picker()).toHaveFocus())
  })

  it('moves the focus to New record when no record is left', async () => {
    getAssetRecordsMock.mockResolvedValue([])
    renderPage()
    await screen.findByText('No records yet.')
    click('New record')
    await screen.findByRole('form', { name: 'New record' })
    screen.getByRole('button', { name: 'Cancel' }).focus()

    click('Cancel')

    await screen.findByText('No records yet.')
    await waitFor(() => expect(screen.getByRole('button', { name: 'New record' })).toHaveFocus())
  })

  it('shows a refused save and keeps every value', async () => {
    updateAssetRecordMock.mockRejectedValue(new Error('This line is inactive and has no value in this record.'))
    renderPage()
    await typeInChip('999')

    await updateJanuary()

    await waitFor(() => expect(getErrorAlert()).toHaveTextContent('This line is inactive and has no value in this record.'))
    expect(await chip()).toHaveValue('999')
  })

  it('shows a refused delete in its dialog', async () => {
    deleteAssetRecordMock.mockRejectedValue('unknown')
    renderPage()
    await chip()

    click('Delete record')
    fireEvent.click(within(await findDialog('Delete record')).getByRole('button', { name: 'Delete', hidden: true }))

    await waitFor(() => expect(getErrorAlert({ hidden: true })).toHaveTextContent('The record could not be deleted. Try again.'))
  })

  it('blocks the picker and New record while saving', async () => {
    updateAssetRecordMock.mockReturnValue(never())
    renderPage()
    await typeInChip('5')

    await updateJanuary()

    expect(picker()).toBeDisabled()
    expect(screen.getByRole('button', { name: 'New record' })).toBeDisabled()
  })

  it('shows the loading state, then a load error with Try again', async () => {
    getAssetRecordsMock.mockRejectedValueOnce(new Error('Network down'))
    renderPage()
    expect(screen.getByText(/Loading/)).toBeInTheDocument()
    expect(await screen.findByRole('alert')).toHaveTextContent('Network down')
    expect(screen.getByRole('button', { name: 'New record' })).toBeDisabled()

    click('Try again')

    expect(await chip()).toBeInTheDocument()
  })

  it('shows the empty state with New record and no picker', async () => {
    getAssetRecordsMock.mockResolvedValue([])
    renderPage()

    expect(await screen.findByText('No records yet.')).toBeInTheDocument()
    expect(screen.queryByLabelText('Record')).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'New record' })).toBeEnabled()
  })

  it('points to Asset lines when no line is active', async () => {
    getAssetRecordsMock.mockResolvedValue([])
    getNewAssetRecordMock.mockResolvedValue(assetRecord({ id: null, date: null }))
    renderPage()
    await screen.findByText('No records yet.')

    click('New record')

    expect(await screen.findByText(/There are no active lines/)).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Asset lines' })).toHaveAttribute('href', '/admin/cashflow/asset-lines')
  })
})
