import { useCallback, useEffect } from 'react'
import { useLocation, useSearchParams } from 'react-router-dom'
import { rememberCashFlowMonth, rememberedOrCurrentCashFlowMonth } from '../utils/cashFlowMonth'
import { formatMonthInputValue, parseMonthInputValue } from '../utils/formatters'
import type { MonthSelection } from './useMonthSelection'

export interface OverviewAddress<TabId extends string> extends MonthSelection {
  tab: TabId
  setTab: (tab: TabId) => void
}

const PARAMS_KEPT_ON_MONTH_OR_TAB_CHANGE = ['month', 'tab'] as const

type KeptParam = (typeof PARAMS_KEPT_ON_MONTH_OR_TAB_CHANGE)[number]

export function useOverviewAddress<TabId extends string>(validTabs: readonly [TabId, ...TabId[]]): OverviewAddress<TabId> {
  const [searchParams, setSearchParams] = useSearchParams()
  const { state: locationState } = useLocation()
  const parsedMonth = parseMonthInputValue(searchParams.get('month') ?? '')
  const { year, month } = parsedMonth ?? rememberedOrCurrentCashFlowMonth()
  const monthInputValue = formatMonthInputValue(year, month)
  const hasValidMonth = parsedMonth !== null
  const requestedTab = searchParams.get('tab')
  const tab = validTabs.find((id) => id === requestedTab) ?? validTabs[0]

  const setParam = useCallback(
    (name: KeptParam, value: string, state?: unknown) =>
      setSearchParams(
        (params) => {
          const next = new URLSearchParams()
          for (const kept of PARAMS_KEPT_ON_MONTH_OR_TAB_CHANGE) {
            const keptValue = params.get(kept)
            if (keptValue !== null) next.set(kept, keptValue)
          }
          next.set(name, value)
          return next
        },
        { replace: true, state },
      ),
    [setSearchParams],
  )

  const setMonthInputValue = useCallback(
    (value: string) => {
      if (parseMonthInputValue(value)) setParam('month', value)
    },
    [setParam],
  )

  const setTab = useCallback((value: TabId) => setParam('tab', value), [setParam])

  useEffect(() => {
    if (!hasValidMonth) setParam('month', monthInputValue, locationState)
  }, [hasValidMonth, monthInputValue, locationState, setParam])

  useEffect(() => rememberCashFlowMonth(year, month), [year, month])

  return { year, month, monthInputValue, setMonthInputValue, tab, setTab }
}
