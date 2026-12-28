import { fireEvent, render, screen, waitFor, within } from '../../test/renderWithFluent'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api/apiError'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { AssetDetailsDto } from '../../api/types'
import { deferred } from '../../test-utils/deferred'
import { pinDate } from '../../test-utils/pinDate'
import { OPENING_SERIES, RECALCULATION_TODAY, recalculableFund } from '../../test-utils/cvmFund'
import { findDialog } from '../../test-utils/findDialog'
import QuotaRecalculationDialog from '../QuotaRecalculationDialog'

const { getPriceSeriesMock, recalculateQuotasMock } = vi.hoisted(() => ({
  getPriceSeriesMock: vi.fn<FinancialApiClient['getPriceSeries']>(),
  recalculateQuotasMock: vi.fn<FinancialApiClient['recalculateQuotas']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: { getPriceSeries: getPriceSeriesMock, recalculateQuotas: recalculateQuotasMock } as Partial<FinancialApiClient>,
}))

const CONFIRM = 'Recalculate quotas'
const FIRST_QUOTA_DATE = 'Quota date for the purchase of 01/09/2026'
const SECOND_QUOTA_DATE = 'Quota date for the purchase of 15/09/2026'

function renderDialog(asset: AssetDetailsDto = recalculableFund(), onCancel = vi.fn(), onRecalculated = vi.fn()) {
  render(<QuotaRecalculationDialog asset={asset} onCancel={onCancel} onRecalculated={onRecalculated} />)
  return { onCancel, onRecalculated }
}

async function renderReady(asset?: AssetDetailsDto) {
  const handlers = renderDialog(asset)
  await screen.findByRole('table', { name: 'Purchases to recalculate' })
  return handlers
}

function rowTexts() {
  return within(screen.getByRole('table', { name: 'Purchases to recalculate' }))
    .getAllByRole('row')
    .slice(1)
    .map((row) => within(row).getAllByRole('cell').map((cell) => cell.textContent))
}

const confirmButton = () => screen.getByRole('button', { name: CONFIRM })

