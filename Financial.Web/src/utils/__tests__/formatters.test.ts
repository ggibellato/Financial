import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import * as numberInput from '../numberInput'
import {
  sumPence,
  currentYearMonth,
  deleteFailedMessage,
  formatAmount,
  formatSignedAmount,
  formatPercentN2,
  formatDateTime,
  formatDayMonthUtc,
  formatDayMonthYearUtc,
  formatMonthYear,
  formatSignedPercentN2,
  hasAtMostTwoDecimals,
  inCurrency,
  formatLongMonthYear,
  formatMonthInputValue,
  formatN2,
  formatMonthKey,
  formatN2To4,
  formatN8,
  formatShortDateUtc,
  parseValidatedNumber,
  signClass,
  formatPercent1,
  formatPercentFraction,
  formatShortDate,
  formatSignedN2,
  formatStatementMonthLabel,
  formatBrazilianCurrency,
  formatBrazilianNumber,
  formatCurrency,
  getDeleteErrorMessage,
  getSaveErrorMessage,
  lastDayOfMonthIsoDate,
  pad,
  parseMonthInputValue,
  toInputDate,
  todayIsoDate,
} from '../formatters'
import { ApiError } from '../../api/apiError'
import { pinDate } from '../../test-utils/pinDate'

describe('pad', () => {
  it('pad_SingleDigit_PadsWithLeadingZero', () => {
    expect(pad(5)).toBe('05')
  })

  it('pad_TwoDigits_ReturnsUnchanged', () => {
    expect(pad(15)).toBe('15')
  })
})

describe('formatN2', () => {
  it('formatN2_FormatsWithTwoDecimalsAndGrouping', () => {
    expect(formatN2(1234.5)).toBe('1,234.50')
  })
})

describe('formatPercentN2', () => {
  it('formats a percentage with two decimals and a percent sign', () => {
    expect(formatPercentN2(12.5)).toBe('12.50%')
    expect(formatPercentN2(-3)).toBe('-3.00%')
  })
})

describe('formatAmount', () => {
  it('shows the currency when the record has one, and a plain two-decimal number otherwise', () => {
    expect(formatAmount(420.5, 'GBP')).toBe('£420.50')
    expect(formatAmount(420.5, undefined)).toBe('420.50')
  })
})

describe('formatSignedAmount', () => {
  it('marks gains with a plus and leaves zero unsigned, with or without a currency', () => {
    expect(formatSignedAmount(420.5, 'GBP')).toBe('+£420.50')
    expect(formatSignedAmount(-420.5, 'GBP')).toBe('-£420.50')
    expect(formatSignedAmount(0, 'GBP')).toBe('£0.00')
    expect(formatSignedAmount(420.5, undefined)).toBe('+420.50')
  })
})

describe('deleteFailedMessage', () => {
  it('names the record and says how to recover', () => {
    expect(deleteFailedMessage('credit')).toBe('The credit could not be deleted. Try again.')
  })
})

describe('formatSignedN2', () => {
  it('formatSignedN2_Positive_PrefixesPlusSign', () => {
    expect(formatSignedN2(1234.5)).toBe('+1,234.50')
  })

  it('formatSignedN2_Negative_PrefixesMinusSign', () => {
    expect(formatSignedN2(-42.1)).toBe('-42.10')
  })

  it('formatSignedN2_Zero_HasNoSign', () => {
    expect(formatSignedN2(0)).toBe('0.00')
  })
})

describe('formatStatementMonthLabel', () => {
  it.each([
    ['2026-12-01', 'December 2026'],
    ['2026-12', 'December 2026'],
    ['', ''],
    [null, ''],
    [undefined, ''],
    ['not-a-month', ''],
  ])('formatStatementMonthLabel_%s_Returns"%s"', (invoiceDate, expected) => {
    expect(formatStatementMonthLabel(invoiceDate)).toBe(expected)
  })
})

describe('formatLongMonthYear', () => {
  it('formatLongMonthYear_YearAndMonth_ReturnsFullMonthNameAndYear', () => {
    expect(formatLongMonthYear(2026, 10)).toBe('October 2026')
  })
})

