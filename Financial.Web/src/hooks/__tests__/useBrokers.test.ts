import { act, renderHook, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { BrokerDto } from '../../api/types'
import { useBrokers } from '../useBrokers'

const { getAdminBrokersMock, createBrokerMock, updateBrokerMock, setCostBasisMethodMock, deleteBrokerMock } =
  vi.hoisted(() => ({
    getAdminBrokersMock: vi.fn<FinancialApiClient['getAdminBrokers']>(),
    createBrokerMock: vi.fn<FinancialApiClient['createBroker']>(),
    updateBrokerMock: vi.fn<FinancialApiClient['updateBroker']>(),
    setCostBasisMethodMock: vi.fn<FinancialApiClient['setCostBasisMethod']>(),
    deleteBrokerMock: vi.fn<FinancialApiClient['deleteBroker']>(),
  }))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: {
    getAdminBrokers: getAdminBrokersMock,
    createBroker: createBrokerMock,
    updateBroker: updateBrokerMock,
    setCostBasisMethod: setCostBasisMethodMock,
    deleteBroker: deleteBrokerMock,
  } as Partial<FinancialApiClient>,
}))

const BROKERS: BrokerDto[] = [
  { name: 'XPI', currency: 'BRL', status: 'Active', portfolioCount: 2, costBasisMethod: 'AverageCost', legalName: null, cnpj: null, includeInTithe: false },
  { name: 'Avenue', currency: 'USD', status: 'Historic', portfolioCount: 0, costBasisMethod: 'AverageCost', legalName: null, cnpj: null, includeInTithe: false },
]

describe('useBrokers', () => {
  beforeEach(() => {
    getAdminBrokersMock.mockReset()
    createBrokerMock.mockReset()
    updateBrokerMock.mockReset()
    setCostBasisMethodMock.mockReset()
    deleteBrokerMock.mockReset()
    getAdminBrokersMock.mockResolvedValue(BROKERS)
  })

  it('fetches the broker list once on mount', async () => {
    const { result } = renderHook(() => useBrokers())

    expect(result.current.isLoading).toBe(true)
    await waitFor(() => expect(result.current.isLoading).toBe(false))

    expect(getAdminBrokersMock).toHaveBeenCalledTimes(1)
    expect(result.current.brokers).toEqual(BROKERS)
  })

  it('surfaces a fetch error', async () => {
    getAdminBrokersMock.mockRejectedValue(new Error('Network down'))
    const { result } = renderHook(() => useBrokers())

    await waitFor(() => expect(result.current.isLoading).toBe(false))

    expect(result.current.error).toBe('Network down')
  })

  it('createBroker calls the API and re-fetches the list', async () => {
    createBrokerMock.mockResolvedValue({
      name: 'New Broker',
      currency: 'BRL',
      status: 'Active',
      portfolioCount: 0,
      costBasisMethod: 'AverageCost',
      legalName: null,
      cnpj: null,
      includeInTithe: false,
    })
    const { result } = renderHook(() => useBrokers())
    await waitFor(() => expect(result.current.isLoading).toBe(false))

    await act(async () => {
      await result.current.createBroker({ name: 'New Broker', currency: 'BRL', costBasisMethod: null, legalName: null, cnpj: null, includeInTithe: false })
    })

    expect(createBrokerMock).toHaveBeenCalledWith({ name: 'New Broker', currency: 'BRL', costBasisMethod: null, legalName: null, cnpj: null, includeInTithe: false })
    await waitFor(() => expect(getAdminBrokersMock).toHaveBeenCalledTimes(2))
  })

  it('updateBroker calls the API and re-fetches the list', async () => {
    updateBrokerMock.mockResolvedValue({
      name: 'XPI Renamed',
      currency: 'USD',
      status: 'Active',
      portfolioCount: 2,
      costBasisMethod: 'AverageCost',
      legalName: null,
      cnpj: null,
      includeInTithe: false,
    })
    const { result } = renderHook(() => useBrokers())
    await waitFor(() => expect(result.current.isLoading).toBe(false))

    await act(async () => {
      await result.current.updateBroker('XPI', { name: 'XPI Renamed', currency: 'USD', legalName: null, cnpj: null, includeInTithe: false })
    })

    expect(updateBrokerMock).toHaveBeenCalledWith('XPI', { name: 'XPI Renamed', currency: 'USD', legalName: null, cnpj: null, includeInTithe: false }, undefined)
    await waitFor(() => expect(getAdminBrokersMock).toHaveBeenCalledTimes(2))
  })

  it('setCostBasisMethod calls the API and re-fetches the list', async () => {
    setCostBasisMethodMock.mockResolvedValue({
      name: 'XPI',
      currency: 'BRL',
      status: 'Active',
      portfolioCount: 2,
      costBasisMethod: 'FIFO',
      legalName: null,
      cnpj: null,
      includeInTithe: false,
    })
    const { result } = renderHook(() => useBrokers())
    await waitFor(() => expect(result.current.isLoading).toBe(false))

    await act(async () => {
      await result.current.setCostBasisMethod('XPI', 'FIFO')
    })

    expect(setCostBasisMethodMock).toHaveBeenCalledWith('XPI', { method: 'FIFO' }, undefined)
    await waitFor(() => expect(getAdminBrokersMock).toHaveBeenCalledTimes(2))
  })

  it('deleteBroker calls the API and re-fetches the list', async () => {
    deleteBrokerMock.mockResolvedValue(undefined)
    const { result } = renderHook(() => useBrokers())
    await waitFor(() => expect(result.current.isLoading).toBe(false))

    act(() => result.current.deleteBroker('Avenue'))

    await waitFor(() => expect(result.current.deletingName).toBeNull())
    expect(deleteBrokerMock).toHaveBeenCalledWith('Avenue')
    await waitFor(() => expect(getAdminBrokersMock).toHaveBeenCalledTimes(2))
  })

  it('surfaces a delete error without re-fetching', async () => {
    deleteBrokerMock.mockRejectedValue(new Error('Cannot delete a broker that still has portfolios.'))
    const { result } = renderHook(() => useBrokers())
    await waitFor(() => expect(result.current.isLoading).toBe(false))

    act(() => result.current.deleteBroker('XPI'))

    await waitFor(() => expect(result.current.deleteError).toBe('Cannot delete a broker that still has portfolios.'))
    expect(getAdminBrokersMock).toHaveBeenCalledTimes(1)
  })
})
