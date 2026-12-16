import userEvent from '@testing-library/user-event'
import { useEffect } from 'react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api/apiError'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { RefundApplicationDto } from '../../api/types'
import { useRefundApplication } from '../../hooks/useRefundApplication'
import { CARD_CREDIT, REFUND, refundApplication } from '../../test/refundApplication'
import { render, screen, waitFor, within } from '../../test/renderWithFluent'
import { deferred, never } from '../../test-utils/deferred'
import { pinDate } from '../../test-utils/pinDate'
import RefundApplicationPanel from '../RefundApplicationPanel'

const { getRefundApplicationMock, applyRefundMock, removeRefundChoiceMock } = vi.hoisted(() => ({
  getRefundApplicationMock: vi.fn<FinancialApiClient['getRefundApplication']>(),
  applyRefundMock: vi.fn<FinancialApiClient['applyRefund']>(),
  removeRefundChoiceMock: vi.fn<FinancialApiClient['removeRefundChoice']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: {
    getRefundApplication: getRefundApplicationMock,
    applyRefund: applyRefundMock,
    removeRefundChoice: removeRefundChoiceMock,
  } as Partial<FinancialApiClient>,
}))

function OpenPanel({ onClose }: { onClose: () => void }) {
  const panel = useRefundApplication(() => {})
  const { open } = panel
  // eslint-disable-next-line react-hooks/exhaustive-deps
  useEffect(() => open(REFUND), [])
  return panel.isOpen ? <RefundApplicationPanel panel={panel} onClose={onClose} /> : null
}

function renderPanel() {
  const onClose = vi.fn<() => void>()
  render(<OpenPanel onClose={onClose} />)
  return { onClose, user: userEvent.setup() }
}

async function renderLoaded(application: RefundApplicationDto = refundApplication()) {
  getRefundApplicationMock.mockResolvedValue(application)
  const rendered = renderPanel()
  await screen.findByRole('table', { name: 'Where this refund goes' })
  return rendered
}

const shownRows = () =>
  within(screen.getByRole('table'))
    .getAllByRole('row')
    .slice(1)
    .map((row) => {
      const [target, owed] = within(row).getAllByRole('cell')
      return [target.textContent, owed.textContent, within(row).getByRole<HTMLInputElement>('textbox').value, within(row).getByRole<HTMLInputElement>('checkbox').checked]
    })

const buttonNames = () => screen.getAllByRole('button').map((button) => button.textContent)

