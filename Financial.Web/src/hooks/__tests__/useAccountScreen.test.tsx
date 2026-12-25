import { act, fireEvent, renderHook, waitFor } from '@testing-library/react'
import type { ReactNode } from 'react'
import { MemoryRouter, Route, Routes, useLocation, useNavigate, useNavigationType } from 'react-router-dom'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api/apiError'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { AccountDto, AccountTransactionDto } from '../../api/types'
import { pinDate } from '../../test-utils/pinDate'
import { useAccountScreen } from '../useAccountScreen'
import { never } from '../../test-utils/deferred'
import { accountTransactionRow } from '../../test/accountTransactionRow'
import { account, accountDetail, potsAccount, settlementAccount } from '../../test/account'

const { getAccountsMock, getAccountMock, getAccountTransactionsMock } = vi.hoisted(() => ({
  getAccountsMock: vi.fn<FinancialApiClient['getAccounts']>(),
  getAccountMock: vi.fn<FinancialApiClient['getAccount']>(),
  getAccountTransactionsMock: vi.fn<FinancialApiClient['getAccountTransactions']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: {
    getAccounts: getAccountsMock,
    getAccount: getAccountMock,
    getAccountTransactions: getAccountTransactionsMock,
  } as Partial<FinancialApiClient>,
}))

const BARCLAYS_ID = '8f3b1c1a-2e3a-4b1a-9a7f-100000000001'
const OTHER_ID = '8f3b1c1a-2e3a-4b1a-9a7f-100000000002'

const ACCOUNTS: AccountDto[] = [account({ id: BARCLAYS_ID, name: 'Barclays' })]

const DETAIL = accountDetail({ id: BARCLAYS_ID, name: 'Barclays', month: 9, balance: 1234.56 })

const TRANSACTIONS: AccountTransactionDto[] = [
  accountTransactionRow({ id: 't1', kind: 'Income', date: '2026-09-01', amount: 100, canEdit: true }),
]

function renderAccountScreen(entry: string) {
  const wrapper = ({ children }: { children: ReactNode }) => (
    <MemoryRouter initialEntries={[entry]}>
      <Routes>
        <Route path="/cashflow/accounts/:accountId" element={children} />
      </Routes>
    </MemoryRouter>
  )
  return renderHook(
    () => ({ screen: useAccountScreen(), location: useLocation(), navigationType: useNavigationType(), navigate: useNavigate() }),
    { wrapper },
  )
}