describe('formatSignedPercentN2', () => {
  it('signs every value, zero included, and appends a percent sign', () => {
    expect(formatSignedPercentN2(3.5)).toBe('+3.50%')
    expect(formatSignedPercentN2(-1)).toBe('-1.00%')
    expect(formatSignedPercentN2(0)).toBe('+0.00%')
  })
})

describe('inCurrency', () => {
  it('appends the currency to the label only when there is one', () => {
    expect(inCurrency('Value', 'GBP')).toBe('Value (GBP)')
    expect(inCurrency('Value', null)).toBe('Value')
  })
})

describe('formatDayMonthUtc', () => {
  it('shows the day and short month of a date-only value', () => {
    expect(formatDayMonthUtc('2026-11-03')).toBe('3 Nov')
  })
})

describe('formatMonthYear', () => {
  it('shows the short month and the year', () => {
    expect(formatMonthYear(new Date(2026, 10, 3))).toBe('Nov 2026')
  })
})

describe('hasAtMostTwoDecimals', () => {
  it.each([
    ['12', true],
    ['12.34', true],
    ['12.5000', true],
    ['12.0100', true],
    [' 12.34 ', true],
    ['12.345', false],
    ['12.3450', false],
  ])('reads %j as %s, ignoring trailing zeros and surrounding spaces', (value, expected) => {
    expect(hasAtMostTwoDecimals(value)).toBe(expected)
  })
})

describe('formatDayMonthYearUtc', () => {
  it('formatDayMonthYearUtc_DateOnly_ReturnsDayShortMonthAndYearInUtc', () => {
    expect(formatDayMonthYearUtc('2026-11-03')).toBe('3 Nov 2026')
  })
})

describe('formatN2To4', () => {
  it.each([
    [1, '1.00'],
    [1.23456, '1.2346'],
  ])('shows %s with two to four decimals as %s', (value, expected) => {
    expect(formatN2To4(value)).toBe(expected)
  })
})

describe('formatN8', () => {
  it('formatN8_FormatsWithEightDecimals', () => {
    expect(formatN8(1.23456789)).toBe('1.23456789')
  })
})

describe('formatPercentFraction', () => {
  it('formatPercentFraction_MultipliesByOneHundredAndAppendsPercentSign', () => {
    expect(formatPercentFraction(0.1234)).toBe('12.34%')
  })
})

describe('formatPercent1', () => {
  it('formatPercent1_FormatsRawValueWithOneDecimalAndAppendsPercentSign', () => {
    expect(formatPercent1(12.345)).toBe('12.3%')
  })
})

describe('formatShortDate', () => {
  it('formatShortDate_NullValue_ReturnsEmptyString', () => {
    expect(formatShortDate(null)).toBe('')
  })

  it('formatShortDate_UndefinedValue_ReturnsEmptyString', () => {
    expect(formatShortDate(undefined)).toBe('')
  })

  it('formatShortDate_InvalidDateString_ReturnsOriginalString', () => {
    expect(formatShortDate('not-a-date')).toBe('not-a-date')
  })

  it('formatShortDate_ValidIsoString_ReturnsDdMmYyyy', () => {
    expect(formatShortDate('2026-07-05T12:00:00Z')).toBe('05/07/2026')
  })
})

describe('formatDateTime', () => {
  it('formatDateTime_NullValue_ReturnsEmptyString', () => {
    expect(formatDateTime(null)).toBe('')
  })

  it('formatDateTime_UndefinedValue_ReturnsEmptyString', () => {
    expect(formatDateTime(undefined)).toBe('')
  })

  it('formatDateTime_InvalidDateString_ReturnsOriginalString', () => {
    expect(formatDateTime('not-a-date')).toBe('not-a-date')
  })

  it('formatDateTime_ValidIsoString_ReturnsDdMmYyyyHhMm', () => {
    // Built from local components and round-tripped through toISOString so the
    // expectation is independent of the test runner's timezone offset.
    const localInstant = new Date(2026, 6, 5, 14, 30)

    expect(formatDateTime(localInstant.toISOString())).toBe('05/07/2026 14:30')
  })
})

describe('toInputDate', () => {
  it('toInputDate_IsoStringWithTime_ReturnsDatePortionOnly', () => {
    expect(toInputDate('2026-07-05T12:00:00Z')).toBe('2026-07-05')
  })
})