describe('RefundApplicationPanel', () => {
  beforeEach(() => {
    pinDate('2026-12-16T12:00:00+00:00')
    getRefundApplicationMock.mockReset()
    applyRefundMock.mockReset()
    removeRefundChoiceMock.mockReset()
  })

  afterEach(() => {
    vi.useRealTimers()
  })

  it('[AC P74-F05-refund-applications-01] lists each target with what it owes and its suggested amount, and names the refund', async () => {
    await renderLoaded()

    expect(screen.getByRole('form', { name: 'Apply refund' })).toHaveTextContent('Wayfair, 15 Dec 2026: £80.00')
    expect(shownRows()).toEqual([
      ['Target:December statement', 'Still owes:£60.00', '60.00', true],
      ['Target:Robert Dyas (0% until 5 Feb 2027)', 'Still owes:£97.94', '20.00', true],
      ['Target:Card credit', 'Still owes:—', '0.00', false],
    ])
    expect(buttonNames()).toEqual(['Apply 2 suggestions', 'Leave not applied', 'Decide later'])
    expect(screen.getByRole('status')).toBeEmptyDOMElement()
  })

  it('says how much is not applied, and cannot apply with no row included', async () => {
    const { user } = await renderLoaded()

    await user.click(screen.getByRole('checkbox', { name: 'Include Robert Dyas (0% until 5 Feb 2027)' }))
    expect(screen.getByRole('status')).toHaveTextContent('£20.00 not applied')
    expect(screen.getByRole('button', { name: 'Apply 1 suggestion' })).toBeEnabled()
    await user.click(screen.getByRole('checkbox', { name: 'Include December statement' }))

    expect(screen.getByRole('status')).toHaveTextContent('£80.00 not applied')
    expect(screen.getByRole('button', { name: 'Apply 0 suggestions' })).toBeDisabled()
  })

  it('shows only Card credit when nothing is owed', async () => {
    await renderLoaded(refundApplication({ targets: [{ ...CARD_CREDIT, suggestedAmount: 80 }] }))

    expect(shownRows()).toEqual([['Target:Card credit', 'Still owes:—', '80.00', true]])
  })

  it('[AC P74-F05-refund-applications-07] offers Remove choice and Close for an earlier choice', async () => {
    const { user } = await renderLoaded(refundApplication({ status: 'NotApplied', notApplied: 80 }))
    expect(buttonNames()).toEqual(['Apply 0 suggestions', 'Leave not applied', 'Remove choice', 'Close'])
    removeRefundChoiceMock.mockReturnValue(never())

    await user.click(screen.getByRole('button', { name: 'Remove choice' }))

    expect(screen.getByRole('button', { name: 'Removing…' })).toHaveFocus()
  })

  it('[AC P74-F05-refund-applications-06] puts the message on the row and moves focus to it', async () => {
    const { user } = await renderLoaded()
    const amount = screen.getByRole('textbox', { name: 'Amount for December statement' })
    await user.clear(amount)
    await user.type(amount, '61')

    await user.click(screen.getByRole('button', { name: 'Apply 2 suggestions' }))

    expect(amount).toHaveFocus()
    expect(amount).toBeInvalid()
    expect(amount).toHaveAccessibleDescription('December statement only owes £60.00.')
  })

  it('lists the messages of several rows together and focuses the list', async () => {
    const { user } = await renderLoaded()
    await user.clear(screen.getByRole('textbox', { name: 'Amount for December statement' }))
    const offerAmount = screen.getByRole('textbox', { name: 'Amount for Robert Dyas (0% until 5 Feb 2027)' })
    await user.clear(offerAmount)
    await user.type(offerAmount, '98')

    await user.click(screen.getByRole('button', { name: 'Apply 2 suggestions' }))

    expect(document.activeElement).toHaveTextContent('Fix 2 fields before saving')
    expect(within(document.activeElement as HTMLElement).getAllByRole('button').map((link) => link.textContent)).toEqual([
      'December statement: Enter an amount greater than 0, or untick the row.',
      'Robert Dyas (0% until 5 Feb 2027) only owes £97.94.',
    ])
  })

  it('keeps focus on the total message when an unticked row holds unreadable text', async () => {
    const { user } = await renderLoaded()
    await user.type(screen.getByRole('textbox', { name: 'Amount for Card credit' }), 'abc')
    const amount = screen.getByRole('textbox', { name: 'Amount for Robert Dyas (0% until 5 Feb 2027)' })
    await user.clear(amount)
    await user.type(amount, '21')

    await user.click(screen.getByRole('button', { name: 'Apply 2 suggestions' }))

    expect(document.activeElement).toHaveTextContent('You can apply at most £80.00 of this refund.')
  })

  it('applies with Enter and holds every control while saving', async () => {
    const { user } = await renderLoaded()
    const saving = deferred<RefundApplicationDto>()
    applyRefundMock.mockReturnValue(saving.promise)

    await user.type(screen.getByRole('textbox', { name: 'Amount for December statement' }), '{Enter}')

    const applying = screen.getByRole('button', { name: 'Applying…' })
    expect(applying).toHaveFocus()
    await user.click(applying)
    expect(applyRefundMock).toHaveBeenCalledOnce()
    for (const control of [...screen.getAllByRole('textbox'), ...screen.getAllByRole('checkbox')]) expect(control).toBeDisabled()
    for (const name of ['Leave not applied', 'Decide later']) expect(screen.getByRole('button', { name })).toBeDisabled()
  })

  it('shows a failed save above the buttons, focused, with the amounts kept', async () => {
    const { user } = await renderLoaded()
    applyRefundMock.mockRejectedValue(new ApiError('Request failed', 500))

    await user.click(screen.getByRole('button', { name: 'Leave not applied' }))

    await waitFor(() => expect(document.activeElement).toHaveTextContent("The refund couldn't be applied. Try again."))
    expect(shownRows()[0]).toEqual(['Target:December statement', 'Still owes:£60.00', '60.00', true])
  })

  it('says it is loading and can be closed meanwhile', async () => {
    getRefundApplicationMock.mockReturnValue(never())
    const { user, onClose } = renderPanel()

    expect(await screen.findByRole('status')).toHaveTextContent('Loading where this refund can go…')
    await user.click(screen.getByRole('button', { name: 'Close' }))

    expect(onClose).toHaveBeenCalledOnce()
  })

  it('offers another try when loading fails', async () => {
    getRefundApplicationMock.mockRejectedValueOnce('down').mockResolvedValueOnce(refundApplication())
    const { user } = renderPanel()

    expect(await screen.findByRole('alert')).toHaveTextContent("Couldn't load where this refund can go.")
    expect(buttonNames()).toEqual(['Try again', 'Close'])
    await user.click(screen.getByRole('button', { name: 'Try again' }))

    expect(await screen.findByRole('table')).toBeInTheDocument()
  })
})
