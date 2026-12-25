import { useCallback, useEffect, useLayoutEffect, useRef, useState } from 'react'
import { useLocation, useNavigate, useNavigationType, useParams, useSearchParams } from 'react-router-dom'
import { apiClient } from '../api/financialApiClient'
import { isNotFound } from '../api/apiError'
import type { AccountDetailDto, AccountDto, AccountTransactionDto } from '../api/types'
import { rememberCashFlowMonth, rememberedOrCurrentCashFlowMonth } from '../utils/cashFlowMonth'
import { currentYearMonth, formatMonthInputValue, parseMonthInputValue } from '../utils/formatters'
import { useAsyncResource } from './useAsyncResource'

export const ACCOUNT_LOAD_ERROR = 'Unable to load this account.'

export type AccountScreenTab = 'transactions' | 'all' | 'statements' | 'pots'

export interface ScreenTab {
  value: AccountScreenTab
  label: string
}

const ALL_TAB: AccountScreenTab = 'all'

const TRANSACTION_TABS: ScreenTab[] = [
  { value: 'transactions', label: 'Transactions' },
  { value: ALL_TAB, label: 'All transactions' },
]

const CARD_TABS: ScreenTab[] = [
  ...TRANSACTION_TABS,
  { value: 'statements', label: 'Statements' },
]

const POTS_TABS: ScreenTab[] = [
  { value: 'pots', label: 'Pots' },
  ...TRANSACTION_TABS,
]

const NO_TABS: ScreenTab[] = []

function withParam(params: URLSearchParams, key: string, value: string | null): URLSearchParams {
  const next = new URLSearchParams(params)
  if (value === null) next.delete(key)
  else next.set(key, value)
  return next
}

const CHARGE_PARAM = 'charge'
const OPERATION_PARAM = 'operation'

function withoutCharge(params: URLSearchParams): URLSearchParams {
  return withParam(params, CHARGE_PARAM, null)
}

const FOLLOWED_LINK_STATE = 'followed-link'

function useFollowedLink(tabParam: string | null) {
  const { key, pathname, search, state } = useLocation()
  const navigationType = useNavigationType()
  const navigate = useNavigate()
  const isScreenLink = navigationType !== 'POP' && state === FOLLOWED_LINK_STATE
  const isStatementLink = navigationType === 'PUSH' && tabParam === 'statements'
  const linkKey = isScreenLink || isStatementLink ? key : null
  const [lastLinkKey, setLastLinkKey] = useState(linkKey)
  if (linkKey !== null && linkKey !== lastLinkKey) setLastLinkKey(linkKey)

  const followLink = (path: string) =>
    void navigate(path, { replace: path === `${pathname}${search}`, state: FOLLOWED_LINK_STATE })

  return { linkKey, lastLinkKey, followLink }
}

const SCROLL_EVENTS = ['wheel', 'touchmove', 'keydown', 'pointerdown'] as const
const SCROLL_KEYS: readonly string[] = ['ArrowUp', 'ArrowDown', 'PageUp', 'PageDown', 'Home', 'End', ' ']

const EDITABLE_CONTROL = 'input, textarea, select, [role="combobox"], [contenteditable]:not([contenteditable="false"])'

function isInEditableControl(target: EventTarget | null): boolean {
  return target instanceof Element && target.closest(EDITABLE_CONTROL) !== null
}

function isOnScrollbar({ target, offsetX }: PointerEvent): boolean {
  return target instanceof Element && target.clientWidth > 0 && offsetX >= target.clientWidth
}

function isUserScroll(event: Event): boolean {
  if (event instanceof KeyboardEvent) return SCROLL_KEYS.includes(event.key) && !isInEditableControl(event.target)
  return event.type !== 'pointerdown' || isOnScrollbar(event as PointerEvent)
}

export type ShowLinkedRow = (row: HTMLTableRowElement) => void

function useShowLinkedRow(linkKey: string | null, chargeId: string | null): ShowLinkedRow {
  const hasUserScrolledRef = useRef(false)

  useLayoutEffect(() => {
    hasUserScrolledRef.current = false
  }, [linkKey, chargeId])

  useEffect(() => {
    const noteUserScroll = (event: Event) => {
      if (isUserScroll(event)) hasUserScrolledRef.current = true
    }
    const options = { capture: true, passive: true }
    SCROLL_EVENTS.forEach((type) => window.addEventListener(type, noteUserScroll, options))
    return () => SCROLL_EVENTS.forEach((type) => window.removeEventListener(type, noteUserScroll, options))
  }, [])

  return useCallback((row) => {
    if (!hasUserScrolledRef.current && !isInEditableControl(document.activeElement)) row.scrollIntoView({ block: 'nearest' })
  }, [])
}

const GUID_PATTERN = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i

interface AccountScreenData {
  accounts: AccountDto[]
  account: AccountDetailDto
  transactions: AccountTransactionDto[]
}

type AccountScreenLoad = AccountScreenData | 'not-found'

const NO_ACCOUNTS: AccountDto[] = []
const NO_TRANSACTIONS: AccountTransactionDto[] = []

function loadedAccountHas({ accounts, account }: AccountScreenData, capability: string): boolean {
  return accounts.some((candidate) => candidate.id === account.id && candidate.capabilities.includes(capability))
}

function isRouteAccount(data: AccountScreenData, routeAccountId: string): boolean {
  return data.account.id.toLowerCase() === routeAccountId.toLowerCase()
}

function tabsOf(data: AccountScreenData | null, hasPots: boolean): ScreenTab[] {
  if (data === null) return NO_TABS
  if (hasPots) return POTS_TABS
  return data.account.hasStatements ? CARD_TABS : TRANSACTION_TABS
}

