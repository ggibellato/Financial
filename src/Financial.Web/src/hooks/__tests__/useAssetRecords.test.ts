import { act, renderHook, waitFor } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { AssetRecordDto } from '../../api/types'
import { assetRecord, CHIP_LINE, COVER_LINE, JANUARY_RECORD, JULY_RECORD, NEW_ASSET_RECORD, RECORD_SUMMARIES, STARTED_ASSET_RECORD } from '../../test/assetRecord'
import { deferred } from '../../test-utils/deferred'
import { pinDate } from '../../test-utils/pinDate'
import { useAssetRecords } from '../useAssetRecords'

const { getAssetRecordsMock, getNewAssetRecordMock, getAssetRecordMock, createAssetRecordMock, updateAssetRecordMock, deleteAssetRecordMock } =
  vi.hoisted(() => ({
    getAssetRecordsMock: vi.fn<FinancialApiClient['getAssetRecords']>(),
    getNewAssetRecordMock: vi.fn<FinancialApiClient['getNewAssetRecord']>(),
    getAssetRecordMock: vi.fn<FinancialApiClient['getAssetRecord']>(),
    createAssetRecordMock: vi.fn<FinancialApiClient['createAssetRecord']>(),
    updateAssetRecordMock: vi.fn<FinancialApiClient['updateAssetRecord']>(),
    deleteAssetRecordMock: vi.fn<FinancialApiClient['deleteAssetRecord']>(),
  }))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: {
    getAssetRecords: getAssetRecordsMock,
    getNewAssetRecord: getNewAssetRecordMock,
    getAssetRecord: getAssetRecordMock,
    createAssetRecord: createAssetRecordMock,
    updateAssetRecord: updateAssetRecordMock,
    deleteAssetRecord: deleteAssetRecordMock,
  } as Partial<FinancialApiClient>,
}))

function mockSavedRecords() {
  vi.resetAllMocks()
  getAssetRecordsMock.mockResolvedValue(RECORD_SUMMARIES)
  getNewAssetRecordMock.mockResolvedValue(NEW_ASSET_RECORD)
  getAssetRecordMock.mockImplementation((id) => Promise.resolve(id === 'r2' ? JANUARY_RECORD : JULY_RECORD))
  deleteAssetRecordMock.mockResolvedValue(undefined)
}

async function renderLoaded() {
  const { result } = renderHook(() => useAssetRecords())
  await waitFor(() => expect(result.current.isLoading).toBe(false))
  return result
}

async function saveAndUpdate(result: Awaited<ReturnType<typeof renderLoaded>>) {
  await act(() => result.current.save())
  await act(async () => result.current.updateQuestion?.update())
}

