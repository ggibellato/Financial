import { useState } from 'react'
import { apiClient } from '../api/financialApiClient'
import { APP_LOCALE, formatDayMonthUtc, formatDayMonthYearUtc, formatLongMonthYear, todayIsoDate } from '../utils/formatters'
import { useAsyncResource } from './useAsyncResource'

export const BREAKDOWN_LOAD_ERROR = 'Unable to load what you owe today.'

const isCurrentYear = (year: number) => year === Number(todayIsoDate().slice(0, 4))

export function breakdownDate(isoDate: string): string {
  return isCurrentYear(Number(isoDate.slice(0, 4))) ? formatDayMonthUtc(isoDate) : formatDayMonthYearUtc(isoDate)
}

export function breakdownStatementName(year: number, month: number): string {
  const monthName = isCurrentYear(year)
    ? new Date(year, month - 1, 1).toLocaleDateString(APP_LOCALE, { month: 'long' })
    : formatLongMonthYear(year, month)
  return `${monthName} statement`
}

export function useCardBreakdown(cardId: string | null) {
  const [requestedCardId, setRequestedCardId] = useState(cardId)
  const { data, isLoading, error: requestError, retry, refresh } = useAsyncResource(
    () => {
      setRequestedCardId(cardId)
      return cardId ? apiClient.getCardBreakdown(cardId).then((breakdown) => ({ cardId, breakdown })) : null
    },
    [cardId],
    BREAKDOWN_LOAD_ERROR,
    { initialLoading: cardId !== null, keepDataWhileLoading: true },
  )
  const breakdown = data?.cardId === cardId ? (data?.breakdown ?? null) : null
  const error = requestedCardId === cardId ? requestError : null

  return {
    breakdown,
    isLoading: cardId !== null && breakdown === null && error === null,
    isRetrying: isLoading && breakdown !== null,
    error,
    retry,
    refresh,
  }
}

export type CardBreakdownResource = ReturnType<typeof useCardBreakdown>
