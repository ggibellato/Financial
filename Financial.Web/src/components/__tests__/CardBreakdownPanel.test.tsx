import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { CardBreakdownDto } from '../../api/types'
import type { CardBreakdownResource } from '../../hooks/useCardBreakdown'
import { cardBreakdown, cardBreakdownLine, cardWarning, DECEMBER_STATEMENT_LINE, ROBERT_DYAS_LINE } from '../../test/cardBreakdown'
import { fireEvent, render, screen, within } from '../../test/renderWithFluent'
import { pinDate } from '../../test-utils/pinDate'
import CardBreakdownPanel from '../CardBreakdownPanel'

const retry = vi.fn()
const onFollowLink = vi.fn()

function renderPanel(state: Partial<CardBreakdownResource>) {
  const resource = { breakdown: null, isLoading: false, isRetrying: false, error: null, retry, refresh: vi.fn(), ...state }
  return render(
    <MemoryRouter>
      <CardBreakdownPanel resource={resource} accountId="card-1" onFollowLink={onFollowLink} />
    </MemoryRouter>,
  )
}

const renderBreakdown = (overrides: Partial<CardBreakdownDto> = {}) => renderPanel({ breakdown: cardBreakdown(overrides) })

const panel = () => screen.getByRole('region', { name: 'What you owe today' })

const lineTexts = () => within(panel()).queryAllByRole('listitem').map((line) => line.textContent)

const total = () => screen.getByRole('group', { name: 'Total owed' })

beforeEach(() => {
  pinDate('2026-12-11T12:00:00Z')
  retry.mockReset()
  onFollowLink.mockReset()
})

describe('CardBreakdownPanel figures', () => {
  it('[AC P74-F04-balance-breakdown-02] shows what to pay first, then the lines and their total', () => {
    renderBreakdown()

    expect(screen.getByText(/^To pay by/)).toHaveTextContent(/^To pay by 30 Dec: £113.24 \(minimum £5.00\)$/)
    expect(lineTexts()).toEqual([
      'December statementdue 30 Dec£113.24',
      'Robert Dyas0% until 5 Feb 2027 · 56 days left · bought 4 Oct 2026£97.94',
    ])
    expect(total()).toHaveTextContent('Total owed£211.18')
  })

  it('names the statement to pay when it has no due date, and leaves out a minimum of zero', () => {
    renderBreakdown({
      toPay: { year: 2026, month: 12, dueDate: null, amount: 113.24, minimumPayment: 0 },
      lines: [{ ...DECEMBER_STATEMENT_LINE, dueDate: null }],
    })

    expect(screen.getByText(/^To pay on/)).toHaveTextContent(/^To pay on the December statement: £113.24$/)
    expect(lineTexts()).toEqual(['December statement£113.24'])
  })

  it('leaves the headline out when no statement asks for money', () => {
    renderBreakdown({ toPay: null })

    expect(screen.queryByText(/^To pay/)).not.toBeInTheDocument()
  })

  it('names the lines that belong to no single statement or offer', () => {
    const lines = [
      cardBreakdownLine({ kind: 'NewPurchases', amount: -12.5, year: 2027, month: 1 }),
      cardBreakdownLine({ kind: 'EarlierStatements', amount: 20 }),
      cardBreakdownLine({ kind: 'Credit', amount: -7.5 }),
    ]
    renderBreakdown({ lines, totalOwed: 0 })

    expect(lineTexts()).toEqual(['Not yet on a statement-£12.50', 'Earlier statements£20.00', 'Card credit-£7.50'])
  })

  it('falls back to a plain name for a line it cannot place, and leaves out the offer details it lacks', () => {
    const lines = [
      cardBreakdownLine({ kind: 'Statement', amount: 10 }),
      cardBreakdownLine({ kind: 'Offer', amount: 20, purchaseDate: '2026-10-04' }),
      cardBreakdownLine({ kind: 'Fee', amount: 30 }),
    ]
    renderBreakdown({ lines })

    expect(lineTexts()).toEqual(['Statement£10.00', '0% offerbought 4 Oct 2026£20.00', 'Other£30.00'])
  })

  it.each([
    [1, '1 day left'],
    [0, 'ends today'],
    [-1, 'ended 1 day ago'],
    [-3, 'ended 3 days ago'],
  ])('says how an offer with %i days left stands', (daysLeft, text) => {
    renderBreakdown({ lines: [{ ...ROBERT_DYAS_LINE, daysLeft }] })

    expect(lineTexts()[0]).toContain(` · ${text} · `)
  })

  it('uses the currency of the card', () => {
    renderBreakdown({ currency: 'EUR' })

    expect(total()).toHaveTextContent('€211.18')
  })

  it('shows the warnings of the card before its figures', () => {
    renderBreakdown({ warnings: [cardWarning({ kind: 'DueSoon', year: 2026, month: 12 })] })

    const warning = within(panel()).getByText('£113.24 is due by 30 Dec for the December statement.')
    expect(warning.compareDocumentPosition(screen.getByRole('heading', { level: 2 }))).toBe(Node.DOCUMENT_POSITION_FOLLOWING)
  })
})

