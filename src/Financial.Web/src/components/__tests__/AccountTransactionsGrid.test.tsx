import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { AccountTransactionDto, ExpenseDto, SettlementEntryDto } from '../../api/types'
import { fireEvent, render, screen, within } from '../../test/renderWithFluent'
import type { ShowLinkedRow } from '../../hooks/useAccountScreen'
import AccountTransactionsGrid from '../AccountTransactionsGrid'
import { accountTransactionRow } from '../../test/accountTransactionRow'
import { pinDate } from '../../test-utils/pinDate'

const ROWS: AccountTransactionDto[] = [
  accountTransactionRow({
    id: 'e1',
    kind: 'Expense',
    date: '2026-10-14',
    description: 'Tesco',
    categoryName: 'Groceries',
    amount: -42.1,
    roundUp: -0.9,
    canEdit: true,
  }),
  accountTransactionRow({ id: 'i1', kind: 'Income', date: '2026-10-12', description: 'October pay', counterpart: 'Salary', amount: 2500, canEdit: true }),
  accountTransactionRow({ id: 'c1', kind: 'CardCharge', date: '2026-10-10', description: 'Amazon', categoryName: 'Home', counterpart: 'Amex', amount: -60, canEdit: false }),
  accountTransactionRow({ id: 't1', kind: 'TransferOut', date: '2026-10-05', counterpart: 'Chase', amount: -200, canEdit: true }),
  accountTransactionRow({ id: 'a1', kind: 'Adjustment', date: '2026-10-01', description: 'Bank fee', amount: -1.5, canEdit: true }),
]

const EMPTY_MESSAGE = 'No transactions in October 2026.'

const AMAZON_ON_AMEX = { id: 'c1', creditCardId: 'card-1', creditCardName: 'BA Amex', paymentStatus: 'CreditCardCharge' } as ExpenseDto

const NO_ROW_ACTIONS = { onEdit: vi.fn(), onDelete: vi.fn(), onOpenStatement: vi.fn(), onOpenOperation: vi.fn(), onDeleteOperation: vi.fn(), accountIsActive: true }

function bodyRows() {
  const [, ...rows] = screen.getAllByRole('row')
  return rows
}

function shownDescriptions() {
  return bodyRows().map((row) => within(row).getAllByRole('cell')[1].textContent)
}

