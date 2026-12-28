import { act, renderHook, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { AssetRecordDto } from '../../api/types'
import { assetRecord, assetRecordLine } from '../../test/assetRecord'
import { deferred } from '../../test-utils/deferred'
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

const CHIP = assetRecordLine({ assetLineId: 'l1', name: 'Chip', note: 'Two ISA accounts' })
const COVER = assetRecordLine({ assetLineId: 'l2', name: 'Cover', section: 'LifeInsurance' })
const JANUARY = assetRecord({ id: 'r2', date: '2027-01-01', lines: [{ ...CHIP, value: 200 }, COVER] })
const JULY = assetRecord({ id: 'r1', date: '2026-07-01', lines: [{ ...CHIP, value: 100 }, COVER] })
const NEW = assetRecord({ id: null, date: null, lines: [CHIP, COVER] })

function mockSavedRecords() {
  vi.resetAllMocks()
  getAssetRecordsMock.mockResolvedValue([{ id: 'r2', date: '2027-01-01' }, { id: 'r1', date: '2026-07-01' }])
  getNewAssetRecordMock.mockResolvedValue(NEW)
  getAssetRecordMock.mockImplementation((id) => Promise.resolve(id === 'r2' ? JANUARY : JULY))
  deleteAssetRecordMock.mockResolvedValue(undefined)
}

async function renderLoaded() {
  const view = renderHook(() => useAssetRecords())
  await waitFor(() => expect(view.result.current.isLoading).toBe(false))
  return view.result
}

describe('useAssetRecords', () => {
  beforeEach(mockSavedRecords)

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
    expect(result.current.isEmpty).toBe(true)

    act(() => result.current.open('new'))
    await waitFor(() => expect(result.current.record).toEqual(NEW))
    expect(result.current.selectedId).toBe('new')
    expect(result.current.isEmpty).toBe(false)

    act(() => result.current.cancel())
    await waitFor(() => expect(result.current.isEmpty).toBe(true))
  })

  it('is changed only while what is typed differs from what was saved', async () => {
    const result = await renderLoaded()

    act(() => result.current.setAmount('l1', '201'))
    expect(result.current.isDirty).toBe(true)
    act(() => result.current.setAmount('l1', '200'))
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
    await waitFor(() => expect(result.current.record).toEqual(JANUARY))
    await act(async () => july.resolve(JULY))

    expect(result.current.record).toEqual(JANUARY)
  })

  it('shows errors only after Save, and sends nothing while there is one', async () => {
    const result = await renderLoaded()

    act(() => result.current.setAmount('l1', 'abc'))
    expect(result.current.errors.amounts).toEqual({})
    await act(() => result.current.save())

    expect(result.current.errors.amounts).toEqual({ l1: 'Enter a number, for example 1,234.56.' })
    expect(updateAssetRecordMock).not.toHaveBeenCalled()
  })

  it('keeps the record open after a new date, without reading it again', async () => {
    const saved = { ...JANUARY, date: '2026-01-01' }
    updateAssetRecordMock.mockResolvedValue(saved)
    const result = await renderLoaded()

    act(() => result.current.setDate('2026-01-01'))
    await act(() => result.current.save())

    expect(updateAssetRecordMock).toHaveBeenCalledWith('r2', { date: '2026-01-01', values: [{ assetLineId: 'l1', value: 200 }] })
    expect(result.current.records.map(({ id }) => id)).toEqual(['r1', 'r2'])
    expect(result.current.record).toEqual(saved)
    expect(result.current.isDirty).toBe(false)
    expect(getAssetRecordMock).toHaveBeenCalledTimes(1)
  })

  it('selects a record that was just created', async () => {
    createAssetRecordMock.mockResolvedValue(assetRecord({ id: 'r3', date: '2027-07-01', lines: [{ ...CHIP, value: 1 }, COVER] }))
    const result = await renderLoaded()
    act(() => result.current.open('new'))
    await waitFor(() => expect(result.current.record).toEqual(NEW))

    act(() => result.current.setDate('2027-07-01'))
    act(() => result.current.setAmount('l1', '1'))
    await act(() => result.current.save())

    expect(result.current.selectedId).toBe('r3')
    expect(result.current.records.map(({ id }) => id)).toEqual(['r3', 'r2', 'r1'])
  })

  it.each([
    [new Error('There is already a record for 2 Jan 2027.'), 'There is already a record for 2 Jan 2027.'],
    ['unknown', 'The record could not be saved. Try again.'],
  ])('keeps what was typed when the save fails', async (failure, message) => {
    updateAssetRecordMock.mockRejectedValue(failure)
    const result = await renderLoaded()

    act(() => result.current.setAmount('l1', '999'))
    await act(() => result.current.save())

    expect(result.current.saveError).toBe(message)
    expect(result.current.isSaving).toBe(false)
    expect(result.current.values?.amounts.l1).toBe('999')
    expect(result.current.isDirty).toBe(true)
  })

  it('says that a value is missing on Save only, not while the amount is typed again', async () => {
    const result = await renderLoaded()
    act(() => result.current.setAmount('l1', ''))
    await act(() => result.current.save())
    expect(result.current.errors.record).toBe('Enter at least one value.')

    act(() => result.current.setAmount('l1', '5'))
    act(() => result.current.setAmount('l1', ''))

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

    await waitFor(() => expect(result.current.record).toEqual(JULY))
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

    await waitFor(() => expect(result.current.record).toEqual(JANUARY))
    expect(result.current.error).toBeNull()
  })
})