describe('useAssetRecords', () => {
  beforeEach(mockSavedRecords)
  afterEach(() => vi.useRealTimers())

  it('opens the newest record', async () => {
    const result = await renderLoaded()

    expect(getAssetRecordMock).toHaveBeenCalledExactlyOnceWith('r2')
    expect(result.current.selectedId).toBe('r2')
    expect(result.current.values).toEqual({ date: '2027-01-01', amounts: { l1: '200', l2: '' } })
    expect(result.current.isDirty).toBe(false)
  })

  it('is empty without records, and a new record can be opened and closed', async () => {
    getAssetRecordsMock.mockResolvedValue([])
    const result = await renderLoaded()
    expect(result.current.record).toBeNull()

    act(() => result.current.open('new'))
    await waitFor(() => expect(result.current.record).toEqual(NEW_ASSET_RECORD))
    expect(result.current.selectedId).toBe('new')

    act(() => result.current.cancel())
    await waitFor(() => expect(result.current.record).toBeNull())
    expect(result.current.isLoading).toBe(false)
  })

  it('is changed only while what is typed differs from what was saved', async () => {
    const result = await renderLoaded()

    act(() => result.current.setAmounts({ l1: '201' }))
    expect(result.current.isDirty).toBe(true)
    act(() => result.current.setAmounts({ l1: '200' }))
    expect(result.current.isDirty).toBe(false)
    act(() => result.current.setDate('2027-01-02'))
    expect(result.current.isDirty).toBe(true)
    act(() => result.current.cancel())

    expect(result.current.values?.date).toBe('2027-01-01')
    expect(getAssetRecordMock).toHaveBeenCalledTimes(1)
  })

  it('ignores a late answer for a record that is no longer open', async () => {
    const result = await renderLoaded()
    const july = deferred<AssetRecordDto>()
    getAssetRecordMock.mockReturnValueOnce(july.promise)

    act(() => result.current.open('r1'))
    act(() => result.current.open('r2'))
    await waitFor(() => expect(result.current.record).toEqual(JANUARY_RECORD))
    await act(async () => july.resolve(JULY_RECORD))

    expect(result.current.record).toEqual(JANUARY_RECORD)
  })

  it('shows errors only after Save, and sends nothing while there is one', async () => {
    const result = await renderLoaded()

    act(() => result.current.setAmounts({ l1: 'abc' }))
    expect(result.current.errors.amounts).toEqual({})
    await act(() => result.current.save())

    expect(result.current.errors.amounts).toEqual({ l1: 'Enter a number, for example 1,234.56.' })
    expect(updateAssetRecordMock).not.toHaveBeenCalled()
  })

  it('keeps the record open after a new date, without reading it again', async () => {
    const saved = { ...JANUARY_RECORD, date: '2026-01-01' }
    updateAssetRecordMock.mockResolvedValue(saved)
    const result = await renderLoaded()

    act(() => result.current.setDate('2026-01-01'))
    await saveAndUpdate(result)

    expect(updateAssetRecordMock).toHaveBeenCalledWith('r2', { date: '2026-01-01', values: [{ assetLineId: 'l1', value: 200 }] })
    expect(result.current.records.map(({ id }) => id)).toEqual(['r1', 'r2'])
    expect(result.current.record).toEqual(saved)
    expect(result.current.isDirty).toBe(false)
    expect(getAssetRecordMock).toHaveBeenCalledTimes(1)
  })

  it('selects a record that was just created', async () => {
    createAssetRecordMock.mockResolvedValue(assetRecord({ id: 'r3', date: '2027-07-01', lines: [{ ...CHIP_LINE, value: 1 }, COVER_LINE] }))
    const result = await renderLoaded()
    act(() => result.current.open('new'))
    await waitFor(() => expect(result.current.record).toEqual(NEW_ASSET_RECORD))

    act(() => result.current.setDate('2027-07-01'))
    act(() => result.current.setAmounts({ l1: '1' }))
    await act(() => result.current.save())

    expect(result.current.selectedId).toBe('r3')
    expect(result.current.records.map(({ id }) => id)).toEqual(['r3', 'r2', 'r1'])
  })

  it('starts a new record with the values of the newest one, unchanged until something is typed', async () => {
    getNewAssetRecordMock.mockResolvedValue(STARTED_ASSET_RECORD)
    const result = await renderLoaded()
    expect(result.current.startedFrom).toBeNull()

    act(() => result.current.open('new'))
    await waitFor(() => expect(result.current.record).toEqual(STARTED_ASSET_RECORD))

    expect(result.current.values?.amounts).toEqual({ l1: '200', l2: '' })
    expect(result.current.startedFrom).toBe('2027-01-01')
    expect(result.current.isDirty).toBe(false)
    expect(result.current.updateQuestion).toBeNull()
  })

  it('names no record to start from when the new one is empty', async () => {
    const result = await renderLoaded()

    act(() => result.current.open('new'))
    await waitFor(() => expect(result.current.record).toEqual(NEW_ASSET_RECORD))

    expect(result.current.startedFrom).toBeNull()
  })

  it('asks before a changed record is updated, and sends nothing on Cancel', async () => {
    const result = await renderLoaded()
    act(() => result.current.setAmounts({ l1: '999' }))

    await act(() => result.current.save())
    expect(result.current.updateQuestion?.isOpen).toBe(true)
    act(() => result.current.updateQuestion?.cancel())

    expect(result.current.updateQuestion?.isOpen).toBe(false)
    expect(result.current.values?.amounts.l1).toBe('999')
    expect(updateAssetRecordMock).not.toHaveBeenCalled()
  })

  it.each([
    ['update', updateAssetRecordMock],
    ['addAsNew', createAssetRecordMock],
  ] as const)('sends one request when %s is pressed again while the question closes', async (choice, mock) => {
    pinDate('2027-02-03T12:00:00Z')
    const saving = deferred<AssetRecordDto>()
    mock.mockReturnValue(saving.promise)
    const result = await renderLoaded()
    act(() => result.current.setAmounts({ l1: '999' }))
    await act(() => result.current.save())

    act(() => void result.current.updateQuestion?.[choice]())
    act(() => void result.current.updateQuestion?.[choice]())
    await act(async () => saving.resolve(JANUARY_RECORD))

    expect(mock).toHaveBeenCalledOnce()
  })

  it('saves an unchanged record without asking', async () => {
    updateAssetRecordMock.mockResolvedValue(JANUARY_RECORD)
    const result = await renderLoaded()

    await act(() => result.current.save())

    expect(result.current.updateQuestion?.isOpen).toBe(false)
    expect(updateAssetRecordMock).toHaveBeenCalledOnce()
  })

  it('adds the changes as a new record without the inactive lines, and leaves the old record as it was', async () => {
    pinDate('2027-02-03T12:00:00Z')
    const oldLine = { ...COVER_LINE, assetLineId: 'l3', name: 'Flat', isActive: false, value: 0 }
    getAssetRecordMock.mockResolvedValue({ ...JANUARY_RECORD, lines: [...JANUARY_RECORD.lines, oldLine] })
    createAssetRecordMock.mockResolvedValue(assetRecord({ id: 'r3', date: '2027-02-03', lines: [{ ...CHIP_LINE, value: 999 }, COVER_LINE] }))
    const result = await renderLoaded()
    act(() => result.current.setAmounts({ l1: '999' }))

    await act(() => result.current.save())
    expect(result.current.updateQuestion).toMatchObject({ newRecordDate: '2027-02-03', leavesOutInactive: true })
    await act(async () => result.current.updateQuestion?.addAsNew())

    expect(createAssetRecordMock).toHaveBeenCalledExactlyOnceWith({ date: '2027-02-03', values: [{ assetLineId: 'l1', value: 999 }] })
    expect(updateAssetRecordMock).not.toHaveBeenCalled()
    expect(result.current.selectedId).toBe('r3')
    expect(result.current.records.map(({ id }) => id)).toEqual(['r3', 'r2', 'r1'])
    expect(result.current.updateQuestion?.isOpen).toBe(false)
  })

  it.each([
    [new Error('There is already a record for 2 Jan 2027.'), 'There is already a record for 2 Jan 2027.'],
    ['unknown', 'The record could not be saved. Try again.'],
  ])('keeps what was typed when the save fails', async (failure, message) => {
    updateAssetRecordMock.mockRejectedValue(failure)
    const result = await renderLoaded()

    act(() => result.current.setAmounts({ l1: '999' }))
    await saveAndUpdate(result)

    expect(result.current.saveError).toBe(message)
    expect(result.current.isSaving).toBe(false)
    expect(result.current.values?.amounts.l1).toBe('999')
    expect(result.current.isDirty).toBe(true)
  })

  it('says that a value is missing on Save only, not while the amount is typed again', async () => {
    const result = await renderLoaded()
    act(() => result.current.setAmounts({ l1: '' }))
    await act(() => result.current.save())
    expect(result.current.errors.record).toBe('Enter at least one value.')

    act(() => result.current.setAmounts({ l1: '5' }))
    act(() => result.current.setAmounts({ l1: '' }))

    expect(result.current.errors.record).toBeUndefined()
  })

  it('keeps the load error when a new record is asked for without the list', async () => {
    getAssetRecordsMock.mockRejectedValueOnce(new Error('Network down'))
    const result = await renderLoaded()
    expect(result.current.isListLoaded).toBe(false)

    act(() => result.current.open('new'))

    expect(result.current.isLoading).toBe(false)
    expect(result.current.error).toBe('Network down')
  })

  it('opens the newest record left after a delete', async () => {
    const result = await renderLoaded()

    act(() => result.current.deletion.request({ id: 'r2', date: '2027-01-01' }))
    act(() => result.current.deletion.confirm())

    await waitFor(() => expect(result.current.record).toEqual(JULY_RECORD))
    expect(deleteAssetRecordMock).toHaveBeenCalledWith('r2')
    expect(result.current.records.map(({ id }) => id)).toEqual(['r1'])
  })

  it.each([
    ['the list', getAssetRecordsMock, 'Unable to load the records.'],
    ['a record', getAssetRecordMock, 'Unable to load the record.'],
  ])('reports that %s could not be loaded and loads it again on retry', async (_, mock, message) => {
    mock.mockRejectedValueOnce('unknown')
    const result = await renderLoaded()
    expect(result.current.error).toBe(message)

    act(() => result.current.retry())

    await waitFor(() => expect(result.current.record).toEqual(JANUARY_RECORD))
    expect(result.current.error).toBeNull()
  })
})