export interface AccountScreen {
  accountId: string
  year: number
  month: number
  monthInputValue: string
  setMonthInputValue: (value: string) => void
  tabs: ScreenTab[]
  tab: AccountScreenTab
  setTab: (tab: AccountScreenTab) => void
  chargeId: string | null
  linkKey: string | null
  lastLinkKey: string | null
  followLink: (path: string) => void
  showLinkedRow: ShowLinkedRow
  operationId: string | null
  openOperation: (operationId: string) => void
  clearOperation: () => void
  selectAccount: (accountId: string) => void
  accounts: AccountDto[]
  account: AccountDetailDto | null
  hasPots: boolean
  hasParticipants: boolean
  supportsRoundUp: boolean
  supportsCashback: boolean
  transactions: AccountTransactionDto[]
  isLoading: boolean
  isNotFound: boolean
  error: string | null
  retry: () => void
  refreshSilently: () => Promise<void>
}

function loadAccountScreen(accountId: string, year: number, month: number): Promise<AccountScreenLoad> {
  return Promise.all([
    apiClient.getAccounts(),
    apiClient.getAccount(accountId, year, month),
    apiClient.getAccountTransactions(accountId, year, month),
  ])
    .then(([accounts, account, transactions]): AccountScreenLoad => ({ accounts, account, transactions }))
    .catch((err: unknown) => {
      if (isNotFound(err)) return 'not-found'
      throw err
    })
}

export function useAccountScreen(): AccountScreen {
  const { accountId = '' } = useParams<{ accountId: string }>()
  const [searchParams, setSearchParams] = useSearchParams()
  const navigate = useNavigate()

  const parsedMonth = parseMonthInputValue(searchParams.get('month') ?? '')
  const pickedMonth = parsedMonth ?? rememberedOrCurrentCashFlowMonth()
  const monthInputValue = formatMonthInputValue(pickedMonth.year, pickedMonth.month)
  const isAllTab = searchParams.get('tab') === ALL_TAB
  const { year, month } = isAllTab ? currentYearMonth() : pickedMonth
  const isValidId = GUID_PATTERN.test(accountId)
  const hasValidMonth = parsedMonth !== null

  useEffect(() => {
    if (!hasValidMonth) setSearchParams((params) => withParam(params, 'month', monthInputValue), { replace: true })
  }, [hasValidMonth, monthInputValue, setSearchParams])

  useEffect(() => rememberCashFlowMonth(pickedMonth.year, pickedMonth.month), [pickedMonth.year, pickedMonth.month])

  const resource = useAsyncResource<AccountScreenLoad>(
    () => (isValidId ? loadAccountScreen(accountId, year, month) : null),
    [accountId, year, month, isValidId],
    ACCOUNT_LOAD_ERROR,
    { initialLoading: isValidId, keepDataWhileLoading: true },
  )

  const setMonthInputValue = useCallback(
    (value: string) => {
      if (parseMonthInputValue(value)) setSearchParams((params) => withParam(withoutCharge(params), 'month', value), { replace: true })
    },
    [setSearchParams],
  )

  const loaded = resource.data === 'not-found' ? null : resource.data
  const routeAccount = loaded !== null && isRouteAccount(loaded, accountId) ? loaded : null
  const hasPots = routeAccount !== null && loadedAccountHas(routeAccount, 'HasPots')
  const tabs = tabsOf(routeAccount, hasPots)
  const defaultTab: AccountScreenTab = tabs[0]?.value ?? 'transactions'
  const tabParam = searchParams.get('tab')
  const { linkKey, lastLinkKey, followLink } = useFollowedLink(tabParam)
  const chargeId = searchParams.get(CHARGE_PARAM)
  const showLinkedRow = useShowLinkedRow(linkKey, chargeId)

  const setTab = (nextTab: AccountScreenTab) =>
    setSearchParams((params) => withParam(withoutCharge(params), 'tab', nextTab === defaultTab ? null : nextTab), { replace: true })

  const openOperation = (operationId: string) => setSearchParams((params) => withParam(params, OPERATION_PARAM, operationId))

  const clearOperation = useCallback(
    () => setSearchParams((params) => withParam(params, OPERATION_PARAM, null), { replace: true }),
    [setSearchParams],
  )

  const selectAccount = useCallback(
    (nextAccountId: string) => navigate(`/cashflow/accounts/${nextAccountId}?month=${monthInputValue}${isAllTab ? `&tab=${ALL_TAB}` : ''}`),
    [navigate, monthInputValue, isAllTab],
  )

  return {
    accountId,
    year,
    month,
    monthInputValue,
    setMonthInputValue,
    tabs,
    tab: tabs.find((candidate) => candidate.value === tabParam)?.value ?? defaultTab,
    setTab,
    chargeId,
    linkKey,
    lastLinkKey,
    followLink,
    showLinkedRow,
    operationId: searchParams.get(OPERATION_PARAM),
    openOperation,
    clearOperation,
    selectAccount,
    accounts: loaded?.accounts ?? NO_ACCOUNTS,
    account: loaded?.account ?? null,
    hasPots,
    hasParticipants: loaded !== null && loadedAccountHas(loaded, 'HasParticipants'),
    supportsRoundUp: loaded !== null && loadedAccountHas(loaded, 'SupportsRoundUp'),
    supportsCashback: loaded !== null && loadedAccountHas(loaded, 'SupportsCashback'),
    transactions: loaded?.transactions ?? NO_TRANSACTIONS,
    isLoading: resource.isLoading,
    isNotFound: !isValidId || resource.data === 'not-found',
    error: resource.error,
    retry: resource.retry,
    refreshSilently: resource.refresh,
  }
}