describe('AccountTransactionsGrid', () => {
  describe('a linked charge', () => {
    const showLinkedRow = vi.fn<ShowLinkedRow>()
    const grid = (transactions: AccountTransactionDto[], highlightedChargeId: string | null, isLoading = false) => (
      <AccountTransactionsGrid accountId="card-1" transactions={transactions} highlightedChargeId={highlightedChargeId} showLinkedRow={showLinkedRow} isLoading={isLoading} emptyMessage={EMPTY_MESSAGE} {...NO_ROW_ACTIONS} />
    )

    beforeEach(() => {
      showLinkedRow.mockReset()
    })

    it('[AC P74-F04-balance-breakdown-15] marks its row and brings it into view once it has loaded, then leaves the page alone', () => {
      const { rerender } = render(grid([], 'c1', true))
      expect(showLinkedRow).not.toHaveBeenCalled()

      rerender(grid(ROWS, 'c1'))

      const row = screen.getByRole('row', { current: true })
      expect(row).toHaveTextContent('Amazon')
      expect(showLinkedRow.mock.calls).toEqual([[row]])
      rerender(grid([...ROWS], 'c1'))
      expect(showLinkedRow).toHaveBeenCalledOnce()
    })

    it('brings the other charge into view when the address changes to it, as on Back', () => {
      const { rerender } = render(grid(ROWS, 'c1'))

      rerender(grid(ROWS, 'e1'))

      expect(showLinkedRow).toHaveBeenCalledTimes(2)
      expect(showLinkedRow.mock.lastCall?.[0]).toHaveTextContent('Tesco')
    })

    it.each([
      ['is no longer in the month', 'gone'],
      ['is not asked for', null],
    ])('marks no row and scrolls nowhere when the charge %s', (_, chargeId) => {
      render(grid(ROWS, chargeId))

      expect(bodyRows()).toHaveLength(ROWS.length)
      expect(screen.queryByRole('row', { current: true })).not.toBeInTheDocument()
      expect(showLinkedRow).not.toHaveBeenCalled()
    })
  })

  describe('0% offer tag', () => {
    const chargeRow = (offerEndDate: string | null) =>
      accountTransactionRow({
        id: 'c9',
        kind: 'Expense',
        date: '2026-10-04',
        description: 'Robert Dyas',
        amount: -102.94,
        canEdit: true,
        expense: { ...AMAZON_ON_AMEX, id: 'c9', offerEndDate },
      })

    it('shows "0% until 4 Feb 2027" next to a 0% charge\'s description', () => {
      render(<AccountTransactionsGrid accountId="card-1" transactions={[chargeRow('2027-02-04')]} emptyMessage={EMPTY_MESSAGE} {...NO_ROW_ACTIONS} />)

      expect(shownDescriptions()).toEqual(['Description:Robert Dyas0% until 4 Feb 2027'])
    })

    it('shows no tag on a charge without an offer', () => {
      render(<AccountTransactionsGrid accountId="card-1" transactions={[chargeRow(null)]} emptyMessage={EMPTY_MESSAGE} {...NO_ROW_ACTIONS} />)

      expect(shownDescriptions()).toEqual(['Description:Robert Dyas'])
    })
  })

  describe('pending charges', () => {
    const chargeRow = (id: string, description: string, fields: Partial<ExpenseDto>, canEdit = true) =>
      accountTransactionRow({
        id,
        kind: 'CardCharge',
        date: '2026-10-04',
        description,
        amount: -50,
        canEdit,
        expense: { ...AMAZON_ON_AMEX, id, offerEndDate: null, isPending: false, ...fields },
      })
    const TRAIN = chargeRow('c1', 'Train', { isPending: true })
    const PAID_HOTEL = chargeRow('c2', 'Hotel', { isPending: true, offerEndDate: '2027-02-04' }, false)
    const LUNCH = chargeRow('c3', 'Lunch', {})

    function renderCharges(props: { accountIsActive?: boolean; confirmingChargeId?: string } = {}) {
      const onConfirmCharge = vi.fn<(chargeId: string) => void>()
      render(
        <AccountTransactionsGrid
          accountId="card-1"
          transactions={[TRAIN, PAID_HOTEL, LUNCH]}
          emptyMessage={EMPTY_MESSAGE}
          {...NO_ROW_ACTIONS}
          onMove={vi.fn()}
          onConfirmCharge={onConfirmCharge}
          {...props}
        />,
      )
      return { onConfirmCharge }
    }

    const confirmButtons = () => screen.queryAllByRole('button', { name: /^Confirm/ })

    it('[AC P76-F02-pending-status-04] tags pending charges, next to the 0% tag when there is one', () => {
      renderCharges()

      expect(shownDescriptions()).toEqual(['Description:TrainPending', 'Description:HotelPending0% until 4 Feb 2027', 'Description:Lunch'])
    })

    it('[AC P76-F02-pending-status-05] puts Confirm first on pending rows only, also on a paid statement', () => {
      const { onConfirmCharge } = renderCharges()
      const [train] = bodyRows()

      expect(confirmButtons().map((button) => button.getAttribute('aria-label'))).toEqual([
        'Confirm card charge Train, 04/10/2026',
        'Confirm card charge Hotel, 04/10/2026',
      ])
      expect(within(train).getAllByRole('button')[0]).toBe(confirmButtons()[0])
      fireEvent.click(confirmButtons()[1])
      expect(onConfirmCharge.mock.calls).toEqual([['c2']])
    })

    it('[AC P76-F02-pending-status-16] offers no Confirm on an inactive card', () => {
      renderCharges({ accountIsActive: false })

      expect(shownDescriptions()[0]).toBe('Description:TrainPending')
      expect(confirmButtons()).toEqual([])
    })

    it('shows the running confirm and holds the others back', () => {
      const { onConfirmCharge } = renderCharges({ confirmingChargeId: 'c1' })
      const [running, other] = confirmButtons()

      expect(running).toHaveAccessibleName('Confirming card charge Train, 04/10/2026')
      expect(other).toHaveAccessibleName('Confirm card charge Hotel, 04/10/2026')
      expect(other).toHaveAccessibleDescription('Another charge is being confirmed.')
      fireEvent.click(running)
      fireEvent.click(other)
      expect(onConfirmCharge).not.toHaveBeenCalled()
    })
  })

  describe('refund applications', () => {
    const refundRow = (status: string | null, notApplied = 0) =>
      accountTransactionRow({
        id: 'r1',
        kind: 'CardRefund',
        date: '2026-12-15',
        description: 'Wayfair',
        amount: 80,
        expense: { ...AMAZON_ON_AMEX, id: 'r1', offerEndDate: null, isPending: false },
        refund: status === null ? null : { status, notApplied },
      })
    const renderRefund = (row: AccountTransactionDto, accountIsActive = true) => {
      const onApplyRefund = vi.fn()
      render(
        <AccountTransactionsGrid accountId="card-1" transactions={[row]} emptyMessage={EMPTY_MESSAGE} {...NO_ROW_ACTIONS} accountIsActive={accountIsActive} onMove={vi.fn()} onApplyRefund={onApplyRefund} />,
      )
      return onApplyRefund
    }
    const applyButton = () => screen.queryByRole('button', { name: 'Apply refund Wayfair, 15/12/2026' })

    it.each([
      ['NotDecided', 0, 'Not decided'],
      ['Applied', 0, 'Applied'],
      ['PartlyApplied', 5, 'Partly applied (£5.00 not applied)'],
      ['NotApplied', 80, 'Not applied'],
      ['Check', 0, 'Check refund'],
    ])('shows a %s refund as text next to its description', (status, notApplied, text) => {
      renderRefund(refundRow(status, notApplied))

      expect(shownDescriptions()).toEqual([`Description:Wayfair${text}`])
    })

    it('[AC P74-F05-refund-applications-07] offers Apply refund first among the row actions', () => {
      const row = refundRow('Applied')
      const onApplyRefund = renderRefund(row)

      expect(within(bodyRows()[0]).getAllByRole('button').map((button) => button.getAttribute('aria-label'))).toEqual([
        'Apply refund Wayfair, 15/12/2026',
        'Move refund Wayfair, 15/12/2026 to a later statement',
        'Edit refund Wayfair, 15/12/2026',
        'Delete refund Wayfair, 15/12/2026',
      ])
      fireEvent.click(applyButton()!)
      expect(onApplyRefund.mock.calls).toEqual([[row, applyButton()]])
    })

    it('[AC P74-F05-refund-applications-08] shows no status and no action on a refund that cannot be applied', () => {
      renderRefund(refundRow(null))

      expect(shownDescriptions()).toEqual(['Description:Wayfair'])
      expect(applyButton()).not.toBeInTheDocument()
    })

    it.each([
      ['blocks Apply refund, saying why, on an undecided refund', 'NotDecided', 'This account is inactive, so its rows cannot be changed.', 0],
      ['still opens a decided refund, so its choice can be removed', 'NotApplied', '', 1],
    ])('on an inactive card %s', (_, status, reason, timesOpened) => {
      const onApplyRefund = renderRefund(refundRow(status), false)

      fireEvent.click(applyButton()!)

      expect(applyButton()).toHaveAccessibleDescription(reason)
      expect(onApplyRefund).toHaveBeenCalledTimes(timesOpened)
    })
  })

  describe('a credit refund row', () => {
    const CREDIT_REFUND = accountTransactionRow({ id: 'cr1', kind: 'CardCreditRefund', date: '2026-10-15', description: 'BA Amex credit refund', amount: -35, canEdit: false })

    it('[AC P60-F15-card-refunds-and-credit-05] offers only Delete on an active screen account', () => {
      const onDelete = vi.fn()
      render(<AccountTransactionsGrid accountId="card-1" transactions={[CREDIT_REFUND]} emptyMessage={EMPTY_MESSAGE} {...NO_ROW_ACTIONS} onDelete={onDelete} onMove={vi.fn()} />)

      const [row] = bodyRows()
      const edit = within(row).getByRole('button', { name: /^Edit credit refund\b/ })
      expect(edit).toHaveAttribute('aria-disabled', 'true')
      expect(edit).toHaveAccessibleDescription('A credit refund cannot be edited. Delete it and refund the credit again.')
      expect(within(row).queryByRole('button', { name: /^Move\b/ })).not.toBeInTheDocument()
      fireEvent.click(within(row).getByRole('button', { name: /^Delete credit refund\b/ }))
      expect(onDelete).toHaveBeenCalledWith(CREDIT_REFUND)
    })

    it('sends the bank copy of a card charge to its card', () => {
      const charge = accountTransactionRow({ id: 'c1', kind: 'CardCharge', date: '2026-10-10', description: 'Amazon', amount: -60, canEdit: false, expense: AMAZON_ON_AMEX })
      render(<AccountTransactionsGrid accountId="bank-1" transactions={[charge]} emptyMessage={EMPTY_MESSAGE} {...NO_ROW_ACTIONS} />)

      for (const button of within(bodyRows()[0]).getAllByRole('button')) {
        expect(button).toHaveAttribute('aria-disabled', 'true')
        expect(button).toHaveAccessibleDescription('Its BA Amex statement is paid. Unmark it on the BA Amex account to change it.')
      }
    })

    it('blocks both actions, saying why, when the screen account is inactive', () => {
      render(<AccountTransactionsGrid accountId="card-1" transactions={[CREDIT_REFUND]} emptyMessage={EMPTY_MESSAGE} {...NO_ROW_ACTIONS} accountIsActive={false} />)

      for (const button of within(bodyRows()[0]).getAllByRole('button')) {
        expect(button).toHaveAttribute('aria-disabled', 'true')
        expect(button).toHaveAccessibleDescription('This account is inactive, so its rows cannot be changed.')
      }
    })

    it('opens a charge on a paid statement for editing, blocking delete and move until the statement is unmarked', () => {
      const charge = accountTransactionRow({
        id: 'c1', kind: 'CardCharge', date: '2026-10-10', description: 'Amazon', amount: -60, canEdit: true,
        expense: { ...AMAZON_ON_AMEX, paymentStatus: 'CreditCardStatementPaid' },
      })
      const onEdit = vi.fn()
      render(<AccountTransactionsGrid accountId="card-1" transactions={[charge]} emptyMessage={EMPTY_MESSAGE} {...NO_ROW_ACTIONS} onEdit={onEdit} onMove={vi.fn()} />)

      const [edit, remove] = within(bodyRows()[0]).getAllByRole('button')
      fireEvent.click(edit)
      expect(edit).toHaveAccessibleName('Edit card charge Amazon, 10/10/2026')
      expect(onEdit).toHaveBeenCalledWith(charge, edit)
      expect(remove).toHaveAttribute('aria-disabled', 'true')
      expect(remove).toHaveAccessibleDescription('Its card statement is paid. Unmark the statement to delete it.')
      expect(within(bodyRows()[0]).queryByRole('button', { name: /^Move\b/ })).not.toBeInTheDocument()
    })
  })

  describe('Settlement columns', () => {
    const entryRow = (id: string, amount: number, currency: string, settlement: Partial<SettlementEntryDto>) =>
      accountTransactionRow({
        id,
        kind: 'SettlementEntry',
        date: '2026-10-10',
        description: id,
        amount,
        currency,
        settlement: {
          id,
          accountId: 'mae',
          date: '2026-10-10',
          description: id,
          note: '',
          paidBy: 'You',
          currency,
          amount: Math.abs(amount),
          convertedCurrency: null,
          convertedValue: null,
          warning: null,
          ...settlement,
        },
      })
    const ENTRIES = [
      entryRow('Farmácia', 150, 'BRL', { convertedCurrency: 'GBP', convertedValue: 21.5, note: 'metade' }),
      entryRow('Taxa', -80, 'GBP', { paidBy: 'Other', convertedCurrency: 'BRL', convertedValue: null }),
    ]
    const renderSettlement = (transactions = ENTRIES, showsConverted = true) =>
      render(<AccountTransactionsGrid accountId="mae" columns="settlement" otherParticipant="Mãe" showsConverted={showsConverted} transactions={transactions} emptyMessage={EMPTY_MESSAGE} {...NO_ROW_ACTIONS} />)

    it('[AC P60-F12-settlement-screen-03] shows each entry with who paid, its amount in its own currency, the converted value or a dash, and the note', () => {
      renderSettlement()

      expect(screen.getAllByRole('columnheader').map((header) => header.textContent)).toEqual(['Date', 'Description', 'Paid by', 'Amount', 'Converted', 'Note', ''])
      const paidByYou = bodyRows().find((row) => within(row).queryByText('Farmácia')) as HTMLElement
      const paidByOther = bodyRows().find((row) => within(row).queryByText('Taxa')) as HTMLElement
      expect(within(paidByYou).getByText('You')).toBeInTheDocument()
      expect(within(paidByYou).getByText('R$150.00').closest('td')).toHaveClass('data-table__col--numeric')
      expect(within(paidByYou).getByText('£21.50').closest('td')).toHaveClass('data-table__col--numeric')
      expect(within(paidByYou).getByText('metade')).toBeInTheDocument()
      expect(within(paidByOther).getByText('Mãe')).toBeInTheDocument()
      expect(within(paidByOther).getByText('£80.00')).toBeInTheDocument()
      expect(within(paidByOther).getByText('—')).toBeInTheDocument()
    })

    it('sorts by note, putting entries with no note last', () => {
      renderSettlement([
        entryRow('Padaria', 10, 'BRL', { note: 'pão' }),
        entryRow('Taxa', 20, 'BRL', { note: '' }),
        entryRow('Farmácia', 30, 'BRL', { note: 'metade' }),
      ])

      fireEvent.click(screen.getByRole('button', { name: 'Note' }))

      expect(shownDescriptions()).toEqual([
        'Description:Farmácia',
        'Description:Padaria',
        'Description:Taxa',
      ])
    })

    it('[AC P60-F12-settlement-screen-03] hides the Converted column on a one-currency account', () => {
      renderSettlement([entryRow('Taxa', 80, 'GBP', {})], false)

      expect(screen.getAllByRole('columnheader').map((header) => header.textContent)).toEqual(['Date', 'Description', 'Paid by', 'Amount', 'Note', ''])
      expect(screen.queryByText('—')).not.toBeInTheDocument()
    })

    it('offers Edit and Delete on an entry row', () => {
      renderSettlement()

      expect(screen.getAllByRole('button', { name: /^Edit entry\b/ })).toHaveLength(2)
      expect(screen.getAllByRole('button', { name: /^Delete entry\b/ })).toHaveLength(2)
    })

    it.each([
      ['Paid by', 'Taxa'],
      ['Amount', 'Taxa'],
      ['Converted', 'Farmácia'],
      ['Note', 'Farmácia'],
    ])('sorts ascending by %s, putting %s first', (header, firstDescription) => {
      renderSettlement()

      fireEvent.click(screen.getByRole('button', { name: header }))

      expect(within(bodyRows()[0]).getByText(firstDescription)).toBeInTheDocument()
    })

    describe('a planned entry', () => {
      const datedRow = (id: string, date: string) => ({ ...entryRow(id, 25, 'GBP', { date }), date })
      const rowOf = (description: string) => bodyRows().find((row) => within(row).queryByText(description)) as HTMLElement

      it('[AC P63-F03-settlement-planned-badge-01] marks an entry dated after today as Planned in text, and no entry dated today or earlier', () => {
        pinDate('2026-11-07T12:00:00+00:00')

        renderSettlement([datedRow('Pocket money', '2026-12-01'), datedRow('Trainers', '2026-11-07'), datedRow('Lunch', '2026-11-01')], false)

        expect(within(rowOf('Pocket money')).getByText('Planned')).toBeInTheDocument()
        expect(within(rowOf('Trainers')).queryByText('Planned')).not.toBeInTheDocument()
        expect(within(rowOf('Lunch')).queryByText('Planned')).not.toBeInTheDocument()
      })

      it('[AC P63-F03-settlement-planned-badge-02] drops the badge once the entry date arrives', () => {
        pinDate('2026-12-01T09:00:00+00:00')

        renderSettlement([datedRow('Pocket money', '2026-12-01')], false)

        expect(screen.queryByText('Planned')).not.toBeInTheDocument()
      })

      it('[AC P63-F03-settlement-planned-badge-03] offers Edit and Delete on a planned entry', () => {
        pinDate('2026-11-07T12:00:00+00:00')

        renderSettlement([datedRow('Pocket money', '2026-12-01')], false)

        expect(within(rowOf('Pocket money')).getByRole('button', { name: /^Edit entry\b/ })).toBeInTheDocument()
        expect(within(rowOf('Pocket money')).getByRole('button', { name: /^Delete entry\b/ })).toBeInTheDocument()
      })

      it('[AC P63-F03-settlement-planned-badge-04] shows no badge on a future-dated expense in an account grid', () => {
        pinDate('2026-11-07T12:00:00+00:00')
        const futureExpense = accountTransactionRow({ id: 'x1', kind: 'Expense', date: '2026-12-01', description: 'Insurance', amount: -40, canEdit: true })

        render(<AccountTransactionsGrid accountId="bank-1" transactions={[futureExpense]} emptyMessage={EMPTY_MESSAGE} {...NO_ROW_ACTIONS} />)

        expect(screen.getByText('Insurance')).toBeInTheDocument()
        expect(screen.queryByText('Planned')).not.toBeInTheDocument()
      })
    })

    it('spans the message across the Settlement columns when the month has no entries', () => {
      renderSettlement([])

      expect(screen.getByText(EMPTY_MESSAGE)).toHaveAttribute('colspan', '7')
    })
  })

  it('shows pot movements as date, pot, description and amount, with edit and delete only on legacy rows', () => {
    render(
      <AccountTransactionsGrid accountId="bank-1"
        columns="pots"
        transactions={[
          accountTransactionRow({ id: 'm1', kind: 'PotTransaction', date: '2026-10-05', description: 'Boots', counterpart: 'Trips', amount: -20, canEdit: true }),
          accountTransactionRow({ id: 'm2', kind: 'PotTransaction', date: '2026-10-04', description: 'Bonus', counterpart: 'Home', amount: 30, canEdit: false }),
        ]}
        emptyMessage={EMPTY_MESSAGE}
        {...NO_ROW_ACTIONS}
      />,
    )

    expect(screen.getAllByRole('columnheader').map((header) => header.textContent)).toEqual(['Date', 'Pot', 'Description', 'Amount', ''])
    const [legacyRow, linkedRow] = bodyRows()
    expect(within(legacyRow).getByRole('button', { name: /^Edit pot transaction\b/ })).toBeInTheDocument()
    expect(within(legacyRow).getByRole('button', { name: /^Delete pot transaction\b/ })).toBeInTheDocument()
    expect(within(legacyRow).getByText('Trips')).toBeInTheDocument()
    expect(within(legacyRow).getByText('-20.00')).toBeInTheDocument()
    expect(within(linkedRow).getByRole('button', { name: 'Edit pot transaction Bonus, Home, 04/10/2026' })).toHaveAccessibleDescription('This row cannot be changed here.')
  })

  it('spans the message across the pot columns when there are no movements', () => {
    render(<AccountTransactionsGrid accountId="bank-1" columns="pots" transactions={[]} emptyMessage={EMPTY_MESSAGE} {...NO_ROW_ACTIONS} />)

    expect(screen.getByText(EMPTY_MESSAGE)).toHaveAttribute('colspan', '5')
  })

  it.each([
    ['Description', 'data-table__col--text'],
    ['Category', 'data-table__col--text-long'],
    ['Counterpart', 'data-table__col--text-short'],
  ])('gives the %s header and cells the same share of the free width', (header, className) => {
    render(<AccountTransactionsGrid accountId="bank-1" transactions={ROWS} emptyMessage={EMPTY_MESSAGE} {...NO_ROW_ACTIONS} />)

    const columnHeader = screen.getByRole<HTMLTableCellElement>('columnheader', { name: new RegExp(`^${header}`) })
    expect(columnHeader).toHaveClass(className)
    bodyRows().forEach((row) => expect(within(row).getAllByRole('cell')[columnHeader.cellIndex]).toHaveClass(className))
  })

  it('[AC P60-F05-bank-account-screen-04] shows signed, right-aligned amounts and a separate round-up column', () => {
    render(<AccountTransactionsGrid accountId="bank-1" showsRoundUp transactions={ROWS} emptyMessage={EMPTY_MESSAGE} {...NO_ROW_ACTIONS} />)

    const expenseRow = bodyRows()[0]
    const amountCell = within(expenseRow).getByText('-42.10').closest('td')
    const roundUpCell = within(expenseRow).getByText('-0.90').closest('td')
    expect(amountCell).toHaveClass('data-table__col--numeric')
    expect(roundUpCell).toHaveClass('data-table__col--numeric')
    expect(within(bodyRows()[1]).getByText('+2,500.00').closest('td')).toHaveClass('data-table__col--numeric')
    expect(screen.getByRole('columnheader', { name: 'Amount' })).toHaveClass('data-table__col--numeric')
  })

  it('[AC P65-F03-cashback-web-04] adds a right-aligned Cashback column for a bank', () => {
    const rows = ROWS.map((row, index) => (index === 0 ? { ...row, cashback: 0.84 } : row))
    render(<AccountTransactionsGrid accountId="bank-1" showsCashback transactions={rows} emptyMessage={EMPTY_MESSAGE} {...NO_ROW_ACTIONS} />)

    expect(screen.getByRole('columnheader', { name: 'Cashback' })).toHaveClass('data-table__col--numeric')
    expect(within(bodyRows()[0]).getByText('0.84').closest('td')).toHaveClass('data-table__col--numeric')
  })

  it('shows no Round-up or Cashback column for an account that supports neither', () => {
    render(<AccountTransactionsGrid accountId="savings-1" transactions={ROWS} emptyMessage={EMPTY_MESSAGE} {...NO_ROW_ACTIONS} />)

    expect(screen.queryByRole('columnheader', { name: /^Round-up/ })).not.toBeInTheDocument()
    expect(screen.queryByRole('columnheader', { name: 'Cashback' })).not.toBeInTheDocument()
  })

  it('marks the missing round-up and cashback of a row with neither', () => {
    render(<AccountTransactionsGrid accountId="bank-1" showsRoundUp showsCashback transactions={ROWS} emptyMessage={EMPTY_MESSAGE} {...NO_ROW_ACTIONS} />)

    const incomeCells = within(bodyRows()[1]).getAllByRole('cell')
    expect([incomeCells[6].textContent, incomeCells[7].textContent]).toEqual(['Round-up:—', 'Cashback:—'])
  })

  it('lets the table take focus without adding it to the tab order', () => {
    render(<AccountTransactionsGrid accountId="bank-1" transactions={ROWS} emptyMessage={EMPTY_MESSAGE} {...NO_ROW_ACTIONS} />)

    expect(screen.getByRole('table', { name: 'Transactions' })).toHaveAttribute('tabindex', '-1')
  })

  it('labels each kind and shows the date, category and counterpart', () => {
    render(<AccountTransactionsGrid accountId="bank-1" transactions={ROWS} emptyMessage={EMPTY_MESSAGE} {...NO_ROW_ACTIONS} />)

    expect(bodyRows().map((row) => within(row).getAllByRole('cell')[2].textContent)).toEqual([
      'Type:Expense',
      'Type:Income',
      'Type:Card charge',
      'Type:Transfer out',
      'Type:Balance adjustment',
    ])
    const cardRow = bodyRows()[2]
    expect(within(cardRow).getByText('10/10/2026')).toBeInTheDocument()
    expect(within(cardRow).getByText('Home')).toBeInTheDocument()
    expect(within(cardRow).getByText('Amex')).toBeInTheDocument()
  })

  it('lists the newest rows first and sorts by a column on request', () => {
    render(<AccountTransactionsGrid accountId="bank-1" transactions={[...ROWS].reverse()} emptyMessage={EMPTY_MESSAGE} {...NO_ROW_ACTIONS} />)

    expect(within(bodyRows()[0]).getByText('14/10/2026')).toBeInTheDocument()

    fireEvent.click(screen.getByRole('button', { name: 'Amount' }))

    expect(within(bodyRows()[0]).getByText('-200.00')).toBeInTheDocument()
    expect(within(bodyRows()[4]).getByText('+2,500.00')).toBeInTheDocument()
  })

  it('shows the empty message when the month has no rows', () => {
    render(<AccountTransactionsGrid accountId="bank-1" transactions={[]} emptyMessage={EMPTY_MESSAGE} {...NO_ROW_ACTIONS} />)

    expect(screen.getByText(EMPTY_MESSAGE)).toBeInTheDocument()
  })

  it('shows a skeleton instead of data while loading', () => {
    render(<AccountTransactionsGrid accountId="bank-1" transactions={ROWS} isLoading emptyMessage={EMPTY_MESSAGE} {...NO_ROW_ACTIONS} />)

    expect(screen.getByLabelText('Loading transactions')).toBeInTheDocument()
    expect(screen.queryByText('Tesco')).not.toBeInTheDocument()
  })

  it('puts Edit and Delete in a trailing cell of every row, blocking them on a read-only row', () => {
    const onEdit = vi.fn()
    const onDelete = vi.fn()
    render(<AccountTransactionsGrid accountId="bank-1" transactions={ROWS} emptyMessage={EMPTY_MESSAGE} {...NO_ROW_ACTIONS} onEdit={onEdit} onDelete={onDelete} />)

    const expenseCells = within(bodyRows()[0]).getAllByRole('cell')
    const editExpense = within(expenseCells[expenseCells.length - 1]).getByRole('button', { name: /^Edit expense\b/ })
    fireEvent.click(editExpense)
    fireEvent.click(within(bodyRows()[3]).getByRole('button', { name: /^Delete transfer\b/ }))

    expect(onEdit).toHaveBeenCalledWith(ROWS[0], editExpense)
    expect(onDelete).toHaveBeenCalledWith(ROWS[3])
    expect(within(bodyRows()[1]).getByRole('button', { name: /^Edit income\b/ })).toBeInTheDocument()
    expect(within(bodyRows()[4]).getByRole('button', { name: /^Delete balance adjustment\b/ })).toBeInTheDocument()
    const [paidEdit, paidDelete] = within(bodyRows()[2]).getAllByRole('button')
    expect(paidEdit).toHaveAttribute('aria-disabled', 'true')
    expect(paidDelete).toHaveAttribute('aria-disabled', 'true')
    fireEvent.click(paidEdit)
    expect(onEdit).toHaveBeenCalledTimes(1)
  })

  it('disables Edit, but not Delete, while editing is unavailable', () => {
    render(<AccountTransactionsGrid accountId="bank-1" transactions={ROWS} emptyMessage={EMPTY_MESSAGE} isEditDisabled={() => true} {...NO_ROW_ACTIONS} />)

    expect(within(bodyRows()[0]).getByRole('button', { name: /^Edit expense\b/ })).toBeDisabled()
    expect(within(bodyRows()[0]).getByRole('button', { name: /^Delete expense\b/ })).toBeEnabled()
  })

  it('labels the date column as asked and card payments by their kind', () => {
    render(
      <AccountTransactionsGrid accountId="bank-1"
        transactions={[accountTransactionRow({ id: 'p1', kind: 'CardPayment', date: '2026-10-12', counterpart: 'Barclays', amount: 480, canEdit: false })]}
        emptyMessage={EMPTY_MESSAGE}
        dateHeader="Purchased"
        {...NO_ROW_ACTIONS}
      />,
    )

    expect(screen.getByRole('columnheader', { name: /^Purchased/ })).toBeInTheDocument()
    expect(screen.getByText('Card payment')).toBeInTheDocument()
    expect(within(bodyRows()[0]).getByRole('button', { name: /^Edit card payment\b/ })).toHaveAccessibleDescription('This row cannot be changed here.')
  })

  it('[AC P60-F08-statement-payment-and-card-screen-02] opens the statement a card payment row paid from its Edit icon and says where to delete it', () => {
    const onOpenStatement = vi.fn()
    render(
      <AccountTransactionsGrid accountId="bank-1"
        transactions={[
          accountTransactionRow({
            id: 'p1',
            kind: 'CardPayment',
            date: '2026-11-12',
            description: 'Platinum Visa 6007 payment – Oct 2026 statement',
            counterpart: 'Platinum Visa 6007',
            amount: -512.3,
            canEdit: false,
            statement: { accountId: 'visa-id', year: 2026, month: 10 },
          }),
          accountTransactionRow({ id: 'p2', kind: 'CardPayment', date: '2026-11-02', counterpart: 'Amex', amount: -20, canEdit: false }),
        ]}
        emptyMessage={EMPTY_MESSAGE}
        {...NO_ROW_ACTIONS}
        onOpenStatement={onOpenStatement}
      />,
    )

    const [paid, unlinked] = bodyRows()
    expect(screen.queryByRole('link')).not.toBeInTheDocument()
    expect(within(unlinked).getByRole('button', { name: /^Delete card payment\b/ })).toHaveAttribute('aria-disabled', 'true')
    const name = 'card payment Platinum Visa 6007 payment – Oct 2026 statement, 12/11/2026'
    fireEvent.click(within(paid).getByRole('button', { name: `Edit ${name}` }))
    expect(onOpenStatement).toHaveBeenCalledWith('/cashflow/accounts/visa-id?month=2026-10&tab=statements')
    const remove = within(paid).getByRole('button', { name: `Delete ${name}` })
    expect(remove).toHaveAttribute('aria-disabled', 'true')
    expect(remove).toHaveAccessibleDescription('Unmark the statement to remove this payment.')
  })

  it('offers Move beside Edit and Delete on an editable card charge only, blocking the read-only rows', () => {
    const onMove = vi.fn()
    render(
      <AccountTransactionsGrid accountId="bank-1"
        transactions={[
          accountTransactionRow({ id: 'c1', kind: 'CardCharge', date: '2026-10-10', description: 'Taxi', amount: -30, canEdit: true }),
          accountTransactionRow({ id: 'c2', kind: 'CardCharge', date: '2026-10-09', description: 'Paid lunch', amount: -7, canEdit: false }),
          accountTransactionRow({ id: 'p1', kind: 'CardPayment', date: '2026-10-08', amount: 40, canEdit: false }),
        ]}
        emptyMessage={EMPTY_MESSAGE}
        {...NO_ROW_ACTIONS}
        onMove={onMove}
      />,
    )

    const [taxi, paidLunch, payment] = bodyRows()
    expect(within(taxi).getAllByRole('button').map((button) => button.getAttribute('aria-label'))).toEqual([
      'Move card charge Taxi, 10/10/2026 to a later statement',
      'Edit card charge Taxi, 10/10/2026',
      'Delete card charge Taxi, 10/10/2026',
    ])
    expect(within(paidLunch).getAllByRole('button').map((button) => button.getAttribute('aria-label'))).toEqual([
      'Edit card charge Paid lunch, 09/10/2026',
      'Delete card charge Paid lunch, 09/10/2026',
    ])
    expect(within(payment).queryByRole('button', { name: /^Move\b/ })).not.toBeInTheDocument()

    fireEvent.click(within(taxi).getByRole('button', { name: /^Move card charge\b.* to a later statement$/ }))
    expect(onMove).toHaveBeenCalledWith(expect.objectContaining({ id: 'c1' }), expect.any(HTMLButtonElement))
  })

  describe('linked rows', () => {
    const OPERATION = { operationId: 'op1', kind: 'Deposit', potsAccountId: 'pots-1', year: 2026, month: 10, incomeId: null }
    const linkedExpense = (incomeId: string | null) =>
      accountTransactionRow({ id: 'e1', kind: 'Expense', date: '2026-10-10', description: 'Deposit to Reserva', amount: -90, canEdit: false, operation: { ...OPERATION, incomeId } })
    const potLine = (amount: number, incomeId: string | null = null, description = 'Deposit to Reserva', kind = 'Deposit') =>
      accountTransactionRow({ id: 'm1', kind: 'PotTransaction', date: '2026-10-10', description, counterpart: 'Home', amount, canEdit: false, operation: { ...OPERATION, incomeId, kind } })

    it('disables a linked row, but not a card payment, while editing is unavailable', () => {
      const payment = accountTransactionRow({
        id: 'p1',
        kind: 'CardPayment',
        date: '2026-10-12',
        description: 'Platinum Visa 6007 payment – Oct 2026 statement',
        amount: -512.3,
        canEdit: false,
        statement: { accountId: 'visa-id', year: 2026, month: 10 },
      })
      render(<AccountTransactionsGrid accountId="bank-1" transactions={[linkedExpense(null), payment]} emptyMessage={EMPTY_MESSAGE} isEditDisabled={() => true} {...NO_ROW_ACTIONS} />)

      expect(screen.getByRole('button', { name: /^Edit deposit Deposit to Reserva\b/ })).toBeDisabled()
      expect(screen.getByRole('button', { name: /^Edit card payment\b/ })).toBeEnabled()
    })

    function renderLinked(accountId: string, row: AccountTransactionDto) {
      const handlers = { onOpenOperation: vi.fn(), onDeleteOperation: vi.fn() }
      render(<AccountTransactionsGrid accountId={accountId} transactions={[row]} emptyMessage={EMPTY_MESSAGE} {...NO_ROW_ACTIONS} {...handlers} />)
      return handlers
    }

    it('opens a linked bank row from its Edit icon and says its operation is deleted from the pots account', () => {
      const { onOpenOperation, onDeleteOperation } = renderLinked('bank-1', linkedExpense(null))

      expect(screen.queryByRole('link')).not.toBeInTheDocument()
      const edit = screen.getByRole('button', { name: 'Edit deposit Deposit to Reserva, 10/10/2026' })
      fireEvent.click(edit)
      expect(onOpenOperation).toHaveBeenCalledWith(expect.objectContaining({ operationId: 'op1' }), edit)
      const remove = screen.getByRole('button', { name: 'Delete deposit Deposit to Reserva, 10/10/2026' })
      fireEvent.click(remove)
      expect(remove).toHaveAccessibleDescription('Delete it from the pots account.')
      expect(onDeleteOperation).not.toHaveBeenCalled()
    })

    it("names each linked row by its operation's kind, whatever the row's sign", () => {
      const withdrawal = { ...OPERATION, kind: 'Withdrawal' }
      const spend = accountTransactionRow({ id: 'e1', kind: 'Expense', date: '2026-10-10', description: 'Boots', amount: -50, canEdit: false, operation: withdrawal })
      const inflow = accountTransactionRow({ id: 'e2', kind: 'Expense', date: '2026-10-10', description: 'From Reserva', amount: 50, canEdit: false, operation: withdrawal })
      const deposit = accountTransactionRow({ id: 'e3', kind: 'Expense', date: '2026-10-10', description: 'Deposit to Reserva', amount: -90, canEdit: false, operation: { ...OPERATION, operationId: 'op2' } })
      render(<AccountTransactionsGrid accountId="bank-1" transactions={[spend, inflow, deposit]} emptyMessage={EMPTY_MESSAGE} {...NO_ROW_ACTIONS} onOpenOperation={vi.fn()} onDeleteOperation={vi.fn()} />)

      for (const description of ['Boots', 'From Reserva']) {
        expect(screen.getByRole('button', { name: `Edit withdrawal ${description}, 10/10/2026` })).toBeInTheDocument()
        expect(screen.getByRole('button', { name: `Delete withdrawal ${description}, 10/10/2026` })).toBeInTheDocument()
      }
      expect(screen.getByRole('button', { name: 'Edit deposit Deposit to Reserva, 10/10/2026' })).toBeInTheDocument()
    })

    it.each([
      [30, 'Deposit', 'deposit'],
      [-30, 'Withdrawal', 'withdrawal'],
    ])('deletes the whole operation of a Pots line of %d of a %s as a %s', (amount, kind, noun) => {
      const { onDeleteOperation } = renderLinked('pots-1', potLine(amount, null, 'Deposit to Reserva', kind))

      fireEvent.click(screen.getByRole('button', { name: `Delete ${noun} Deposit to Reserva, Home, 10/10/2026` }))

      expect(onDeleteOperation).toHaveBeenCalledWith(expect.objectContaining({ operationId: 'op1' }), noun)
    })

    it("names a Pots line of an income's deposit with no description and sends its delete to the income", () => {
      const { onDeleteOperation } = renderLinked('pots-1', potLine(30, 'i1', ''))

      expect(screen.getByText('Deposit from an income')).toBeInTheDocument()
      expect(screen.getByRole('button', { name: 'Edit deposit Deposit from an income, Home, 10/10/2026' })).toBeEnabled()
      const remove = screen.getByRole('button', { name: 'Delete deposit Deposit from an income, Home, 10/10/2026' })
      fireEvent.click(remove)
      expect(remove).toHaveAccessibleDescription('Delete the income to remove this deposit.')
      expect(onDeleteOperation).not.toHaveBeenCalled()
    })
  })

  describe('older split income rows', () => {
    const movement = { id: 'm1', bucketId: 'p1', bucketName: 'Home', amount: 30, date: '2026-10-04', description: 'Salary', incomeId: 'i1', splitLineCount: 1 }
    const olderLine = accountTransactionRow({ id: 'm1', kind: 'PotTransaction', date: '2026-10-04', description: 'Salary', counterpart: 'Home', amount: 30, canEdit: false, movement })

    it('blocks both icons on an older split income line, saying to change it from the income', () => {
      render(<AccountTransactionsGrid accountId="pots-1" columns="pots" transactions={[olderLine]} emptyMessage={EMPTY_MESSAGE} {...NO_ROW_ACTIONS} />)

      const edit = within(bodyRows()[0]).getByRole('button', { name: 'Edit pot transaction Salary, Home, 04/10/2026' })
      expect(edit).toHaveAttribute('aria-disabled', 'true')
      expect(edit).toHaveAccessibleDescription('Edit from the income.')
      const remove = within(bodyRows()[0]).getByRole('button', { name: 'Delete pot transaction Salary, Home, 04/10/2026' })
      expect(remove).toHaveAccessibleDescription('Delete the income to remove this deposit.')
      expect(screen.queryByText('Edit from the income')).not.toBeInTheDocument()
    })
  })

  it('offers no Move on a bank expense', () => {
    render(
      <AccountTransactionsGrid accountId="bank-1"
        transactions={[accountTransactionRow({ id: 'e1', kind: 'Expense', date: '2026-10-10', description: 'Tesco', amount: -30, canEdit: true })]}
        emptyMessage={EMPTY_MESSAGE}
        {...NO_ROW_ACTIONS}
        onMove={vi.fn()}
      />,
    )

    expect(within(bodyRows()[0]).queryByRole('button', { name: /^Move/ })).not.toBeInTheDocument()
  })

  describe('filters', () => {
    function renderAccountGrid(transactions: AccountTransactionDto[] = ROWS) {
      render(<AccountTransactionsGrid accountId="bank-1" transactions={transactions} emptyMessage={EMPTY_MESSAGE} {...NO_ROW_ACTIONS} />)
    }

    function filterTo(label: string, value: string) {
      fireEvent.click(screen.getByRole('button', { name: `Filter by ${label}` }))
      fireEvent.click(screen.getByRole('checkbox', { name: '(All)' }))
      fireEvent.click(screen.getByRole('checkbox', { name: value }))
    }

    function searchDescription(text: string) {
      fireEvent.click(screen.getByRole('button', { name: 'Filter by Description' }))
      const search = screen.getByRole('searchbox', { name: 'Description contains' })
      expect(search).toHaveFocus()
      fireEvent.change(search, { target: { value: text } })
    }

    it('narrows by type and by category', () => {
      renderAccountGrid()

      filterTo('Type', 'Expense')

      expect(shownDescriptions()).toEqual(['Description:Tesco'])

      fireEvent.click(screen.getByRole('button', { name: 'Clear filters' }))
      filterTo('Category', 'Home')

      expect(shownDescriptions()).toEqual(['Description:Amazon'])
    })

    it('[AC P75-F07-transaction-category-filters-01] shows the category path, and narrows to a category with its sub-levels', () => {
      renderAccountGrid([
        accountTransactionRow({ id: 's1', kind: 'Expense', date: '2026-10-12', description: 'Haircut', categoryName: 'Gleison', amount: -40 }),
        accountTransactionRow({ id: 's2', kind: 'Expense', date: '2026-10-11', description: 'Jeans', categoryPath: 'Gleison › Clothes', amount: -50 }),
        accountTransactionRow({ id: 's3', kind: 'Expense', date: '2026-10-10', description: 'Tesco', categoryName: 'Groceries', amount: -20 }),
      ])

      filterTo('Category', 'Gleison')

      expect(shownDescriptions()).toEqual(['Description:Haircut', 'Description:Jeans'])
      expect(within(bodyRows()[1]).getByText('Gleison › Clothes')).toBeInTheDocument()
    })

    it('offers no category value for rows with no category', () => {
      renderAccountGrid()

      fireEvent.click(screen.getByRole('button', { name: 'Filter by Category' }))

      expect(screen.getAllByRole('checkbox')).toHaveLength(3)
      expect(screen.getByRole('checkbox', { name: '(All)' })).toBeInTheDocument()
      expect(screen.getByRole('checkbox', { name: 'Groceries' })).toBeInTheDocument()
      expect(screen.getByRole('checkbox', { name: 'Home' })).toBeInTheDocument()
    })

    it('narrows by description text, ignoring case, combined with the type filter', () => {
      renderAccountGrid()

      searchDescription('O')

      expect(shownDescriptions()).toEqual(['Description:Tesco', 'Description:October pay', 'Description:Amazon'])

      filterTo('Type', 'Income')

      expect(shownDescriptions()).toEqual(['Description:October pay'])
      expect(screen.getByRole('status')).toHaveTextContent('Filtered: 1 of 5 rows')
      expect(screen.getAllByText('Filtered: 1 of 5 rows')).toHaveLength(2)
    })

    it('says when no row matches, and Clear filters restores every row and focuses the Description filter', () => {
      renderAccountGrid()

      searchDescription('no such payee')

      expect(screen.getByText('No rows match the current filters.')).toBeInTheDocument()

      fireEvent.click(screen.getByRole('button', { name: 'Clear filters' }))

      expect(bodyRows()).toHaveLength(5)
      expect(screen.queryByRole('button', { name: 'Clear filters' })).not.toBeInTheDocument()
      expect(screen.getByRole('button', { name: 'Filter by Description' })).toHaveFocus()
    })

    it('keeps the month empty message when the month has no rows', () => {
      renderAccountGrid([])

      expect(screen.getByText(EMPTY_MESSAGE)).toBeInTheDocument()
    })

    it('offers only the Description filter on a pots account', () => {
      render(<AccountTransactionsGrid accountId="pots-1" columns="pots" transactions={ROWS} emptyMessage={EMPTY_MESSAGE} {...NO_ROW_ACTIONS} />)

      expect(screen.getAllByRole('button', { name: /^Filter by / }).map((button) => button.getAttribute('aria-label'))).toEqual(['Filter by Description'])
    })
  })
})
