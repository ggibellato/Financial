import { render, screen } from '../../test/renderWithFluent'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { FluentProvider, webLightTheme } from '@fluentui/react-components'
import type { PaymentsDueData } from '../../hooks/usePaymentsDue'
import type { PaymentDueDto } from '../../api/types'
import PaymentDueBanner from '../PaymentDueBanner'

const dismissMock = vi.fn()

const mockHookValue: PaymentsDueData = {
  payments: null,
  dismiss: dismissMock,
}

vi.mock('../../hooks/usePaymentsDue', () => ({
  usePaymentsDue: () => mockHookValue,
}))

function setPayments(payments: PaymentDueDto[] | null) {
  mockHookValue.payments = payments
}

function renderBanner() {
  return render(
    <FluentProvider theme={webLightTheme}>
      <PaymentDueBanner />
    </FluentProvider>,
  )
}

const NO_CARD_FIGURES = { amount: null, currency: null, offerDescription: null, offersEndingSoon: 0 }

const TODAY_PAYMENT: PaymentDueDto = { type: 'Mensais', name: 'Internet', dueDate: '2026-09-05', daysRemaining: 0, ...NO_CARD_FIGURES }
const SOON_PAYMENT: PaymentDueDto = { type: 'CreditCard', name: 'Nubank', dueDate: '2026-09-07', daysRemaining: 2, ...NO_CARD_FIGURES }
const UPCOMING_PAYMENT: PaymentDueDto = { type: 'Mensais', name: 'Rent', dueDate: '2026-09-10', daysRemaining: 5, ...NO_CARD_FIGURES }
const OVERDUE_PAYMENT: PaymentDueDto = {
  type: 'CreditCard',
  name: 'PayPal Credit',
  dueDate: '2026-11-30',
  daysRemaining: -11,
  amount: 1005,
  currency: 'GBP',
  offerDescription: null,
  offersEndingSoon: 0,
}
const OFFER_PAYMENT: PaymentDueDto = {
  type: 'CreditCardOffer',
  name: 'PayPal Credit',
  dueDate: '2027-02-05',
  daysRemaining: 3,
  amount: 97.94,
  currency: 'GBP',
  offerDescription: 'Robert Dyas',
  offersEndingSoon: 0,
}

function rowTexts(): string[] {
  const badge = screen.getByLabelText(/ – (urgent|soon|upcoming)$/)
  return Array.from(badge.parentElement!.children, (cell) => cell.textContent ?? '')
}

describe('PaymentDueBanner', () => {
  beforeEach(() => {
    dismissMock.mockReset()
    setPayments(null)
  })

  it('no_banner_when_payments_is_null', () => {
    renderBanner()

    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('no_banner_when_payments_is_empty_array', () => {
    setPayments([])

    renderBanner()

    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('banner_visible_with_title_when_payments_present', () => {
    setPayments([TODAY_PAYMENT])

    renderBanner()

    expect(screen.getByRole('alert')).toBeInTheDocument()
    expect(screen.getByText('Upcoming payments')).toBeInTheDocument()
  })

  it('renders_type_name_date_and_days_remaining_per_item', () => {
    setPayments([SOON_PAYMENT])

    renderBanner()

    expect(screen.getByText('Credit card')).toBeInTheDocument()
    expect(screen.getByText('Nubank')).toBeInTheDocument()
    expect(screen.getByText('07/09/2026')).toBeInTheDocument()
    expect(screen.getByText('Due in 2 days')).toBeInTheDocument()
  })

  it('today_tier_uses_danger_color_and_alert_icon', () => {
    setPayments([TODAY_PAYMENT])

    renderBanner()

    const badge = screen.getByLabelText(/Due today.*urgent/)
    expect(badge).toBeInTheDocument()
  })

  it('soon_tier_uses_warning_color_and_clock_icon', () => {
    setPayments([SOON_PAYMENT])

    renderBanner()

    expect(screen.getByLabelText(/Due in 2 days.*soon/)).toBeInTheDocument()
  })

  it('upcoming_tier_uses_informative_color_and_calendar_icon', () => {
    setPayments([UPCOMING_PAYMENT])

    renderBanner()

    expect(screen.getByLabelText(/Due in 5 days.*upcoming/)).toBeInTheDocument()
  })

  it('overdue_row_says_since_when_with_the_amount_after_the_date', () => {
    setPayments([OVERDUE_PAYMENT])

    renderBanner()

    expect(rowTexts()).toEqual(['Overdue since 30 Nov', 'Credit card', 'PayPal Credit', '30/11/2026', '£1,005.00'])
    expect(screen.getByLabelText('Overdue since 30 Nov – urgent')).toBeInTheDocument()
  })

  it.each([
    [3, '0% offer ends 5 Feb', 'upcoming'],
    [2, '0% offer ends 5 Feb', 'soon'],
    [0, '0% offer ends 5 Feb', 'urgent'],
    [-1, '0% offer ended 5 Feb', 'urgent'],
  ])('offer_row_with_%i_days_left_reads_%s_as_%s', (daysRemaining, text, word) => {
    setPayments([{ ...OFFER_PAYMENT, daysRemaining }])

    renderBanner()

    expect(rowTexts()).toEqual([text, 'Credit card', 'PayPal Credit', 'Robert Dyas', '05/02/2027', '£97.94'])
    expect(screen.getByLabelText(`${text} – ${word}`)).toBeInTheDocument()
  })

  it.each([
    [1, '1 offer ends within 30 days'],
    [2, '2 offers end within 30 days'],
  ])('row_says_how_many_offers_end_soon_%i', (offersEndingSoon, text) => {
    setPayments([{ ...OVERDUE_PAYMENT, offersEndingSoon }])

    renderBanner()

    expect(rowTexts().at(-1)).toBe(text)
  })

  it('row_without_amount_or_offers_shows_neither', () => {
    setPayments([SOON_PAYMENT])

    renderBanner()

    expect(rowTexts()).toEqual(['Due in 2 days', 'Credit card', 'Nubank', '07/09/2026'])
  })

  it('items_render_in_the_order_provided_by_the_hook', () => {
    setPayments([UPCOMING_PAYMENT, TODAY_PAYMENT, SOON_PAYMENT])

    renderBanner()

    const names = screen.getAllByText(/^(Rent|Internet|Nubank)$/).map((el) => el.textContent)
    expect(names).toEqual(['Rent', 'Internet', 'Nubank'])
  })

  it('close_button_calls_dismiss', async () => {
    setPayments([TODAY_PAYMENT])
    const user = userEvent.setup()

    renderBanner()
    await user.click(screen.getByRole('button', { name: /dismiss/i }))

    expect(dismissMock).toHaveBeenCalledTimes(1)
  })

  it('close_button_is_keyboard_operable', async () => {
    setPayments([TODAY_PAYMENT])
    const user = userEvent.setup()

    renderBanner()
    await user.tab()
    await user.keyboard('{Enter}')

    expect(dismissMock).toHaveBeenCalledTimes(1)
  })

  it('rows_are_a_named_region_the_keyboard_can_scroll_after_the_close_button', async () => {
    setPayments([TODAY_PAYMENT])
    const user = userEvent.setup()

    renderBanner()
    await user.tab()
    await user.tab()

    expect(screen.getByRole('region', { name: 'Upcoming payments' })).toHaveFocus()
  })

  it('close_button_has_accessible_name', () => {
    setPayments([TODAY_PAYMENT])

    renderBanner()

    expect(screen.getByRole('button', { name: /dismiss/i })).toBeInTheDocument()
  })
})
