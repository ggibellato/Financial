import { act } from 'react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { FinancialApiClient } from '../../api/financialApiClient'
import PaymentDueBanner from '../../components/PaymentDueBanner'
import { fireEvent, render, screen } from '../../test/renderWithFluent'
import { PAYMENT_DUE_BANNER_DISMISS_MS } from '../usePaymentsDue'

const { getPaymentsDueMock } = vi.hoisted(() => ({
  getPaymentsDueMock: vi.fn<FinancialApiClient['getPaymentsDue']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: {
    getPaymentsDue: getPaymentsDueMock,
  } as Partial<FinancialApiClient>,
}))

const banner = () => screen.queryByRole('alert')
const list = () => screen.getByRole('region', { name: 'Payments due' })
const closeButton = () => screen.getByRole('button', { name: 'Dismiss payments due' })

const wait = (milliseconds: number) => act(async () => void (await vi.advanceTimersByTimeAsync(milliseconds)))

function focusAs(isKeyboard: boolean, element: HTMLElement) {
  vi.spyOn(element as Element, 'matches').mockReturnValue(isKeyboard)
  act(() => element.focus())
}

async function closesTenSecondsFromNow() {
  await wait(PAYMENT_DUE_BANNER_DISMISS_MS - 1)
  expect(banner()).toBeInTheDocument()
  await wait(1)
  expect(banner()).not.toBeInTheDocument()
}

describe('payment banner while it is in use', () => {
  beforeEach(async () => {
    vi.useFakeTimers()
    getPaymentsDueMock.mockReset()
    getPaymentsDueMock.mockResolvedValue([
      {
        type: 'Mensais',
        name: 'Internet',
        dueDate: '2026-09-05',
        daysRemaining: 3,
        amount: null,
        currency: null,
        offerDescription: null,
        offersEndingSoon: 0,
      },
    ])
    render(<PaymentDueBanner />)
    await wait(0)
  })

  it.each([
    ['a pointer that moves over it', () => fireEvent.pointerMove(banner()!)],
    ['a finger held on it', () => fireEvent.pointerDown(banner()!)],
  ])('stays open under %s, and closes 10 seconds after it leaves', async (_, use) => {
    await wait(5000)
    use()
    await wait(3 * PAYMENT_DUE_BANNER_DISMISS_MS)
    expect(banner()).toBeInTheDocument()

    fireEvent.pointerLeave(banner()!)

    await closesTenSecondsFromNow()
  })

  it('still closes over a mouse at rest, which enters it without moving', async () => {
    fireEvent.pointerEnter(banner()!)

    await closesTenSecondsFromNow()
  })

  it('stays open while the keyboard focus moves inside it, and closes 10 seconds after the focus leaves', async () => {
    focusAs(true, closeButton())
    await wait(3 * PAYMENT_DUE_BANNER_DISMISS_MS)
    focusAs(true, list())
    await wait(3 * PAYMENT_DUE_BANNER_DISMISS_MS)
    expect(banner()).toBeInTheDocument()

    act(() => list().blur())

    await closesTenSecondsFromNow()
  })

  it('stays open when the user switches to another window with the keyboard focus inside it', async () => {
    focusAs(true, list())
    fireEvent.blur(list())
    await wait(3 * PAYMENT_DUE_BANNER_DISMISS_MS)

    expect(list()).toHaveFocus()
  })

  it('still closes when a tap or a click left the focus on its list', async () => {
    focusAs(false, list())

    await closesTenSecondsFromNow()
  })

  it('stays open once a key is pressed in a list first focused by a click', async () => {
    focusAs(false, list())
    fireEvent.keyDown(list(), { key: 'End' })
    await wait(3 * PAYMENT_DUE_BANNER_DISMISS_MS)
    expect(banner()).toBeInTheDocument()

    act(() => list().blur())

    await closesTenSecondsFromNow()
  })

  it('starts the 10 seconds again each time its list scrolls', async () => {
    await wait(9000)
    fireEvent.scroll(list())
    await wait(9000)
    fireEvent.scroll(list())

    await closesTenSecondsFromNow()
  })
})