describe('useAccountScreen', () => {
  beforeEach(() => {
    pinDate('2026-10-15T12:00:00+01:00')
    getAccountsMock.mockReset().mockResolvedValue(ACCOUNTS)
    getAccountMock.mockReset().mockResolvedValue(DETAIL)
    getAccountTransactionsMock.mockReset().mockResolvedValue(TRANSACTIONS)
  })

  it('reads the month from the URL and loads the list, detail and transactions together', async () => {
    const { result } = renderAccountScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-09`)

    expect(result.current.screen.isLoading).toBe(true)
    await waitFor(() => expect(result.current.screen.isLoading).toBe(false))

    expect(result.current.screen.monthInputValue).toBe('2026-09')
    expect(getAccountsMock).toHaveBeenCalledTimes(1)
    expect(getAccountMock).toHaveBeenCalledWith(BARCLAYS_ID, 2026, 9)
    expect(getAccountTransactionsMock).toHaveBeenCalledWith(BARCLAYS_ID, 2026, 9)
    expect(result.current.screen.accounts).toEqual(ACCOUNTS)
    expect(result.current.screen.account).toEqual(DETAIL)
    expect(result.current.screen.transactions).toEqual(TRANSACTIONS)
  })

  it('replaces a missing month with the current month in the URL', async () => {
    const { result } = renderAccountScreen(`/cashflow/accounts/${BARCLAYS_ID}`)

    await waitFor(() => expect(result.current.location.search).toBe('?month=2026-10'))
    await waitFor(() => expect(result.current.screen.isLoading).toBe(false))
    expect(getAccountMock).toHaveBeenCalledWith(BARCLAYS_ID, 2026, 10)
    expect(result.current.navigationType).toBe('REPLACE')
  })

  it('[AC P71-F03-remembered-cashflow-month-04] replaces a month that becomes invalid later with the month remembered from the address', async () => {
    const { result } = renderAccountScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-09`)
    await waitFor(() => expect(result.current.screen.isLoading).toBe(false))

    act(() => result.current.navigate('?month=2026-13'))

    await waitFor(() => expect(result.current.location.search).toBe('?month=2026-09'))
  })

  it('[AC P71-F03-remembered-cashflow-month-02] opens on the remembered month when the address has none, putting it in the address', async () => {
    sessionStorage.setItem('financial.cashflow.month', '2026-08')

    const { result } = renderAccountScreen(`/cashflow/accounts/${BARCLAYS_ID}`)

    await waitFor(() => expect(result.current.location.search).toBe('?month=2026-08'))
    await waitFor(() => expect(result.current.screen.isLoading).toBe(false))
    expect(getAccountMock).toHaveBeenCalledWith(BARCLAYS_ID, 2026, 8)
  })

  it('[AC P71-F03-remembered-cashflow-month-01] remembers a picked month and keeps it when another account is selected', async () => {
    const { result } = renderAccountScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)
    await waitFor(() => expect(result.current.screen.isLoading).toBe(false))

    act(() => result.current.screen.setMonthInputValue('2026-08'))
    act(() => result.current.screen.selectAccount(OTHER_ID))

    await waitFor(() => expect(result.current.screen.accountId).toBe(OTHER_ID))
    expect(result.current.screen.monthInputValue).toBe('2026-08')
    expect(sessionStorage.getItem('financial.cashflow.month')).toBe('2026-08')
  })

  it('shows the current month on All transactions, keeping the picked month and the tab for the next account', async () => {
    const { result } = renderAccountScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2025-03&tab=all`)
    await waitFor(() => expect(result.current.screen.isLoading).toBe(false))

    expect(getAccountMock).toHaveBeenCalledWith(BARCLAYS_ID, 2026, 10)
    expect(sessionStorage.getItem('financial.cashflow.month')).toBe('2025-03')
    act(() => result.current.screen.selectAccount(OTHER_ID))
    expect(result.current.location.search).toBe('?month=2025-03&tab=all')
  })

  it('replaces an invalid month with the current month in the URL', async () => {
    const { result } = renderAccountScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-13`)

    await waitFor(() => expect(result.current.location.search).toBe('?month=2026-10'))
    expect(getAccountMock).not.toHaveBeenCalledWith(BARCLAYS_ID, 2026, 13)
  })

  it('reports not found when the account read returns 404', async () => {
    getAccountMock.mockRejectedValue(new ApiError('Account not found', 404))

    const { result } = renderAccountScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)

    await waitFor(() => expect(result.current.screen.isNotFound).toBe(true))
    expect(result.current.screen.error).toBeNull()
  })

  it('reports not found for a malformed id without calling the API', () => {
    const { result } = renderAccountScreen('/cashflow/accounts/not-a-guid?month=2026-10')

    expect(result.current.screen.isNotFound).toBe(true)
    expect(result.current.screen.isLoading).toBe(false)
    expect(getAccountsMock).not.toHaveBeenCalled()
    expect(getAccountMock).not.toHaveBeenCalled()
  })

  it('reports an error on a failed load and reloads on retry', async () => {
    getAccountTransactionsMock.mockRejectedValueOnce(new ApiError('Server error', 500))

    const { result } = renderAccountScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)

    await waitFor(() => expect(result.current.screen.error).not.toBeNull())
    expect(result.current.screen.isNotFound).toBe(false)

    act(() => result.current.screen.retry())

    await waitFor(() => expect(result.current.screen.transactions).toEqual(TRANSACTIONS))
    expect(result.current.screen.error).toBeNull()
  })

  it('refreshes silently without entering the loading state', async () => {
    const { result } = renderAccountScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)
    await waitFor(() => expect(result.current.screen.isLoading).toBe(false))
    const updated = { ...DETAIL, balance: 999 }
    getAccountMock.mockResolvedValue(updated)

    let refresh: Promise<void> = Promise.resolve()
    act(() => {
      refresh = result.current.screen.refreshSilently()
    })

    expect(result.current.screen.isLoading).toBe(false)
    await act(() => refresh)
    expect(result.current.screen.account).toEqual(updated)
  })

  it('changes the month in the URL and reloads', async () => {
    const { result } = renderAccountScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)
    await waitFor(() => expect(result.current.screen.isLoading).toBe(false))

    act(() => result.current.screen.setMonthInputValue('2026-08'))

    await waitFor(() => expect(getAccountMock).toHaveBeenCalledWith(BARCLAYS_ID, 2026, 8))
    expect(result.current.location.search).toBe('?month=2026-08')
    expect(result.current.navigationType).toBe('REPLACE')
  })

  it('reads the Statements tab from the URL and keeps it across a month change', async () => {
    getAccountMock.mockResolvedValue({ ...DETAIL, hasStatements: true })
    const { result } = renderAccountScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10&tab=statements`)
    await waitFor(() => expect(result.current.screen.isLoading).toBe(false))

    expect(result.current.screen.tabs.map((tab) => tab.label)).toEqual(['Transactions', 'All transactions', 'Statements'])
    expect(result.current.screen.tab).toBe('statements')

    act(() => result.current.screen.setMonthInputValue('2026-08'))

    expect(result.current.location.search).toBe('?month=2026-08&tab=statements')

    act(() => result.current.screen.setTab('transactions'))

    expect(result.current.screen.tab).toBe('transactions')
    expect(result.current.location.search).toBe('?month=2026-08')
  })

  it('reads an unknown tab as Transactions', async () => {
    const { result } = renderAccountScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10&tab=other`)
    await waitFor(() => expect(result.current.screen.isLoading).toBe(false))

    expect(result.current.screen.tab).toBe('transactions')
  })

  describe('on a Pots account', () => {
    beforeEach(() => {
      getAccountsMock.mockResolvedValue([potsAccount({ id: BARCLAYS_ID, name: 'Reserva' })])
    })

    it('opens on the Pots tab and keeps the Transactions tab in the URL', async () => {
      const { result } = renderAccountScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)
      await waitFor(() => expect(result.current.screen.isLoading).toBe(false))

      expect(result.current.screen.hasPots).toBe(true)
      expect(result.current.screen.tabs.map((tab) => tab.label)).toEqual(['Pots', 'Transactions', 'All transactions'])
      expect(result.current.screen.tab).toBe('pots')

      act(() => result.current.screen.setTab('transactions'))

      expect(result.current.screen.tab).toBe('transactions')
      expect(result.current.location.search).toBe('?month=2026-10&tab=transactions')
      expect(result.current.navigationType).toBe('REPLACE')

      act(() => result.current.screen.setTab('pots'))

      expect(result.current.screen.tab).toBe('pots')
      expect(result.current.location.search).toBe('?month=2026-10')
    })

    it('reads a Statements tab as Pots', async () => {
      const { result } = renderAccountScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10&tab=statements`)
      await waitFor(() => expect(result.current.screen.isLoading).toBe(false))

      expect(result.current.screen.tab).toBe('pots')
    })

    it('stops reporting pots as soon as another account is selected', async () => {
      const { result } = renderAccountScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)
      await waitFor(() => expect(result.current.screen.hasPots).toBe(true))
      getAccountMock.mockReturnValue(never())

      act(() => result.current.screen.selectAccount(OTHER_ID))

      await waitFor(() => expect(result.current.screen.accountId).toBe(OTHER_ID))
      expect(result.current.screen.hasPots).toBe(false)
    })
  })

  it('reports hasParticipants for a Settlement account, with the two transaction tabs', async () => {
    getAccountsMock.mockResolvedValue([settlementAccount({ id: BARCLAYS_ID, name: 'Mãe' })])
    const { result } = renderAccountScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)
    await waitFor(() => expect(result.current.screen.isLoading).toBe(false))

    expect(result.current.screen.hasParticipants).toBe(true)
    expect(result.current.screen.tabs.map((tab) => tab.label)).toEqual(['Transactions', 'All transactions'])
  })

  it('drops the Statements tab of a card as soon as another account is selected, without its tab', async () => {
    getAccountMock.mockResolvedValue({ ...DETAIL, hasStatements: true })
    const { result } = renderAccountScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10&tab=statements`)
    await waitFor(() => expect(result.current.screen.tab).toBe('statements'))
    getAccountMock.mockReturnValue(never())

    act(() => result.current.screen.selectAccount(OTHER_ID))

    await waitFor(() => expect(result.current.screen.accountId).toBe(OTHER_ID))
    expect(result.current.screen.tabs).toEqual([])
    expect(result.current.screen.tab).toBe('transactions')
  })

  it('keeps reporting the participants of the Settlement account still shown while another account loads', async () => {
    getAccountsMock.mockResolvedValue([settlementAccount({ id: BARCLAYS_ID, name: 'Mãe' })])
    const { result } = renderAccountScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)
    await waitFor(() => expect(result.current.screen.hasParticipants).toBe(true))
    getAccountMock.mockReturnValue(never())

    act(() => result.current.screen.selectAccount(OTHER_ID))

    await waitFor(() => expect(result.current.screen.accountId).toBe(OTHER_ID))
    expect(result.current.screen.account?.id).toBe(BARCLAYS_ID)
    expect(result.current.screen.hasParticipants).toBe(true)
  })

  it('does not report hasParticipants for a bank', async () => {
    const { result } = renderAccountScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)
    await waitFor(() => expect(result.current.screen.isLoading).toBe(false))

    expect(result.current.screen.hasParticipants).toBe(false)
  })

  it('reads a Pots tab on a bank as Transactions', async () => {
    const { result } = renderAccountScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10&tab=pots`)
    await waitFor(() => expect(result.current.screen.isLoading).toBe(false))

    expect(result.current.screen.hasPots).toBe(false)
    expect(result.current.screen.tabs.map((tab) => tab.label)).toEqual(['Transactions', 'All transactions'])
    expect(result.current.screen.tab).toBe('transactions')
  })

  it('ignores an empty month value', async () => {
    const { result } = renderAccountScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-09`)
    await waitFor(() => expect(result.current.screen.isLoading).toBe(false))

    act(() => result.current.screen.setMonthInputValue(''))

    expect(result.current.location.search).toBe('?month=2026-09')
  })

  it('reads the operation from the URL and clears it in place', async () => {
    const { result } = renderAccountScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10&operation=op-1`)
    await waitFor(() => expect(result.current.screen.isLoading).toBe(false))
    expect(result.current.screen.operationId).toBe('op-1')

    act(() => result.current.screen.clearOperation())

    expect(result.current.screen.operationId).toBeNull()
    expect(result.current.location.search).toBe('?month=2026-10')
    expect(result.current.navigationType).toBe('REPLACE')
  })

  describe('links into the screen', () => {
    const ACCOUNT = `/cashflow/accounts/${BARCLAYS_ID}`
    const CHARGE = `${ACCOUNT}?month=2026-10&charge=c1`

    async function renderCard(entry: string) {
      getAccountMock.mockResolvedValue({ ...DETAIL, hasStatements: true })
      const view = renderAccountScreen(entry)
      await waitFor(() => expect(view.result.current.screen.isLoading).toBe(false))
      return view.result
    }

    it.each([
      ['the month', (screen: ReturnType<typeof useAccountScreen>) => screen.setMonthInputValue('2026-08'), '?month=2026-08'],
      ['the tab', (screen: ReturnType<typeof useAccountScreen>) => screen.setTab('statements'), '?month=2026-10&tab=statements'],
    ])('[AC P74-F04-balance-breakdown-15] reads the linked charge from the URL and drops it when %s changes', async (_, change, search) => {
      const result = await renderCard(CHARGE)
      expect(result.current.screen.chargeId).toBe('c1')

      act(() => change(result.current.screen))

      expect(result.current.screen.chargeId).toBeNull()
      expect(result.current.location.search).toBe(search)
    })

    it('marks a followed link until the screen changes by other means, without counting the first load', async () => {
      const result = await renderCard(CHARGE)
      expect(result.current.screen.linkKey).toBeNull()

      act(() => result.current.screen.followLink(`${ACCOUNT}?month=2026-09`))

      expect(result.current.navigationType).toBe('PUSH')
      expect(result.current.screen.linkKey).not.toBeNull()
      act(() => result.current.screen.setMonthInputValue('2026-08'))
      expect(result.current.screen.linkKey).toBeNull()
    })

    it('marks a link to the URL already shown as followed again, without another history entry', async () => {
      const result = await renderCard(`${ACCOUNT}?month=2026-10`)
      act(() => result.current.screen.followLink(CHARGE))
      const firstKey = result.current.screen.linkKey

      act(() => result.current.screen.followLink(CHARGE))

      expect(result.current.navigationType).toBe('REPLACE')
      expect(result.current.screen.linkKey).not.toBeNull()
      expect(result.current.screen.linkKey).not.toBe(firstKey)
    })

    it('does not mark Back to a followed link', async () => {
      const result = await renderCard(`${ACCOUNT}?month=2026-10`)
      act(() => result.current.screen.followLink(CHARGE))
      act(() => result.current.screen.followLink(`${ACCOUNT}?month=2026-09`))

      act(() => result.current.navigate(-1))

      expect(result.current.screen.chargeId).toBe('c1')
      expect(result.current.screen.linkKey).toBeNull()
    })

    it("marks a transaction's link to its statement, but not the Statements tab or a link to the account", async () => {
      const result = await renderCard(`${ACCOUNT}?month=2026-10`)
      act(() => result.current.screen.setTab('statements'))
      expect(result.current.screen.linkKey).toBeNull()
      act(() => result.current.navigate(`${ACCOUNT}?month=2026-09`))
      expect(result.current.screen.linkKey).toBeNull()

      act(() => result.current.navigate(`${ACCOUNT}?month=2026-09&tab=statements`))

      expect(result.current.screen.linkKey).not.toBeNull()
    })
  })

  describe('showing the linked row', () => {
    const ACCOUNT = `/cashflow/accounts/${BARCLAYS_ID}`
    const scrollIntoView = vi.fn()
    const row = document.createElement('tr')
    row.scrollIntoView = scrollIntoView

    beforeEach(() => {
      scrollIntoView.mockReset()
    })

    afterEach(() => {
      document.body.replaceChildren()
    })

    async function renderLinkedCharge() {
      getAccountMock.mockResolvedValue({ ...DETAIL, hasStatements: true })
      const view = renderAccountScreen(`${ACCOUNT}?month=2026-10&charge=c1`)
      await waitFor(() => expect(view.result.current.screen.isLoading).toBe(false))
      return view
    }

    const press = (key: string, target: Element = document.body) => fireEvent.keyDown(target, { key })

    function pressPointerAt(offsetX: number) {
      const area = document.createElement('div')
      Object.defineProperty(area, 'clientWidth', { value: 100 })
      document.body.append(area)
      const pointer = new MouseEvent('pointerdown', { bubbles: true })
      Object.defineProperty(pointer, 'offsetX', { value: offsetX })
      fireEvent(area, pointer)
    }

    function control(html: string): HTMLElement {
      const host = document.createElement('div')
      host.innerHTML = html
      document.body.append(host)
      return host.querySelector<HTMLElement>('[data-target]') ?? (host.children[0] as HTMLElement)
    }

    it('scrolls as little as needed to the row', async () => {
      const { result } = await renderLinkedCharge()

      result.current.screen.showLinkedRow(row)

      expect(scrollIntoView).toHaveBeenCalledExactlyOnceWith({ block: 'nearest' })
    })

    it.each([
      ['the wheel', () => fireEvent.wheel(document.body)],
      ['a finger', () => fireEvent.touchMove(document.body)],
      ['a scrollbar', () => pressPointerAt(100)],
      ['ArrowUp', () => press('ArrowUp')],
      ['ArrowDown', () => press('ArrowDown')],
      ['PageUp', () => press('PageUp')],
      ['PageDown', () => press('PageDown')],
      ['Home', () => press('Home')],
      ['End', () => press('End')],
      ['Space', () => press(' ')],
      ['a scroll key on a button', () => press('PageDown', control('<button>Save</button>'))],
      ['a scroll key on text that is not editable', () => press('End', control('<p contenteditable="false">Text</p>'))],
    ])('leaves the screen alone once the user has scrolled with %s', async (_, scroll) => {
      const { result } = await renderLinkedCharge()

      scroll()
      result.current.screen.showLinkedRow(row)

      expect(scrollIntoView).not.toHaveBeenCalled()
    })

    it.each([
      ['a press beside the scrollbar', () => pressPointerAt(99)],
      ['a press on something without a size', () => fireEvent(document.body, new MouseEvent('pointerdown', { bubbles: true }))],
      ['another key', () => press('Tab')],
      ['a scroll key in an input', () => press('End', control('<input />'))],
      ['a scroll key in a text area', () => press('PageDown', control('<textarea></textarea>'))],
      ['a scroll key in a select', () => press('ArrowDown', control('<select></select>'))],
      ['a scroll key in a Fluent dropdown', () => press('ArrowDown', control('<button role="combobox"></button>'))],
      ['a scroll key inside editable text', () => press(' ', control('<div contenteditable="true"><b data-target>Text</b></div>'))],
    ])('still scrolls to the row after %s', async (_, interact) => {
      const { result } = await renderLinkedCharge()

      interact()
      result.current.screen.showLinkedRow(row)

      expect(scrollIntoView).toHaveBeenCalledOnce()
    })

    it('leaves the screen alone while the focus is in an editable control', async () => {
      const { result } = await renderLinkedCharge()

      control('<input />').focus()
      result.current.screen.showLinkedRow(row)

      expect(scrollIntoView).not.toHaveBeenCalled()
    })

    it('still scrolls to the row while the focus is on the heading a link opened', async () => {
      const { result } = await renderLinkedCharge()

      control('<h2 tabindex="-1">Transactions</h2>').focus()
      result.current.screen.showLinkedRow(row)

      expect(scrollIntoView).toHaveBeenCalledOnce()
    })

    it.each([
      ['the same link is followed again', `${ACCOUNT}?month=2026-10&charge=c1`],
      ['another link is followed', `${ACCOUNT}?month=2026-10&charge=c2`],
    ])('scrolls again after %s', async (_, path) => {
      const { result } = await renderLinkedCharge()
      fireEvent.wheel(document.body)

      act(() => result.current.screen.followLink(path))
      result.current.screen.showLinkedRow(row)

      expect(scrollIntoView).toHaveBeenCalledOnce()
    })

    it('scrolls again when the address changes to another charge, as on Back', async () => {
      const { result } = await renderLinkedCharge()
      fireEvent.wheel(document.body)

      act(() => result.current.navigate(`${ACCOUNT}?month=2026-10&charge=c2`))
      result.current.screen.showLinkedRow(row)

      expect(scrollIntoView).toHaveBeenCalledOnce()
    })

    it('stops listening when the screen closes', async () => {
      const { result, unmount } = await renderLinkedCharge()
      const { showLinkedRow } = result.current.screen
      unmount()

      fireEvent.wheel(document.body)
      showLinkedRow(row)

      expect(scrollIntoView).toHaveBeenCalledOnce()
    })
  })

  it('keeps a month chosen since when the operation is cleared', async () => {
    const { result } = renderAccountScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10&operation=op-1`)
    await waitFor(() => expect(result.current.screen.isLoading).toBe(false))
    act(() => result.current.screen.setMonthInputValue('2026-08'))

    act(() => result.current.screen.clearOperation())

    expect(result.current.location.search).toBe('?month=2026-08')
  })

  it('navigates to another account keeping the month chosen on this one', async () => {
    const { result } = renderAccountScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-09`)
    await waitFor(() => expect(result.current.screen.isLoading).toBe(false))
    act(() => result.current.screen.setMonthInputValue('2026-08'))

    act(() => result.current.screen.selectAccount(OTHER_ID))

    await waitFor(() => expect(result.current.location.pathname).toBe(`/cashflow/accounts/${OTHER_ID}`))
    expect(result.current.location.search).toBe('?month=2026-08')
  })
})
