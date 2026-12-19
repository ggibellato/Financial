import { beforeEach, describe, expect, it, vi } from 'vitest'
import { fireEvent, render, screen, waitFor } from '../../test/renderWithFluent'
import TitheSettingsPage, { IGNORED_THROUGH_HINT, SAVED_MESSAGE } from '../TitheSettingsPage'
import type { FinancialApiClient } from '../../api/financialApiClient'
import { deferred } from '../../test-utils/deferred'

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

function monthField() {
  return screen.findByLabelText(/^Ignore investment income through/)
}

describe('TitheSettingsPage', () => {
  beforeEach(() => {
    getTitheSettingsMock.mockReset().mockResolvedValue({ investmentIncomeIgnoredThrough: null })
    updateTitheSettingsMock.mockReset()
  })

  it('shows a loading state before the settings arrive', () => {
    render(<TitheSettingsPage />)

    expect(screen.getByText('Loading the tithe settings…')).toBeInTheDocument()
  })

  it('shows the load error with Try again', async () => {
    getTitheSettingsMock.mockRejectedValueOnce(new Error('Network down'))
    render(<TitheSettingsPage />)

    fireEvent.click(await screen.findByRole('button', { name: 'Try again' }))

    expect(await monthField()).toHaveValue('')
  })

  it(`[AC ${AC}-03] shows the stored month with its legacy help text and Save disabled until it changes`, async () => {
    getTitheSettingsMock.mockResolvedValue({ investmentIncomeIgnoredThrough: '2026-12-01' })
    render(<TitheSettingsPage />)

    const field = await monthField()
    expect(field).toHaveValue('2026-12')
    expect(field).toHaveAccessibleDescription(IGNORED_THROUGH_HINT)
    expect(screen.getByText(/legacy setting/)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Save' })).toBeDisabled()
  })

  it(`[AC ${AC}-03] saves a month as its first day and confirms it`, async () => {
    updateTitheSettingsMock.mockResolvedValue({ investmentIncomeIgnoredThrough: '2026-12-01' })
    render(<TitheSettingsPage />)

    fireEvent.change(await monthField(), { target: { value: '2026-12' } })
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(screen.getByRole('status')).toHaveTextContent(SAVED_MESSAGE))
    expect(updateTitheSettingsMock).toHaveBeenCalledWith({ investmentIncomeIgnoredThrough: '2026-12-01' })
    expect(screen.getByRole('button', { name: 'Save' })).toBeDisabled()
  })

  it(`[AC ${AC}-03] saves an emptied field as no month`, async () => {
    getTitheSettingsMock.mockResolvedValue({ investmentIncomeIgnoredThrough: '2026-12-01' })
    updateTitheSettingsMock.mockResolvedValue({ investmentIncomeIgnoredThrough: null })
    render(<TitheSettingsPage />)

    fireEvent.change(await monthField(), { target: { value: '' } })
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(updateTitheSettingsMock).toHaveBeenCalledWith({ investmentIncomeIgnoredThrough: null }))
  })

  it('shows progress while saving and blocks a second save', async () => {
    const pending = deferred<{ investmentIncomeIgnoredThrough: string | null }>()
    updateTitheSettingsMock.mockReturnValue(pending.promise)
    render(<TitheSettingsPage />)

    fireEvent.change(await monthField(), { target: { value: '2026-12' } })
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByText('Saving…')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Save' })).toBeDisabled()
    pending.resolve({ investmentIncomeIgnoredThrough: '2026-12-01' })
    await waitFor(() => expect(screen.queryByText('Saving…')).not.toBeInTheDocument())
  })

  it('keeps the typed month and shows the error when saving fails', async () => {
    updateTitheSettingsMock.mockRejectedValue(new Error('Disk full'))
    render(<TitheSettingsPage />)

    fireEvent.change(await monthField(), { target: { value: '2026-12' } })
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByText('Disk full')).toBeInTheDocument()
    expect(await monthField()).toHaveValue('2026-12')
    expect(screen.getByRole('button', { name: 'Save' })).toBeEnabled()
  })
})
