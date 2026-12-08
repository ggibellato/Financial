import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { act, fireEvent, render, screen, waitFor, within } from '../../test/renderWithFluent'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { BensEDireitosDto } from '../../api/types'
import { BTCI11_TEXT, bensEDireitos, bensEDireitosRequest } from '../../test/bensEDireitos'
import { deferred, never } from '../../test-utils/deferred'
import BensEDireitosDialog from '../BensEDireitosDialog'

const { getBensEDireitosMock } = vi.hoisted(() => ({
  getBensEDireitosMock: vi.fn<FinancialApiClient['getBensEDireitos']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: { getBensEDireitos: getBensEDireitosMock } as Partial<FinancialApiClient>,
}))

const writeText = vi.fn<(value: string) => Promise<void>>()

function renderDialog(taxYear = '2025', onClose = vi.fn()) {
  render(<BensEDireitosDialog request={bensEDireitosRequest({ taxYear })} rowLabel="BTCI11" onClose={onClose} />)
  return onClose
}

function accessibleName(element: HTMLElement) {
  return element.getAttribute('aria-label') ?? (element as HTMLInputElement).labels?.[0]?.textContent ?? element.textContent
}

async function findLoadedDialog() {
  return within(await screen.findByRole('dialog')).findByRole('button', { name: 'Copy Discriminação' })
}