describe('todayIsoDate', () => {
  it.each([
    ['2026-07-01T00:30:00+01:00', '2026-07-01'],
    ['2026-01-31T23:59:00Z', '2026-01-31'],
    ['2026-03-01T00:30:00Z', '2026-03-01'],
  ])('todayIsoDate_At%s_ReturnsTheLocalCalendarDate', (instant, expected) => {
    pinDate(instant)

    expect(todayIsoDate()).toBe(expected)
  })
})

describe('currentYearMonth', () => {
  beforeEach(() => {
    pinDate('2026-07-15T12:00:00')
  })

  it('currentYearMonth_ReturnsCurrentYearAndOneIndexedMonth', () => {
    expect(currentYearMonth()).toEqual({ year: 2026, month: 7 })
  })
})

describe('formatMonthInputValue', () => {
  it('formatMonthInputValue_SingleDigitMonth_PadsToTwoDigits', () => {
    expect(formatMonthInputValue(2026, 7)).toBe('2026-07')
  })

  it('formatMonthInputValue_TwoDigitMonth_ReturnsUnchanged', () => {
    expect(formatMonthInputValue(2026, 12)).toBe('2026-12')
  })
})

describe('parseMonthInputValue', () => {
  it('parseMonthInputValue_ValidValue_ReturnsYearAndMonth', () => {
    expect(parseMonthInputValue('2026-07')).toEqual({ year: 2026, month: 7 })
  })

  it('parseMonthInputValue_MissingMonthPart_ReturnsNull', () => {
    expect(parseMonthInputValue('2026')).toBeNull()
  })

  it('parseMonthInputValue_NonNumericValue_ReturnsNull', () => {
    expect(parseMonthInputValue('not-a-value')).toBeNull()
  })

  it.each([' 2026-07', '2026-07 ', 'x2026-07', '2026-07-01'])('parseMonthInputValue_ExtraCharacters_ReturnsNull: %j', (value) => {
    expect(parseMonthInputValue(value)).toBeNull()
  })

  it('parseMonthInputValue_MonthOutOfRange_ReturnsNull', () => {
    expect(parseMonthInputValue('2026-13')).toBeNull()
  })
})

describe('number formatters follow the host locale', () => {
  async function importFormattersFor(locale: string) {
    vi.resetModules()
    vi.doMock('../numberInput', () => numberInput)
    const RealNumberFormat = Intl.NumberFormat
    vi.spyOn(Intl, 'NumberFormat').mockImplementation(function (
      _locale?: string | string[],
      options?: Intl.NumberFormatOptions,
    ) {
      return new RealNumberFormat(locale, options)
    } as unknown as typeof Intl.NumberFormat)
    return import('../formatters')
  }

  afterEach(() => {
    vi.doUnmock('../numberInput')
    vi.restoreAllMocks()
  })

  it('formatN2_EnGb_UsesCommaGroupingAndDotDecimal', async () => {
    const { formatN2 } = await importFormattersFor('en-GB')
    expect(formatN2(1234.5)).toBe('1,234.50')
  })

  it('formatN2_PtBr_UsesDotGroupingAndCommaDecimal', async () => {
    const { formatN2 } = await importFormattersFor('pt-BR')
    expect(formatN2(1234.5)).toBe('1.234,50')
  })

  it('formatPercent1_PtBr_UsesCommaDecimal', async () => {
    const { formatPercent1 } = await importFormattersFor('pt-BR')
    expect(formatPercent1(12.5)).toBe('12,5%')
  })
})

describe('getSaveErrorMessage', () => {
  it('getSaveErrorMessage_NetworkFailure_ReturnsConnectionMessage', () => {
    expect(getSaveErrorMessage(new ApiError('Failed to fetch', 0), 'Fallback')).toBe('Could not save. Check the connection and try again.')
  })

  it('getSaveErrorMessage_TypeErrorFromCode_ReturnsItsMessage', () => {
    expect(getSaveErrorMessage(new TypeError('x is undefined'), 'Fallback')).toBe('x is undefined')
  })

  it('getSaveErrorMessage_ServerError_ReturnsItsMessage', () => {
    expect(getSaveErrorMessage(new Error('Category is inactive'), 'Fallback')).toBe('Category is inactive')
  })

  it('getSaveErrorMessage_NonError_ReturnsFallback', () => {
    expect(getSaveErrorMessage('boom', 'Fallback')).toBe('Fallback')
  })
})

