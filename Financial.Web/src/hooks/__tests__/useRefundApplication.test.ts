import { act, renderHook, waitFor } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api/apiError'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { RefundApplicationDto } from '../../api/types'
import { CARD_CREDIT, DECEMBER_STATEMENT, REFUND, refundApplication, refundTarget, ROBERT_DYAS } from '../../test/refundApplication'
import { deferred } from '../../test-utils/deferred'
import { pinDate } from '../../test-utils/pinDate'
import { useRefundApplication } from '../useRefundApplication'

const { getRefundApplicationMock, applyRefundMock, removeRefundChoiceMock } = vi.hoisted(() => ({
  getRefundApplicationMock: vi.fn<FinancialApiClient['getRefundApplication']>(),
  applyRefundMock: vi.fn<FinancialApiClient['applyRefund']>(),
  removeRefundChoiceMock: vi.fn<FinancialApiClient['removeRefundChoice']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: {
    getRefundApplication: getRefundApplicationMock,
    applyRefund: applyRefundMock,
    removeRefundChoice: removeRefundChoiceMock,
  } as Partial<FinancialApiClient>,
}))

const STATEMENT_KEY = '2026-12'
const OFFER_KEY = 'c1'
const CREDIT_KEY = 'credit'

async function openWith(application: RefundApplicationDto = refundApplication()) {
  getRefundApplicationMock.mockResolvedValue(application)
  const onSaved = vi.fn<(message: string) => void>()
  const { result } = renderHook(() => useRefundApplication(onSaved))
  act(() => result.current.open(REFUND))
  await waitFor(() => expect(result.current.application).toEqual(application))
  return { result, onSaved }
}