describe('BensEDireitosDialog', () => {
  beforeEach(() => {
    getBensEDireitosMock.mockReset().mockResolvedValue(bensEDireitos())
    writeText.mockReset().mockResolvedValue(undefined)
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true })
  })

  afterEach(() => {
    Object.defineProperty(navigator, 'clipboard', { value: undefined, configurable: true })
  })

  it('shows the spinner while loading and moves focus to the title', async () => {
    getBensEDireitosMock.mockReturnValue(never())

    renderDialog()

    const title = await screen.findByRole('heading', { name: 'Bens e Direitos – BTCI11' })
    expect(within(screen.getByRole('dialog')).getAllByRole('status')[0]).toHaveTextContent('Building the text…')
    await waitFor(() => expect(title).toHaveFocus())
  })

  it('[AC P73-F06-tax-page-bens-e-direitos-dialog-03] shows_the_text_the_fund_cnpj_and_both_31_12_values', async () => {
    getBensEDireitosMock.mockResolvedValue(
      bensEDireitos({
        ticker: 'HGLG11',
        combinedAssets: ['HGLG11', 'HGLG11-2'],
        warnings: ['Using CVM\'s short fund name from the monthly report.'],
      }),
    )

    renderDialog()
    await findLoadedDialog()

    expect(screen.getByRole('heading', { name: 'Bens e Direitos – HGLG11' })).toBeInTheDocument()
    expect(screen.getByText('Grupo 07 – Código 03')).toBeInTheDocument()
    expect(screen.getByLabelText('Fund CNPJ')).toHaveValue('09.552.812/0001-14')
    expect(screen.getByLabelText('Discriminação')).toHaveValue(BTCI11_TEXT)
    expect(screen.getByLabelText('Situação em 31/12/2024')).toHaveValue('R$ 3.030,00')
    expect(screen.getByLabelText('Situação em 31/12/2025')).toHaveValue('R$ 3.744,90')
    expect(screen.getByText('Combined: HGLG11, HGLG11-2')).toBeInTheDocument()
    expect(screen.getByText("Using CVM's short fund name from the monthly report.")).toBeInTheDocument()
  })

  it('[AC P73-CF-cross-feature-04] shows_what_f05_returns', async () => {
    renderDialog()
    await findLoadedDialog()

    expect(getBensEDireitosMock).toHaveBeenCalledWith(bensEDireitosRequest())
    expect(screen.getByLabelText('Discriminação')).toHaveValue(bensEDireitos().text)
    expect(screen.queryByText(/^Combined:/)).not.toBeInTheDocument()
  })

  it('copies the text exactly as shown', async () => {
    renderDialog()

    fireEvent.click(await findLoadedDialog())

    await waitFor(() => expect(writeText).toHaveBeenCalledWith(BTCI11_TEXT))
  })

  it('[AC P73-F06-tax-page-bens-e-direitos-dialog-05] copies_a_situation_value_without_r$', async () => {
    renderDialog()
    await findLoadedDialog()

    fireEvent.click(screen.getByRole('button', { name: 'Copy value for 31/12/2025' }))

    await waitFor(() => expect(writeText).toHaveBeenCalledWith('3.744,90'))
  })

  it('[AC P73-F06-tax-page-bens-e-direitos-dialog-06] shows_the_server_error_and_try_again_reloads', async () => {
    const retried = deferred<BensEDireitosDto>()
    getBensEDireitosMock.mockRejectedValueOnce(new Error('Server failure')).mockReturnValueOnce(retried.promise)

    renderDialog()

    expect(await screen.findByText("Couldn't build the text.")).toBeInTheDocument()
    expect(screen.queryByText('Server failure')).not.toBeInTheDocument()
    const tryAgain = screen.getByRole('button', { name: 'Try again' })
    tryAgain.focus()
    fireEvent.click(tryAgain)
    await act(async () => retried.resolve(bensEDireitos()))
    expect(await findLoadedDialog()).toBeInTheDocument()
    await waitFor(() => expect(screen.getByLabelText('Fund CNPJ')).toHaveFocus())
  })

  it('[AC P73-F06-tax-page-bens-e-direitos-dialog-08] reaches_every_control_in_reading_order', async () => {
    renderDialog()
    await findLoadedDialog()

    const dialog = screen.getByRole('dialog')
    const focusable = Array.from(dialog.querySelectorAll<HTMLElement>('input, textarea, button'))
    expect(focusable.map(accessibleName)).toEqual([
      'Fund CNPJ',
      'Copy fund CNPJ',
      'Discriminação',
      'Copy Discriminação',
      'Situação em 31/12/2024',
      'Copy value for 31/12/2024',
      'Situação em 31/12/2025',
      'Copy value for 31/12/2025',
      'Close',
    ])
    expect(focusable.every((element) => element.tabIndex >= 0)).toBe(true)
  })

  it.each([
    ['2025', ['Copy value for 31/12/2024', 'Copy value for 31/12/2025']],
    ['2026', ['Copy value for 31/12/2025', 'Copy value for 31/12/2026']],
  ])(
    '[AC P73-F06-tax-page-bens-e-direitos-dialog-10] names_every_copy_button_for_tax_year_%s',
    async (taxYear, valueButtons) => {
      renderDialog(taxYear)
      await findLoadedDialog()

      const names = within(screen.getByRole('dialog'))
        .getAllByRole('button', { name: /^Copy/ })
        .map((button) => button.getAttribute('aria-label'))
      expect(names).toEqual(['Copy fund CNPJ', 'Copy Discriminação', ...valueButtons])
    },
  )

  it('shows the F05 message and no Copy button when the fund has no CNPJ', async () => {
    getBensEDireitosMock.mockResolvedValue(
      bensEDireitos({
        fundCnpj: null,
        variation: null,
        text: null,
        message: 'Set the fund CNPJ in the asset form to generate this text.',
        yearEnd: null,
        previousYearEnd: null,
        combinedAssets: [],
      }),
    )

    renderDialog()

    expect(await screen.findByText('Set the fund CNPJ in the asset form to generate this text.')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /^Copy/ })).not.toBeInTheDocument()
  })

  it('closes from the Close button', async () => {
    const onClose = renderDialog()
    await findLoadedDialog()

    fireEvent.click(screen.getByRole('button', { name: 'Close' }))

    expect(onClose).toHaveBeenCalledTimes(1)
  })
})
