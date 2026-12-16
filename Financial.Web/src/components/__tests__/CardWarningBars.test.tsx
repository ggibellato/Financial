import { MessageBar, messageBarClassNames } from '@fluentui/react-components'
import { beforeEach, describe, expect, it } from 'vitest'
import type { CardWarningDto } from '../../api/types'
import { cardWarning } from '../../test/cardBreakdown'
import { render, screen, within } from '../../test/renderWithFluent'
import { pinDate } from '../../test-utils/pinDate'
import CardWarningBars from '../CardWarningBars'

const OFFER = { description: 'Robert Dyas', date: '2027-02-05', amount: 97.94 }

type Intent = 'error' | 'warning'

const iconOf = (bar: HTMLElement) => bar.querySelector('svg')?.innerHTML

function fluentBarOf(intent: Intent) {
  render(<MessageBar intent={intent}>{intent}</MessageBar>)
  return screen.getByText(intent).closest<HTMLElement>(`.${messageBarClassNames.root}`)!
}

describe('CardWarningBars', () => {
  beforeEach(() => pinDate('2026-12-11T12:00:00Z'))

  it.each<[string, Intent, CardWarningDto, string]>([
    [
      '[AC P74-F04-balance-breakdown-08] a missed minimum with an open offer',
      'error',
      cardWarning({ kind: 'Overdue', date: '2026-11-30', amount: 5, minimumMissed: true, hasOpenOffer: true }),
      'Minimum not paid by 30 Nov: the provider can cancel your 0% offers and charge a late fee. Pay £5.00 now.',
    ],
    [
      '[AC P74-F04-balance-breakdown-08] a missed minimum with no open offer',
      'error',
      cardWarning({ kind: 'Overdue', date: '2026-11-30', amount: 5, minimumMissed: true }),
      'Minimum not paid by 30 Nov: the provider can charge a late fee. Pay £5.00 now.',
    ],
    [
      '[AC P74-F04-balance-breakdown-09] an overdue statement whose minimum was paid',
      'error',
      cardWarning({ kind: 'Overdue', amount: 108.24, hasOpenOffer: true }),
      "£108.24 wasn't paid by 30 Dec, so interest may be charged on it. Pay £108.24 now.",
    ],
    [
      '[AC P74-F04-balance-breakdown-07] a minimum at risk',
      'error',
      cardWarning({ kind: 'MinimumAtRisk', amount: 5, hasOpenOffer: true }),
      'Pay at least £5.00 by 30 Dec to keep your 0% offers.',
    ],
    [
      '[AC P74-F04-balance-breakdown-05] an offer that ended unpaid',
      'error',
      cardWarning({ kind: 'EndedUnpaid', ...OFFER }),
      'Ended unpaid: the 0% offer on Robert Dyas ended on 5 Feb 2027 with £97.94 owed. Interest may now be charged.',
    ],
    [
      'a statement due soon',
      'warning',
      cardWarning({ kind: 'DueSoon', year: 2026, month: 12 }),
      '£113.24 is due by 30 Dec for the December statement.',
    ],
    [
      'a statement due soon whose month is not known',
      'warning',
      cardWarning({ kind: 'DueSoon' }),
      '£113.24 is due by 30 Dec.',
    ],
    [
      '[AC P74-F04-balance-breakdown-04] an offer ending soon',
      'warning',
      cardWarning({ kind: 'EndingSoon', ...OFFER }),
      'Ending soon: the 0% offer on Robert Dyas ends on 5 Feb 2027 with £97.94 owed.',
    ],
  ])('%s is of %s severity, with its icon', (_case, intent, warning, text) => {
    render(<CardWarningBars warnings={[warning]} currency="GBP" />)

    const bar = within(screen.getByRole('status')).getByRole('group')
    expect(bar).toHaveTextContent(text)
    expect(iconOf(bar)).toBeTruthy()
    expect(iconOf(bar)).toBe(iconOf(fluentBarOf(intent)))
  })

  it('keeps the order the server gave', () => {
    const warnings = [
      cardWarning({ kind: 'Overdue', date: '2026-11-30', amount: 5 }),
      cardWarning({ kind: 'DueSoon', year: 2026, month: 12 }),
      cardWarning({ kind: 'EndingSoon', ...OFFER }),
    ]
    render(<CardWarningBars warnings={warnings} currency="GBP" />)

    expect(screen.getAllByRole('group').map((bar) => bar.textContent)).toEqual([
      expect.stringMatching(/^£5.00 wasn't paid/),
      expect.stringMatching(/^£113.24 is due/),
      expect.stringMatching(/^Ending soon/),
    ])
  })

  it('keeps its live region when there is nothing to say, so a later message is announced', () => {
    render(<CardWarningBars warnings={[]} currency="GBP" />)

    expect(screen.getByRole('status')).toBeEmptyDOMElement()
  })
})