describe('CardBreakdownPanel links', () => {
  const NEW_PURCHASES_LINE = cardBreakdownLine({ kind: 'NewPurchases', amount: 12.5, year: 2027, month: 1 })
  const LINKS = [
    ['December statement, show it in the Statements tab', '/cashflow/accounts/card-1?month=2026-12&tab=statements'],
    [
      'Robert Dyas, show the 4 Oct 2026 charge in the October 2026 transactions',
      '/cashflow/accounts/card-1?month=2026-10&charge=550e8400-e29b-41d4-a716-446655440000',
    ],
    ['Not yet on a statement, show the January 2027 transactions', '/cashflow/accounts/card-1?month=2027-01'],
  ]

  const renderLinkedLines = () => renderBreakdown({ lines: [DECEMBER_STATEMENT_LINE, ROBERT_DYAS_LINE, NEW_PURCHASES_LINE] })

  it('[AC P74-F04-balance-breakdown-15] links each line to its place, with a name that says where it goes', () => {
    renderLinkedLines()

    expect(screen.getAllByRole('link').map((link) => [link.getAttribute('aria-label'), link.getAttribute('href')])).toEqual(LINKS)
  })

  it('[AC P74-F04-balance-breakdown-15] follows each link from the keyboard', async () => {
    const user = userEvent.setup()
    renderLinkedLines()

    for (const [name, path] of LINKS) {
      await user.tab()
      expect(screen.getByRole('link', { name })).toHaveFocus()
      await user.keyboard('{Enter}')
      expect(onFollowLink).toHaveBeenLastCalledWith(path)
    }
  })

  it('names the charge without a date when the offer has no purchase date', () => {
    renderBreakdown({ lines: [{ ...ROBERT_DYAS_LINE, purchaseDate: null }] })

    expect(screen.getByRole('link', { name: 'Robert Dyas, show the charge in the October 2026 transactions' })).toBeInTheDocument()
  })

  it('follows a plain click inside the app, without loading the page', () => {
    renderLinkedLines()

    const notPrevented = fireEvent.click(screen.getByRole('link', { name: /^December statement/ }))

    expect(notPrevented).toBe(false)
    expect(onFollowLink).toHaveBeenCalledWith(LINKS[0][1])
  })

  it.each(['ctrlKey', 'metaKey', 'shiftKey', 'altKey'])('leaves a click with %s to the browser', (modifier) => {
    renderLinkedLines()
    const link = screen.getByRole('link', { name: /^December statement/ })
    const click = new MouseEvent('click', { bubbles: true, cancelable: true, [modifier]: true })
    let wasPrevented: boolean | undefined
    const stopJsdomNavigation = (event: Event) => {
      wasPrevented = event.defaultPrevented
      event.preventDefault()
    }
    document.addEventListener('click', stopJsdomNavigation, { once: true })

    fireEvent(link, click)

    expect(wasPrevented).toBe(false)
    expect(onFollowLink).not.toHaveBeenCalled()
  })

  it('links neither earlier statements nor card credit', () => {
    renderBreakdown({ lines: [cardBreakdownLine({ kind: 'EarlierStatements', amount: 20 }), cardBreakdownLine({ kind: 'Credit', amount: -7.5 })] })

    expect(screen.queryByRole('link')).not.toBeInTheDocument()
  })
})