describe('useRefundApplication', () => {
  beforeEach(() => {
    pinDate('2026-12-16T12:00:00+00:00')
    getRefundApplicationMock.mockReset()
    applyRefundMock.mockReset()
    removeRefundChoiceMock.mockReset()
  })

  afterEach(() => {
    vi.useRealTimers()
  })

  it('[AC P74-F05-refund-applications-01] offers the suggested amounts, including only the rows that have one', async () => {
    const { result } = await openWith()

    expect(getRefundApplicationMock).toHaveBeenCalledWith('r1')
    expect(result.current.rows.map(({ name, amount, included }) => [name, amount, included])).toEqual([
      ['December statement', '60.00', true],
      ['Robert Dyas (0% until 5 Feb 2027)', '20.00', true],
      ['Card credit', '0.00', false],
    ])
    expect(result.current).toMatchObject({ includedCount: 2, notApplied: 0, hasChoice: false, isDirty: false })
  })

  it('opens with the amounts of an earlier choice, leaving out the rows it did not use', async () => {
    const { result } = await openWith(
      refundApplication({ status: 'PartlyApplied', notApplied: 5, targets: [{ ...DECEMBER_STATEMENT, appliedAmount: 55.5 }, ROBERT_DYAS, CARD_CREDIT] }),
    )

    expect(result.current.rows.map(({ amount, included }) => [amount, included])).toEqual([
      ['55.50', true],
      ['20.00', false],
      ['0.00', false],
    ])
    expect(result.current).toMatchObject({ hasChoice: true, isDirty: false, notApplied: 24.5 })
  })

  it('names the month of open statements only when there are several', async () => {
    const open = (month: number) => refundTarget({ kind: 'NewPurchases', year: 2027, month, owed: 10 })
    const several = await openWith(refundApplication({ targets: [open(1), open(2)] }))
    const single = await openWith(refundApplication({ targets: [open(1)] }))

    expect(several.result.current.rows.map((row) => row.name)).toEqual(['Not yet on a statement (January 2027)', 'Not yet on a statement (February 2027)'])
    expect(single.result.current.rows.map((row) => row.name)).toEqual(['Not yet on a statement'])
  })

  it('[AC P74-F05-refund-applications-03] applies the edited amounts of the ticked rows in one request, then closes', async () => {
    const { result, onSaved } = await openWith()
    applyRefundMock.mockResolvedValue(refundApplication({ status: 'PartlyApplied' }))
    act(() => result.current.setIncluded(OFFER_KEY, false))
    act(() => result.current.setAmount(STATEMENT_KEY, '45.5'))
    act(() => result.current.setAmount(CREDIT_KEY, '10'))
    act(() => result.current.setIncluded(CREDIT_KEY, true))
    expect(result.current).toMatchObject({ isDirty: true, includedCount: 2, notApplied: 24.5 })

    await act(async () => result.current.apply())

    expect(applyRefundMock.mock.calls).toEqual([
      [
        'r1',
        {
          targets: [
            { kind: 'Statement', year: 2026, month: 12, chargeId: null, amount: 45.5 },
            { kind: 'Credit', year: null, month: null, chargeId: null, amount: 10 },
          ],
        },
      ],
    ])
    expect(onSaved.mock.calls).toEqual([['Refund applied']])
    expect(result.current.isOpen).toBe(false)
  })

  it('opens again with the loaded amounts after changed ones are closed', async () => {
    const { result } = await openWith()
    act(() => result.current.setAmount(STATEMENT_KEY, '12'))
    act(() => result.current.setIncluded(OFFER_KEY, false))
    act(() => result.current.close())

    act(() => result.current.open(REFUND))
    await waitFor(() => expect(result.current.rows).toHaveLength(3))

    expect(result.current.rows.map(({ amount, included }) => [amount, included])).toEqual([
      ['60.00', true],
      ['20.00', true],
      ['0.00', false],
    ])
    expect(result.current.isDirty).toBe(false)
  })

  it('is no longer changed once an edit is put back', async () => {
    const { result } = await openWith()

    act(() => result.current.setIncluded(OFFER_KEY, false))
    expect(result.current.isDirty).toBe(true)
    act(() => result.current.setIncluded(OFFER_KEY, true))

    expect(result.current.isDirty).toBe(false)
  })

  it.each([
    ['nothing', ''],
    ['zero', '0'],
    ['a negative amount', '-5'],
    ['three decimals', '1.005'],
  ])('[AC P74-F05-refund-applications-06] refuses %s in a ticked row and sends nothing', async (_, amount) => {
    const { result } = await openWith()
    act(() => result.current.setAmount(STATEMENT_KEY, amount))

    act(() => result.current.apply())

    expect(result.current.rows.map((row) => row.error)).toEqual(['Enter an amount greater than 0, or untick the row.', undefined, undefined])
    expect(applyRefundMock).not.toHaveBeenCalled()
  })

  it('[AC P74-F05-refund-applications-06] refuses more than a row owes, and clears the message once the row changes', async () => {
    const { result } = await openWith()
    act(() => result.current.setAmount(OFFER_KEY, '97.95'))

    act(() => result.current.apply())
    expect(result.current.rows[1].error).toBe('Robert Dyas (0% until 5 Feb 2027) only owes £97.94.')
    act(() => result.current.setAmount(OFFER_KEY, '20'))

    expect(result.current.rows[1].error).toBeUndefined()
    expect(applyRefundMock).not.toHaveBeenCalled()
  })

  it('[AC P74-F05-refund-applications-06] refuses a total of one penny more than the refund', async () => {
    const { result } = await openWith()
    act(() => result.current.setAmount(OFFER_KEY, '20.01'))

    act(() => result.current.apply())

    expect(result.current.saveError).toBe('You can apply at most £80.00 of this refund.')
    expect(applyRefundMock).not.toHaveBeenCalled()
  })

  it('[AC P74-F05-refund-applications-03] leaves the refund not applied with an empty list', async () => {
    const { result, onSaved } = await openWith()
    applyRefundMock.mockResolvedValue(refundApplication({ status: 'NotApplied' }))

    await act(async () => result.current.leaveNotApplied())

    expect(applyRefundMock.mock.calls).toEqual([['r1', { targets: [] }]])
    expect(onSaved.mock.calls).toEqual([['Refund left not applied']])
  })

  it('[AC P74-F05-refund-applications-07] removes an earlier choice', async () => {
    const { result, onSaved } = await openWith(refundApplication({ status: 'NotApplied', notApplied: 80 }))
    removeRefundChoiceMock.mockResolvedValue(refundApplication())

    await act(async () => result.current.removeChoice())

    expect(removeRefundChoiceMock.mock.calls).toEqual([['r1']])
    expect(onSaved.mock.calls).toEqual([['Refund choice removed']])
    expect(result.current.isOpen).toBe(false)
  })

  it('shows why the server refused, loads the new figures and keeps the edited amounts', async () => {
    const { result, onSaved } = await openWith()
    act(() => result.current.setAmount(OFFER_KEY, '15'))
    applyRefundMock.mockRejectedValue(new ApiError('December statement only owes £40.00.', 400))
    getRefundApplicationMock.mockResolvedValue(refundApplication({ targets: [{ ...DECEMBER_STATEMENT, owed: 40, suggestedAmount: 40 }, ROBERT_DYAS, CARD_CREDIT] }))

    await act(async () => result.current.apply())

    expect(result.current.saveError).toBe('December statement only owes £40.00.')
    expect(result.current.rows.map(({ target, amount }) => [target.owed, amount])).toEqual([
      [40, '40.00'],
      [97.94, '15'],
      [null, '0.00'],
    ])
    expect(result.current).toMatchObject({ isOpen: true, saving: null })
    expect(onSaved).not.toHaveBeenCalled()
  })

  it.each([
    ['applying', "The refund couldn't be applied. Try again.", (panel: ReturnType<typeof useRefundApplication>) => panel.apply()],
    ['removing', "The refund's choice couldn't be removed. Try again.", (panel: ReturnType<typeof useRefundApplication>) => panel.removeChoice()],
  ])('keeps the panel and its amounts when %s fails on the server', async (_, message, save) => {
    const { result } = await openWith()
    act(() => result.current.setAmount(STATEMENT_KEY, '30'))
    applyRefundMock.mockRejectedValue(new ApiError('Request failed', 500))
    removeRefundChoiceMock.mockRejectedValue(new ApiError('Request failed', 500))

    await act(async () => save(result.current))

    expect(result.current.saveError).toBe(message)
    expect(result.current.rows[0].amount).toBe('30')
    expect(getRefundApplicationMock).toHaveBeenCalledOnce()
  })

  it('sends one request while another is being saved', async () => {
    const { result } = await openWith()
    const pending = deferred<RefundApplicationDto>()
    applyRefundMock.mockReturnValue(pending.promise)

    act(() => result.current.apply())
    act(() => result.current.leaveNotApplied())
    act(() => result.current.removeChoice())
    act(() => result.current.apply())

    expect(result.current.saving).toBe('apply')
    expect(applyRefundMock).toHaveBeenCalledOnce()
    expect(removeRefundChoiceMock).not.toHaveBeenCalled()
  })

  it('leaves a refund opened meanwhile alone when an earlier save ends', async () => {
    const { result, onSaved } = await openWith()
    const pending = deferred<RefundApplicationDto>()
    applyRefundMock.mockReturnValue(pending.promise)
    act(() => result.current.apply())
    act(() => result.current.open({ ...REFUND, id: 'r2' }))

    await act(async () => pending.resolve(refundApplication()))

    expect(result.current.refundId).toBe('r2')
    expect(onSaved).toHaveBeenCalledWith('Refund applied')
  })

  it('loads again after a load error', async () => {
    getRefundApplicationMock.mockRejectedValueOnce(new ApiError('Down', 500)).mockResolvedValueOnce(refundApplication())
    const { result } = renderHook(() => useRefundApplication(vi.fn()))
    act(() => result.current.open(REFUND))
    await waitFor(() => expect(result.current.loadError).toBe('Down'))

    act(() => result.current.retry())

    await waitFor(() => expect(result.current.rows).toHaveLength(3))
    expect(result.current.loadError).toBeNull()
  })
})
