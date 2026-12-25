import { beforeEach, describe, expect, it, vi } from 'vitest'
import { fireEvent, render, screen, waitFor } from '../../test/renderWithFluent'
import TitheSettingsPage, { IGNORED_THROUGH_HINT, SAVED_MESSAGE } from '../TitheSettingsPage'
import type { FinancialApiClient } from '../../api/financialApiClient'
import { deferred } from '../../test-utils/deferred'
import { WithAppToaster } from '../../test/withAppToaster'

const { getTitheSettingsMock, updateTitheSettingsMock } = vi.hoisted(() => ({
  getTitheSettingsMock: vi.fn<FinancialApiClient['getTitheSettings']>(),
  updateTitheSettingsMock: vi.fn<FinancialApiClient['updateTitheSettings']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: {
    getTitheSettings: getTitheSettingsMock,
    updateTitheSettings: updateTitheSettingsMock,
  } as Partial<FinancialApiClient>,
}))

const AC = 'P77-F03-ignore-investment-income-through-a-month'

function renderPage() {
  return render(<TitheSettingsPage />, { wrapper: WithAppToaster })
}

function monthField() {
  return screen.findByLabelText(/^Ignore investment income through/)
}

describe('TitheSettingsPage', () => {
  beforeEach(() => {
    getTitheSettingsMock.mockReset().mockResolvedValue({ investmentIncomeIgnoredThrough: null })
    updateTitheSettingsMock.mockReset()
  })

  it('shows a loading state before the settings arrive', () => {
    renderPage()

    expect(screen.getByText('Loading the tithe settings…')).toBeInTheDocument()
  })

  it('shows the load error with Try again', async () => {
    getTitheSettingsMock.mockRejectedValueOnce(new Error('Network down'))
    renderPage()

    fireEvent.click(await screen.findByRole('button', { name: 'Try again' }))

    expect(await monthField()).toHaveValue('')
  })

  it(`[AC ${AC}-03] shows the stored month with its legacy help text and Save disabled until it changes`, async () => {
    getTitheSettingsMock.mockResolvedValue({ investmentIncomeIgnoredThrough: '2026-12-01' })
    renderPage()

    const field = await monthField()
    expect(field).toHaveValue('2026-12')
    expect(field).toHaveAccessibleDescription(IGNORED_THROUGH_HINT)
    expect(screen.getByText(/legacy setting/)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Save' })).toBeDisabled()
  })

  it(`[AC ${AC}-03] saves a month as its first day, confirms it and keeps focus on the field`, async () => {
    updateTitheSettingsMock.mockResolvedValue({ investmentIncomeIgnoredThrough: '2026-12-01' })
    renderPage()

    const field = await monthField()
    fireEvent.change(field, { target: { value: '2026-12' } })
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByText(SAVED_MESSAGE)).toBeInTheDocument()
    expect(updateTitheSettingsMock).toHaveBeenCalledWith({ investmentIncomeIgnoredThrough: '2026-12-01' })
    expect(screen.getByRole('button', { name: 'Save' })).toBeDisabled()
    expect(field).toHaveFocus()
  })

  it('cancel puts the stored month back', async () => {
    getTitheSettingsMock.mockResolvedValue({ investmentIncomeIgnoredThrough: '2026-12-01' })
    renderPage()

    fireEvent.change(await monthField(), { target: { value: '2025-03' } })
    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }))

    expect(await monthField()).toHaveValue('2026-12')
    expect(screen.getByRole('button', { name: 'Save' })).toBeDisabled()
  })

  it(`[AC ${AC}-03] saves an emptied field as no month`, async () => {
    getTitheSettingsMock.mockResolvedValue({ investmentIncomeIgnoredThrough: '2026-12-01' })
    updateTitheSettingsMock.mockResolvedValue({ investmentIncomeIgnoredThrough: null })
    renderPage()

    fireEvent.change(await monthField(), { target: { value: '' } })
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(updateTitheSettingsMock).toHaveBeenCalledWith({ investmentIncomeIgnoredThrough: null }))
  })

  it('shows progress on the Save button and blocks a second save', async () => {
    const pending = deferred<{ investmentIncomeIgnoredThrough: string | null }>()
    updateTitheSettingsMock.mockReturnValue(pending.promise)
    renderPage()

    fireEvent.change(await monthField(), { target: { value: '2026-12' } })
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    const saving = await screen.findByRole('button', { name: 'Saving…' })
    expect(saving).toHaveAttribute('aria-disabled', 'true')
    fireEvent.click(saving)
    expect(updateTitheSettingsMock).toHaveBeenCalledOnce()
    pending.resolve({ investmentIncomeIgnoredThrough: '2026-12-01' })
    expect(await screen.findByRole('button', { name: 'Save' })).toBeInTheDocument()
  })

  it('keeps the typed month and shows the error when saving fails', async () => {
    updateTitheSettingsMock.mockRejectedValue(new Error('Disk full'))
    renderPage()

    fireEvent.change(await monthField(), { target: { value: '2026-12' } })
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByText('Disk full')).toBeInTheDocument()
    await waitFor(() => expect(screen.getByRole('group', { name: 'Disk full' })).toHaveFocus())
    expect(await monthField()).toHaveValue('2026-12')
    expect(screen.getByRole('button', { name: 'Save' })).toBeEnabled()
  })
})