describe('CardBreakdownPanel states', () => {
  it('names its skeleton while it loads', () => {
    renderPanel({ isLoading: true })

    expect(within(panel()).getByLabelText('Loading what you owe today')).toBeInTheDocument()
    expect(screen.queryByText('Nothing owed on this card.')).not.toBeInTheDocument()
  })

  it('offers a retry that keeps focus in the panel when the load fails', async () => {
    renderPanel({ error: 'Failed to fetch' })
    expect(within(panel()).getByRole('alert')).toHaveTextContent('Unable to load what you owe today.')

    await userEvent.click(screen.getByRole('button', { name: 'Try again' }))

    expect(retry).toHaveBeenCalledOnce()
    expect(screen.getByRole('heading', { name: 'What you owe today' })).toHaveFocus()
  })

  it('keeps the last figures and says they may be out of date when a refresh fails', async () => {
    renderPanel({ breakdown: cardBreakdown(), error: 'down' })

    expect(screen.getByRole('alert')).toHaveTextContent('Couldn’t refresh these figures, so they may be out of date.')
    expect(total()).toHaveTextContent('£211.18')
    const tryAgain = screen.getByRole('button', { name: 'Try again to load what you owe today' })
    expect(tryAgain).toHaveTextContent('Try again')
    await userEvent.click(tryAgain)

    expect(retry).toHaveBeenCalledOnce()
    expect(screen.getByRole('heading', { name: 'What you owe today' })).toHaveFocus()
  })

  it('keeps saying the figures may be out of date while it tries again', () => {
    renderPanel({ breakdown: cardBreakdown(), isRetrying: true })

    expect(screen.getByRole('alert')).toHaveTextContent('may be out of date')
    expect(screen.getByRole('button', { name: 'Trying again…' })).toBeDisabled()
  })

  it('says when nothing is owed', () => {
    renderBreakdown({ toPay: null, lines: [], totalOwed: 0 })

    expect(screen.getByText('Nothing owed on this card.')).toBeInTheDocument()
    expect(within(panel()).queryByRole('list')).not.toBeInTheDocument()
    expect(screen.queryByText('Total owed')).not.toBeInTheDocument()
  })

  it('shows the credit after saying nothing is owed', () => {
    renderBreakdown({ toPay: null, lines: [cardBreakdownLine({ kind: 'Credit', amount: -20 })], totalOwed: -20 })

    expect(screen.getByText('Nothing owed on this card.')).toBeInTheDocument()
    expect(lineTexts()).toEqual(['Card credit-£20.00'])
  })

  it('shows the lines and a zero total when earlier statements and credit cancel out', () => {
    renderBreakdown({
      toPay: null,
      lines: [cardBreakdownLine({ kind: 'EarlierStatements', amount: 20 }), cardBreakdownLine({ kind: 'Credit', amount: -20 })],
      totalOwed: 0,
    })

    expect(screen.queryByText('Nothing owed on this card.')).not.toBeInTheDocument()
    expect(lineTexts()).toEqual(['Earlier statements£20.00', 'Card credit-£20.00'])
    expect(total()).toHaveTextContent(/^Total owed£0\.00$/)
  })

  it('shows an amount to pay above the total when a refund is not on a statement yet', () => {
    renderBreakdown({
      toPay: { year: 2026, month: 12, dueDate: '2026-12-30', amount: 50, minimumPayment: 5 },
      lines: [{ ...DECEMBER_STATEMENT_LINE, amount: 50 }, cardBreakdownLine({ kind: 'NewPurchases', amount: -60 })],
      totalOwed: -10,
    })

    expect(screen.getByText(/^To pay by/)).toHaveTextContent('£50.00')
    expect(total()).toHaveTextContent('Credit £10.00')
  })

  it.each([[[DECEMBER_STATEMENT_LINE]], [[]]])("asks to report figures that don't add up in place of the total", (lines) => {
    renderBreakdown({ addsUp: false, toPay: null, lines })

    expect(screen.getByRole('alert')).toHaveTextContent("These figures don't add up — please report this")
    expect(lineTexts()).toHaveLength(lines.length)
    expect(screen.queryByText('Total owed')).not.toBeInTheDocument()
    expect(screen.queryByText('Nothing owed on this card.')).not.toBeInTheDocument()
  })
})