describe('QuotaRecalculationDialog', () => {
  beforeEach(() => {
    pinDate(RECALCULATION_TODAY)
    getPriceSeriesMock.mockReset().mockResolvedValue(OPENING_SERIES)
    recalculateQuotasMock.mockReset()
  })

  afterEach(() => {
    vi.useRealTimers()
  })

  it('shows the loading state with the confirm disabled until the quota values arrive', async () => {
    const series = deferred<typeof OPENING_SERIES>()
    getPriceSeriesMock.mockReturnValue(series.promise)
    renderDialog()

    expect(screen.getByText('Getting quota values from CVM…')).toBeInTheDocument()
    expect(confirmButton()).toBeDisabled()

    series.resolve(OPENING_SERIES)
    await screen.findByRole('table', { name: 'Purchases to recalculate' })
    expect(confirmButton()).toBeEnabled()
  })

  it('[AC P69-F08-fund-purchases-by-amount-08] previews each purchase', async () => {
    await renderReady()

    expect(screen.getByRole('dialog', { name: 'Recalculate quotas from CVM' })).toBeInTheDocument()
    expect(rowTexts()).toEqual([
      ['Date:15/09/2026', 'Amount (BRL):150.00', 'Fees (BRL):0.00', 'Current quantity:50.00000000', 'New quantity:50.00000000', 'Quota value:R$3.00', 'Quota date used:'],
      ['Date:01/09/2026', 'Amount (BRL):205.00', 'Fees (BRL):5.00', 'Current quantity:100.00000000', 'New quantity:80.00000000', 'Quota value:R$2.50', 'Quota date used:'],
    ])
    expect(screen.getByLabelText(FIRST_QUOTA_DATE)).toHaveValue('2026-09-01')
  })

  it('[AC P69-F08-fund-purchases-by-amount-10] recomputes an edited row without another request', async () => {
    await renderReady()

    fireEvent.change(screen.getByLabelText(SECOND_QUOTA_DATE), { target: { value: '2026-09-18' } })

    expect(rowTexts()[0]).toEqual([
      'Date:15/09/2026', 'Amount (BRL):150.00', 'Fees (BRL):0.00', 'Current quantity:50.00000000', 'New quantity:50.00000000', 'Quota value:R$3.00 from 15/09/2026', 'Quota date used:',
    ])
    fireEvent.change(screen.getByLabelText(FIRST_QUOTA_DATE), { target: { value: '2026-09-15' } })
    expect(rowTexts()[1][4]).toBe('New quantity:66.66666667')
    expect(getPriceSeriesMock).toHaveBeenCalledTimes(1)
  })

  it('[AC P69-F08-fund-purchases-by-amount-11] shows the current value at the latest CVM quota', async () => {
    await renderReady()

    const line = screen.getByText((_, element) => element?.tagName === 'P' && element.textContent?.startsWith('Current value with new quotas') === true)
    expect(line).toHaveTextContent('Current value with new quotas: R$455.00 at the CVM quota value of 26/11/2026. Compare it with XPI before applying.')
    expect(within(line).getByText('R$455.00').tagName).toBe('STRONG')
  })

  it('says when CVM has no recent quota to compare with', async () => {
    getPriceSeriesMock.mockResolvedValue({ prices: OPENING_SERIES.prices.slice(0, 3), issue: null })

    await renderReady()

    expect(screen.getByText('CVM has no recent quota value to compare with yet.')).toBeInTheDocument()
  })

  it('[AC P69-F08-fund-purchases-by-amount-13] disables recalculation while purchases have no CVM quota', async () => {
    await renderReady()

    fireEvent.change(screen.getByLabelText(SECOND_QUOTA_DATE), { target: { value: '2026-09-10' } })
    fireEvent.change(screen.getByLabelText(FIRST_QUOTA_DATE), { target: { value: '2026-09-09' } })

    expect(screen.getAllByText('No CVM quota for this date.')).toHaveLength(2)
    expect(screen.getByText('2 purchases have no CVM quota. Fix their dates or enter them manually.')).toHaveAttribute('role', 'status')
    expect(confirmButton()).toBeDisabled()
    expect(screen.queryByText(/Current value with new quotas/)).not.toBeInTheDocument()

    fireEvent.change(screen.getByLabelText(FIRST_QUOTA_DATE), { target: { value: '2026-09-01' } })
    expect(screen.getByText('1 purchase has no CVM quota. Fix its date or enter it manually.')).toBeInTheDocument()
  })

  it('rejects a future quota date under its input', async () => {
    await renderReady()

    fireEvent.change(screen.getByLabelText(FIRST_QUOTA_DATE), { target: { value: '2026-11-28' } })

    expect(screen.getByText('Quota date must not be in the future.')).toBeInTheDocument()
    expect(confirmButton()).toBeDisabled()
  })

  it('shows the deletion list only with the price option on', async () => {
    await renderReady()
    const option = screen.getByRole('checkbox', { name: 'Also replace 2 hand-entered prices recorded before today with CVM quota values' })
    const deletion = 'This hand-entered price has no CVM quota and will be deleted: 27/09/2026.'

    expect(option).toBeChecked()
    expect(screen.getByText(deletion)).toBeInTheDocument()

    fireEvent.click(option)
    expect(screen.queryByText(deletion)).not.toBeInTheDocument()
  })

  it('offers no price option when the holding has no hand-entered prices before today', async () => {
    await renderReady(recalculableFund({ priceSnapshots: [] }))

    expect(screen.queryByRole('checkbox')).not.toBeInTheDocument()
  })

  it('shows the subclass reason without a retry when CVM has only subclass quotas', async () => {
    getPriceSeriesMock.mockResolvedValue({ prices: [], issue: 'FundHasSubclasses' })
    renderDialog()

    expect(
      await screen.findByText('CVM has no class-level quota value for CNPJ 11.222.333/0001-81 because the fund has subclasses.'),
    ).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Try again' })).not.toBeInTheDocument()
    expect(confirmButton()).toBeDisabled()
  })

  it('retries a failed opening request', async () => {
    getPriceSeriesMock.mockRejectedValueOnce(new ApiError('Failed to fetch', 0))
    renderDialog()

    fireEvent.click(await screen.findByRole('button', { name: 'Try again' }))

    await screen.findByRole('table', { name: 'Purchases to recalculate' })
    expect(getPriceSeriesMock).toHaveBeenCalledTimes(2)
  })

  it('locks the dialog while applying and shows the server message when it fails', async () => {
    const pending = deferred<AssetDetailsDto>()
    recalculateQuotasMock.mockReturnValue(pending.promise)
    await renderReady()

    fireEvent.click(confirmButton())

    expect(screen.getByRole('button', { name: 'Saving…' })).toBeInTheDocument()
    expect(screen.getByLabelText(FIRST_QUOTA_DATE)).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Cancel' })).toBeDisabled()

    pending.reject(new ApiError('This holding now has sales or income, so its quotas can\'t be recalculated.', 409))
    expect(await screen.findByRole('group', { name: "This holding now has sales or income, so its quotas can't be recalculated." })).toBeInTheDocument()
    expect(confirmButton()).toBeEnabled()
  })

  it('hands back the details and the purchase count on success', async () => {
    const details = recalculableFund({ quantity: 130 })
    recalculateQuotasMock.mockResolvedValue(details)
    const { onRecalculated } = await renderReady()

    fireEvent.click(confirmButton())

    await waitFor(() => expect(onRecalculated).toHaveBeenCalledWith(details, 2))
  })

  it('closes at once when nothing was edited', async () => {
    const { onCancel } = await renderReady()

    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }))

    expect(onCancel).toHaveBeenCalledTimes(1)
  })

  it('asks to discard edited quota dates', async () => {
    const { onCancel } = await renderReady()
    fireEvent.change(screen.getByLabelText(FIRST_QUOTA_DATE), { target: { value: '2026-09-02' } })

    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }))

    const prompt = await findDialog('Discard unsaved changes?')
    expect(onCancel).not.toHaveBeenCalled()
    fireEvent.click(within(prompt).getByRole('button', { name: 'Discard', hidden: true }))
    await waitFor(() => expect(onCancel).toHaveBeenCalledTimes(1))
  })

  it('moves focus to the first quota date once the purchases are shown', async () => {
    await renderReady()

    await waitFor(() => expect(screen.getByLabelText(SECOND_QUOTA_DATE)).toHaveFocus())
  })
})