describe('getDeleteErrorMessage', () => {
  it('names the connection for a network failure and keeps the server message otherwise', () => {
    expect(getDeleteErrorMessage(new ApiError('Failed to fetch', 0), 'Failed to delete')).toBe(
      'Could not delete. Check the connection and try again.',
    )
    expect(getDeleteErrorMessage(new ApiError('Income not found.', 404), 'Failed to delete')).toBe('Income not found.')
    expect(getDeleteErrorMessage('boom', 'Failed to delete')).toBe('Failed to delete')
  })
})

describe('formatCurrency', () => {
  it('formats an amount in its own currency, with the sign before the symbol', () => {
    expect(formatCurrency(2344.37, 'GBP')).toBe('£2,344.37')
    expect(formatCurrency(-10.25, 'GBP')).toBe('-£10.25')
    expect(formatCurrency(5, 'EUR')).toBe('€5.00')
  })
})

describe('lastDayOfMonthIsoDate', () => {
  it.each([
    [2026, 9, '2026-09-30'],
    [2024, 2, '2024-02-29'],
    [2025, 12, '2025-12-31'],
  ])('gives the last day of %i-%i', (year, month, expected) => {
    expect(lastDayOfMonthIsoDate(year, month)).toBe(expected)
  })
})

describe('sumPence', () => {
  it('adds each amount rounded to pence, so binary fractions do not drift', () => {
    expect(sumPence([{ value: 0.1 }, { value: 0.2 }, { value: 1.23 }], (item) => item.value)).toBe(153)
  })

  it('is zero for no items', () => {
    expect(sumPence([], () => 1)).toBe(0)
  })
})

describe('formatShortDateUtc', () => {
  it.each([null, undefined, ''])('shows nothing for %j', (value) => {
    expect(formatShortDateUtc(value)).toBe('')
  })
})

describe('formatMonthKey', () => {
  it('shows the month and year as MM/yyyy', () => {
    expect(formatMonthKey(new Date(2026, 0, 15))).toBe('01/2026')
  })
})

describe('signClass', () => {
  it.each([
    [1, 'amount--green'],
    [0.005, 'amount--green'],
    [0, ''],
    [0.004, ''],
    [-0.004, ''],
    [-0.005, 'amount--red'],
    [-1, 'amount--red'],
  ])('marks %s as %s', (value, expected) => {
    expect(signClass(value, 'amount')).toBe(expected)
  })

  it.each([
    [0.004, 'amount--green'],
    [-0.004, 'amount--red'],
    [0.00004, ''],
  ])('marks the fraction %s shown as a percentage as %s', (value, expected) => {
    expect(signClass(value, 'amount', 100)).toBe(expected)
  })
})

describe('parseValidatedNumber', () => {
  it('reads blank text as no number', () => {
    expect(parseValidatedNumber('  ')).toBeNull()
  })

  it.each(['0x10', 'Infinity', '1e400', '0,123', 'abc', '+5'])('reads %s, which is not a number, as no number', (value) => {
    expect(parseValidatedNumber(value)).toBeNull()
  })

  it.each([
    ['12', 12],
    ['-1.5', -1.5],
    ['.5', 0.5],
    [' 7 ', 7],
    ['5e-7', 0.0000005],
    ['1,234.5', 1234.5],
    ['12,5', 12.5],
  ])('reads %j as %s', (value, expected) => {
    expect(parseValidatedNumber(value)).toBe(expected)
  })

  it.each([
    ['-1', null],
    ['0', 0],
  ])('reads %s with a minimum of 0 as %s', (value, expected) => {
    expect(parseValidatedNumber(value, { min: 0 })).toBe(expected)
  })

  it.each([
    ['100', 100],
    ['100.01', null],
  ])('reads %s with a maximum of 100 as %s', (value, expected) => {
    expect(parseValidatedNumber(value, { max: 100 })).toBe(expected)
  })
})

describe('Brazilian formatters', () => {
  it('format the Brazilian way whatever the browser language', () => {
    expect(formatBrazilianCurrency(1234.56)).toBe('R$\u00a01.234,56')
    expect(formatBrazilianNumber(3744.9)).toBe('3.744,90')
    expect(formatBrazilianNumber(0)).toBe('0,00')
  })
})
