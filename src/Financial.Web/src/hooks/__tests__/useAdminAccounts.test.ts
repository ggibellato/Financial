import { act, renderHook, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { AccountTemplateDto, CategoryDto } from '../../api/types'
import { account, cardAccount, potsAccount, settlementAccount } from '../../test/account'
import { useAdminAccounts } from '../useAdminAccounts'
import { category } from '../../test/category'

const { getAccountsMock, getAccountTemplatesMock, getCategoriesMock, createAccountMock, updateAccountMock, deleteAccountMock } = vi.hoisted(
  () => ({
    getAccountsMock: vi.fn<FinancialApiClient['getAccounts']>(),
    getAccountTemplatesMock: vi.fn<FinancialApiClient['getAccountTemplates']>(),
    getCategoriesMock: vi.fn<FinancialApiClient['getCategories']>(),
    createAccountMock: vi.fn<FinancialApiClient['createAccount']>(),
    updateAccountMock: vi.fn<FinancialApiClient['updateAccount']>(),
    deleteAccountMock: vi.fn<FinancialApiClient['deleteAccount']>(),
  }),
)

vi.mock('../../api/financialApiClient', () => ({
  apiClient: {
    getAccounts: getAccountsMock,
    getAccountTemplates: getAccountTemplatesMock,
    getCategories: getCategoriesMock,
    createAccount: createAccountMock,
    updateAccount: updateAccountMock,
    deleteAccount: deleteAccountMock,
  } as Partial<FinancialApiClient>,
}))

const BARCLAYS = account({ id: 'a1', name: 'Barclays', hasRecords: true, openingBalance: 10, roundUpEnabled: true })
const TEMPLATES: AccountTemplateDto[] = [
  { name: 'Bank', currencies: ['GBP'], capabilities: ['HasOpeningBalance', 'SupportsRoundUp'] },
]
const CATEGORIES: CategoryDto[] = [category('c1', 'Reserva', { hasReferences: true })]

describe('useAdminAccounts', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    getAccountsMock.mockResolvedValue([BARCLAYS])
    getAccountTemplatesMock.mockResolvedValue(TEMPLATES)
    getCategoriesMock.mockResolvedValue(CATEGORIES)
  })

  it('loads the accounts, the templates and the categories together', async () => {
    const { result } = renderHook(() => useAdminAccounts())

    expect(result.current.isLoading).toBe(true)
    await waitFor(() => expect(result.current.isLoading).toBe(false))

    expect(result.current.accounts).toEqual([BARCLAYS])
    expect(result.current.templates).toEqual(TEMPLATES)
    expect(result.current.categories).toEqual(CATEGORIES)
  })

  it('surfaces a load error when the templates fail, and retry loads again', async () => {
    getAccountTemplatesMock.mockRejectedValueOnce(new Error('Network down'))
    const { result } = renderHook(() => useAdminAccounts())
    await waitFor(() => expect(result.current.error).toBe('Network down'))

    act(() => result.current.retry())

    await waitFor(() => expect(result.current.templates).toEqual(TEMPLATES))
    expect(result.current.error).toBeNull()
    expect(getAccountsMock).toHaveBeenCalledTimes(2)
  })

  it('creates an account and refreshes the list', async () => {
    const monzo = account({ id: 'a2', name: 'Monzo' })
    createAccountMock.mockResolvedValue(monzo)
    const { result } = renderHook(() => useAdminAccounts())
    await waitFor(() => expect(result.current.isLoading).toBe(false))
    getAccountsMock.mockResolvedValue([BARCLAYS, monzo])
    const request = { templateName: 'Bank', name: 'Monzo', currency: 'GBP', openingBalance: 0, balanceStartDate: '2026-10-24', roundUpEnabled: false, cashbackEnabled: null, cashbackRatePercent: null, roundUpDestination: null, cashbackDestination: null, categoryId: null, savings: null, currencies: null, otherParticipant: null, statementClosingDay: null, paymentDueDays: null, tracksZeroPercentOffers: false, zeroPercentOfferMinimumPurchase: null, zeroPercentOfferMonths: null, minimumPaymentPercentage: null, lowestMinimumPayment: null, tracksPendingCharges: false }

    await act(() => result.current.createAccount(request))

    expect(createAccountMock).toHaveBeenCalledWith(request)
    expect(result.current.accounts).toEqual([BARCLAYS, monzo])
  })

  it('updates an account and refreshes the list', async () => {
    updateAccountMock.mockResolvedValue(BARCLAYS)
    const { result } = renderHook(() => useAdminAccounts())
    await waitFor(() => expect(result.current.isLoading).toBe(false))
    const request = { templateName: 'Bank', name: 'Barclays UK', currency: 'GBP', openingBalance: 10, balanceStartDate: '2026-01-01', roundUpEnabled: true, cashbackEnabled: null, cashbackRatePercent: null, roundUpDestination: null, cashbackDestination: null, categoryId: null, savings: null, currencies: null, otherParticipant: null, statementClosingDay: null, paymentDueDays: null, tracksZeroPercentOffers: false, zeroPercentOfferMinimumPurchase: null, zeroPercentOfferMonths: null, minimumPaymentPercentage: null, lowestMinimumPayment: null, tracksPendingCharges: false, isActive: true }

    await act(() => result.current.updateAccount('a1', request))

    expect(updateAccountMock).toHaveBeenCalledWith('a1', request)
    expect(getAccountsMock).toHaveBeenCalledTimes(2)
  })

  it('deactivates an account by sending its current values with isActive false', async () => {
    updateAccountMock.mockResolvedValue({ ...BARCLAYS, isActive: false })
    const { result } = renderHook(() => useAdminAccounts())
    await waitFor(() => expect(result.current.isLoading).toBe(false))

    await act(() => result.current.deactivateAccount(BARCLAYS))

    expect(updateAccountMock).toHaveBeenCalledWith('a1', {
      templateName: 'Bank',
      name: 'Barclays',
      currency: 'GBP',
      currencies: ['GBP'],
      otherParticipant: null,
      openingBalance: 10,
      balanceStartDate: '2026-01-01',
      roundUpEnabled: true,
      cashbackEnabled: false,
      cashbackRatePercent: null,
      roundUpDestination: null,
      cashbackDestination: null,
      categoryId: null,
      savings: null,
      statementClosingDay: null,
      paymentDueDays: null,
      tracksZeroPercentOffers: false,
      zeroPercentOfferMinimumPurchase: null,
      zeroPercentOfferMonths: null,
      minimumPaymentPercentage: null,
      lowestMinimumPayment: null,
      tracksPendingCharges: false,
      isActive: false,
    })
  })

  it("keeps a card's 0% offer and minimum payment rules when deactivating it", async () => {
    const paypal = cardAccount({
      id: 'c5',
      name: 'Paypal Credit',
      tracksZeroPercentOffers: true,
      zeroPercentOfferMinimumPurchase: 99,
      zeroPercentOfferMonths: 4,
      minimumPaymentPercentage: 2,
      lowestMinimumPayment: 5,
    })
    updateAccountMock.mockResolvedValue({ ...paypal, isActive: false })
    const { result } = renderHook(() => useAdminAccounts())
    await waitFor(() => expect(result.current.isLoading).toBe(false))

    await act(() => result.current.deactivateAccount(paypal))

    expect(updateAccountMock).toHaveBeenCalledWith(
      'c5',
      expect.objectContaining({
        tracksZeroPercentOffers: true,
        zeroPercentOfferMinimumPurchase: 99,
        zeroPercentOfferMonths: 4,
        minimumPaymentPercentage: 2,
        lowestMinimumPayment: 5,
        isActive: false,
      }),
    )
  })

  it('keeps a card tracking pending charges when deactivating it', async () => {
    const amex = cardAccount({ id: 'c6', name: 'Amex', tracksPendingCharges: true })
    updateAccountMock.mockResolvedValue({ ...amex, isActive: false })
    const { result } = renderHook(() => useAdminAccounts())
    await waitFor(() => expect(result.current.isLoading).toBe(false))

    await act(() => result.current.deactivateAccount(amex))

    expect(updateAccountMock).toHaveBeenCalledWith('c6', expect.objectContaining({ tracksPendingCharges: true, isActive: false }))
  })

  it("keeps a card's statement closing day and due days when deactivating it", async () => {
    const paypal = cardAccount({ id: 'c5', name: 'Paypal Credit', statementClosingDay: 5, paymentDueDays: 25 })
    updateAccountMock.mockResolvedValue({ ...paypal, isActive: false })
    const { result } = renderHook(() => useAdminAccounts())
    await waitFor(() => expect(result.current.isLoading).toBe(false))

    await act(() => result.current.deactivateAccount(paypal))

    expect(updateAccountMock).toHaveBeenCalledWith(
      'c5',
      expect.objectContaining({ statementClosingDay: 5, paymentDueDays: 25, isActive: false }),
    )
  })

  it("echoes a Settlement account's currencies and other participant when deactivating it", async () => {
    const mae = settlementAccount({ id: 's1', name: 'Mãe' })
    updateAccountMock.mockResolvedValue({ ...mae, isActive: false })
    const { result } = renderHook(() => useAdminAccounts())
    await waitFor(() => expect(result.current.isLoading).toBe(false))

    await act(() => result.current.deactivateAccount(mae))

    expect(updateAccountMock).toHaveBeenCalledWith(
      's1',
      expect.objectContaining({ currency: 'BRL', currencies: ['BRL', 'GBP'], otherParticipant: 'Mãe', isActive: false }),
    )
  })

  it("keeps a Pots account's category when deactivating it", async () => {
    const reserva = potsAccount({ id: 'p1', name: 'Reserva', categoryId: 'c1' })
    updateAccountMock.mockResolvedValue({ ...reserva, isActive: false })
    const { result } = renderHook(() => useAdminAccounts())
    await waitFor(() => expect(result.current.isLoading).toBe(false))

    await act(() => result.current.deactivateAccount(reserva))

    expect(updateAccountMock).toHaveBeenCalledWith('p1', expect.objectContaining({ categoryId: 'c1', isActive: false }))
  })

  it('deletes an account and refreshes the list', async () => {
    deleteAccountMock.mockResolvedValue(undefined)
    const { result } = renderHook(() => useAdminAccounts())
    await waitFor(() => expect(result.current.isLoading).toBe(false))
    getAccountsMock.mockResolvedValue([])

    const onDeleted = vi.fn()

    act(() => result.current.deleteAccount('a1', onDeleted))

    await waitFor(() => expect(result.current.accounts).toEqual([]))
    expect(deleteAccountMock).toHaveBeenCalledWith('a1')
    expect(onDeleted).toHaveBeenCalledOnce()
  })

  it('reports a failed delete as the delete error without refreshing the list', async () => {
    deleteAccountMock.mockRejectedValue(new Error('Barclays has transactions or is linked to an asset line, investment account or income source, so it cannot be deleted. Deactivate it instead.'))
    const { result } = renderHook(() => useAdminAccounts())
    await waitFor(() => expect(result.current.isLoading).toBe(false))

    const onDeleted = vi.fn()

    act(() => result.current.deleteAccount('a1', onDeleted))

    await waitFor(() => expect(result.current.deleteError).not.toBeNull())
    expect(onDeleted).not.toHaveBeenCalled()
    expect(result.current.deleteError).toBe('Barclays has transactions or is linked to an asset line, investment account or income source, so it cannot be deleted. Deactivate it instead.')
    expect(result.current.deletingId).toBeNull()
    expect(getAccountsMock).toHaveBeenCalledTimes(1)
  })
})
