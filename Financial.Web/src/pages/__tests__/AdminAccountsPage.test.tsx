import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api/apiError'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { AccountTemplateDto } from '../../api/types'
import { WithAppToaster } from '../../test/withAppToaster'
import { account, cardAccount, potsAccount, settlementAccount } from '../../test/account'
import { fireEvent, render, screen, waitFor, within } from '../../test/renderWithFluent'
import AdminAccountsPage from '../AdminAccountsPage'
import { getErrorAlert } from '../../test-utils/errorAlert'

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

const TEMPLATES: AccountTemplateDto[] = [
  { name: 'Bank', currencies: ['GBP'], capabilities: ['HasOpeningBalance', 'SupportsRoundUp'] },
]
const CREDIT_CARD_TEMPLATE: AccountTemplateDto = { name: 'CreditCard', currencies: ['GBP'], capabilities: ['HasStatements', 'HasCategories', 'ReceivesPayments'] }
const POTS_TEMPLATE: AccountTemplateDto = { name: 'Pots', currencies: ['GBP'], capabilities: ['HasPots', 'ReceivesIncomeSplit', 'CanWithdraw'] }
const SETTLEMENT_TEMPLATE: AccountTemplateDto = {
  name: 'Settlement',
  currencies: ['BRL', 'GBP'],
  capabilities: ['HasParticipants', 'MultiCurrency', 'CanSettle'],
}
const MAE = settlementAccount({ id: 's1', name: 'Mãe' })
const BARCLAYS = account({ id: 'a1', name: 'Barclays', hasRecords: true })
const CHASE = account({ id: 'a2', name: 'Chase', hasRecords: true, isActive: false })
const MONZO = account({ id: 'a3', name: 'Monzo' })
const AMEX = cardAccount({ id: 'a4', name: 'BA Amex' })

function renderPage() {
  render(<AdminAccountsPage />, { wrapper: WithAppToaster })
}

const rowOf = (name: string) => screen.getByRole('row', { name: new RegExp(name) })

describe('AdminAccountsPage', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    getAccountsMock.mockResolvedValue([BARCLAYS, CHASE, MONZO])
    getAccountTemplatesMock.mockResolvedValue(TEMPLATES)
    getCategoriesMock.mockResolvedValue([
      { id: 'c1', name: 'Holidays', active: true, isInvestment: false, isTithe: false, hasReferences: false },
    ])
  })

  it('names a card account\'s template "Credit card"', async () => {
    getAccountsMock.mockResolvedValue([BARCLAYS, AMEX])
    renderPage()

    expect(await screen.findByRole('table', { name: 'Accounts' })).toBeInTheDocument()
    expect(within(rowOf('BA Amex')).getByText('Credit card')).toBeInTheDocument()
    expect(within(rowOf('Barclays')).getByText('Bank')).toBeInTheDocument()
  })

  it('lists each account with its template, currency and status in words', async () => {
    renderPage()

    expect(await screen.findByRole('table', { name: 'Accounts' })).toBeInTheDocument()
    expect(within(rowOf('Barclays')).getByText('Bank')).toBeInTheDocument()
    expect(within(rowOf('Barclays')).getByText('GBP')).toBeInTheDocument()
    expect(within(rowOf('Barclays')).getByText('Active')).toBeInTheDocument()
    expect(within(rowOf('Chase')).getByText('Inactive')).toBeInTheDocument()
  })

  it("lists a Settlement account's currencies in the Currency cell", async () => {
    getAccountsMock.mockResolvedValue([BARCLAYS, MAE])
    renderPage()

    expect(await screen.findByRole('table', { name: 'Accounts' })).toBeInTheDocument()
    expect(within(rowOf('Mãe')).getByText('BRL, GBP')).toBeInTheDocument()
    expect(within(rowOf('Barclays')).getByText('GBP')).toBeInTheDocument()
  })

  it('creates a Settlement account sending its currencies and other participant', async () => {
    getAccountTemplatesMock.mockResolvedValue([...TEMPLATES, SETTLEMENT_TEMPLATE])
    createAccountMock.mockResolvedValue(MAE)
    renderPage()

    fireEvent.click(await screen.findByRole('button', { name: 'New account' }))
    fireEvent.change(screen.getByLabelText(/Template/), { target: { value: 'Settlement' } })
    fireEvent.change(screen.getByLabelText(/Name/), { target: { value: 'Mãe' } })
    fireEvent.click(screen.getByRole('checkbox', { name: 'BRL' }))
    fireEvent.click(screen.getByRole('checkbox', { name: 'GBP' }))
    fireEvent.change(screen.getByLabelText(/Other participant/), { target: { value: 'Mãe' } })
    fireEvent.click(screen.getByRole('button', { name: 'Add account' }))

    await waitFor(() =>
      expect(createAccountMock).toHaveBeenCalledWith({
        templateName: 'Settlement',
        name: 'Mãe',
        currency: 'BRL',
        currencies: ['BRL', 'GBP'],
        otherParticipant: 'Mãe',
        openingBalance: null,
        balanceStartDate: null,
        roundUpEnabled: null,
        cashbackEnabled: null,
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
      }),
    )
  })

  it('shows the loading state, then the empty state when there are no accounts', async () => {
    getAccountsMock.mockResolvedValue([])
    renderPage()

    expect(screen.getByText('Loading…')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'New account', description: 'Loading account templates.' })).toHaveAttribute(
      'aria-disabled',
      'true',
    )
    expect(await screen.findByText('No accounts yet.')).toBeInTheDocument()
  })

  it('shows a load error with a retry that loads again', async () => {
    getAccountsMock.mockRejectedValueOnce(new Error('Network down'))
    renderPage()

    expect(await screen.findByText('Network down')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'New account' })).toHaveAttribute('aria-disabled', 'true')
    fireEvent.click(screen.getByRole('button', { name: 'Try again' }))

    expect(await screen.findByRole('table', { name: 'Accounts' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'New account' })).not.toHaveAttribute('aria-disabled')
  })

  it('returns focus to New account when the dialog is cancelled', async () => {
    renderPage()
    await screen.findByRole('table', { name: 'Accounts' })
    const trigger = screen.getByRole('button', { name: 'New account' })
    trigger.focus()

    fireEvent.click(trigger)
    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }))

    await waitFor(() => expect(screen.queryByRole('dialog', { name: 'New account' })).not.toBeInTheDocument())
    expect(trigger).toHaveFocus()
  })

  it('[AC P60-F06-admin-accounts-page-01] creates a Bank account through New account, shows it in the grid and confirms with a toast', async () => {
    const created = account({ id: 'a4', name: 'Starling' })
    createAccountMock.mockResolvedValue(created)
    renderPage()
    await screen.findByRole('table', { name: 'Accounts' })
    getAccountsMock.mockResolvedValue([BARCLAYS, CHASE, MONZO, created])

    fireEvent.click(screen.getByRole('button', { name: 'New account' }))
    fireEvent.change(screen.getByLabelText(/Name/), { target: { value: 'Starling' } })
    fireEvent.click(screen.getByRole('button', { name: 'Add account' }))

    expect(await screen.findByText('Account created')).toBeInTheDocument()
    expect(createAccountMock).toHaveBeenCalledWith(expect.objectContaining({ templateName: 'Bank', name: 'Starling', currency: 'GBP' }))
    expect(createAccountMock.mock.calls[0][0]).not.toHaveProperty('isActive')
    expect(rowOf('Starling')).toBeInTheDocument()
    expect(screen.queryByRole('dialog', { name: 'New account' })).not.toBeInTheDocument()
  })

  it('[AC P60-F09-pots-template-and-reserva-migration-06] creates a second Pots account with its category through New account', async () => {
    getAccountTemplatesMock.mockResolvedValue([...TEMPLATES, POTS_TEMPLATE])
    const created = potsAccount({ id: 'p2', name: 'Travel', categoryId: 'c1' })
    createAccountMock.mockResolvedValue(created)
    renderPage()
    await screen.findByRole('table', { name: 'Accounts' })
    getAccountsMock.mockResolvedValue([BARCLAYS, CHASE, MONZO, created])

    fireEvent.click(screen.getByRole('button', { name: 'New account' }))
    fireEvent.change(screen.getByLabelText(/Template/), { target: { value: 'Pots' } })
    fireEvent.change(screen.getByLabelText(/Name/), { target: { value: 'Travel' } })
    fireEvent.change(screen.getByRole('combobox', { name: /^Bank expense category/ }), { target: { value: 'c1' } })
    fireEvent.click(screen.getByRole('button', { name: 'Add account' }))

    expect(await screen.findByText('Account created')).toBeInTheDocument()
    expect(createAccountMock).toHaveBeenCalledWith({
      templateName: 'Pots',
      name: 'Travel',
      currency: 'GBP',
      currencies: null,
      otherParticipant: null,
      openingBalance: null,
      balanceStartDate: null,
      roundUpEnabled: null,
      cashbackEnabled: null,
      cashbackRatePercent: null,
      roundUpDestination: null,
      cashbackDestination: null,
      categoryId: 'c1',
      savings: null,
      statementClosingDay: null,
      paymentDueDays: null,
      tracksZeroPercentOffers: false,
      zeroPercentOfferMinimumPurchase: null,
      zeroPercentOfferMonths: null,
      minimumPaymentPercentage: null,
      lowestMinimumPayment: null,
      tracksPendingCharges: false,
    })
    expect(within(rowOf('Travel')).getByText('Pots')).toBeInTheDocument()
  })

  it('[AC P74-F01-card-statement-settings-01] creates a credit card sending its statement closing day and due days', async () => {
    getAccountTemplatesMock.mockResolvedValue([...TEMPLATES, CREDIT_CARD_TEMPLATE])
    createAccountMock.mockResolvedValue(cardAccount({ id: 'c5', name: 'Paypal Credit', statementClosingDay: 5, paymentDueDays: 25 }))
    renderPage()

    fireEvent.click(await screen.findByRole('button', { name: 'New account' }))
    fireEvent.change(screen.getByLabelText(/Template/), { target: { value: 'CreditCard' } })
    fireEvent.change(screen.getByLabelText(/Name/), { target: { value: 'Paypal Credit' } })
    fireEvent.change(screen.getByRole('textbox', { name: 'Statement closes on day' }), { target: { value: '5' } })
    fireEvent.change(screen.getByRole('textbox', { name: 'Payment due days after closing' }), { target: { value: '25' } })
    fireEvent.click(screen.getByRole('button', { name: 'Add account' }))

    await waitFor(() =>
      expect(createAccountMock).toHaveBeenCalledWith(
        expect.objectContaining({ templateName: 'CreditCard', statementClosingDay: 5, paymentDueDays: 25 }),
      ),
    )
  })

  it('[AC P74-F02-zero-percent-offers-01] creates a credit card sending its 0% offer rule', async () => {
    getAccountTemplatesMock.mockResolvedValue([...TEMPLATES, CREDIT_CARD_TEMPLATE])
    createAccountMock.mockResolvedValue(cardAccount({ id: 'c5', name: 'Paypal Credit', tracksZeroPercentOffers: true }))
    renderPage()

    fireEvent.click(await screen.findByRole('button', { name: 'New account' }))
    fireEvent.change(screen.getByLabelText(/Template/), { target: { value: 'CreditCard' } })
    fireEvent.change(screen.getByLabelText(/Name/), { target: { value: 'Paypal Credit' } })
    fireEvent.click(screen.getByRole('switch', { name: 'Track 0% offers and part payments' }))
    fireEvent.click(screen.getByRole('button', { name: 'Add account' }))

    await waitFor(() =>
      expect(createAccountMock).toHaveBeenCalledWith(
        expect.objectContaining({
          templateName: 'CreditCard',
          tracksZeroPercentOffers: true,
          zeroPercentOfferMinimumPurchase: 99,
          zeroPercentOfferMonths: 4,
        }),
      ),
    )
  })

  it('[AC P76-F01-pending-charges-setting-01] creates a credit card that tracks pending charges', async () => {
    getAccountTemplatesMock.mockResolvedValue([...TEMPLATES, CREDIT_CARD_TEMPLATE])
    createAccountMock.mockResolvedValue(cardAccount({ id: 'c6', name: 'Amex', tracksPendingCharges: true }))
    renderPage()

    fireEvent.click(await screen.findByRole('button', { name: 'New account' }))
    fireEvent.change(screen.getByLabelText(/Template/), { target: { value: 'CreditCard' } })
    fireEvent.change(screen.getByLabelText(/Name/), { target: { value: 'Amex' } })
    fireEvent.click(screen.getByRole('switch', { name: 'Track pending charges' }))
    fireEvent.click(screen.getByRole('button', { name: 'Add account' }))

    await waitFor(() =>
      expect(createAccountMock).toHaveBeenCalledWith(expect.objectContaining({ templateName: 'CreditCard', tracksPendingCharges: true })),
    )
  })

  it('[AC P60-F06-admin-accounts-page-02] keeps the dialog open with the duplicate message under Name on a 409', async () => {
    createAccountMock.mockRejectedValue(new ApiError('An account named "Barclays" already exists.', 409, { code: 'duplicateName' }))
    renderPage()
    await screen.findByRole('table', { name: 'Accounts' })

    fireEvent.click(screen.getByRole('button', { name: 'New account' }))
    fireEvent.change(screen.getByLabelText(/Name/), { target: { value: 'barclays' } })
    fireEvent.click(screen.getByRole('button', { name: 'Add account' }))

    expect(await screen.findByText('An account named "Barclays" already exists.')).toBeInTheDocument()
    expect(screen.getByRole('dialog', { name: 'New account' })).toBeInTheDocument()
  })

  it('[AC P60-F06-admin-accounts-page-03] edits an account with records with template and currency read-only, then toasts', async () => {
    updateAccountMock.mockResolvedValue({ ...BARCLAYS, name: 'Barclays UK' })
    renderPage()
    await screen.findByRole('table', { name: 'Accounts' })

    fireEvent.click(screen.getByRole('button', { name: 'Edit Barclays' }))
    expect(screen.getByLabelText(/Template/)).toHaveAttribute('readonly')
    expect(screen.getByLabelText(/Currency/)).toHaveAttribute('readonly')
    fireEvent.change(screen.getByLabelText(/Name/), { target: { value: 'Barclays UK' } })
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByText('Account updated')).toBeInTheDocument()
    expect(updateAccountMock).toHaveBeenCalledWith('a1', expect.objectContaining({ name: 'Barclays UK', isActive: true }))
  })

  it('[AC P60-F06-admin-accounts-page-04] offers Deactivate instead of Delete for an account with records', async () => {
    updateAccountMock.mockResolvedValue({ ...BARCLAYS, isActive: false })
    renderPage()
    await screen.findByRole('table', { name: 'Accounts' })

    fireEvent.click(screen.getByRole('button', { name: 'Delete Barclays' }))
    const dialog = await screen.findByRole('dialog', { name: "Can't delete Barclays" })
    expect(dialog).toHaveTextContent('Barclays has transactions and cannot be deleted. Deactivate it instead.')
    expect(within(dialog).queryByRole('button', { name: 'Delete' })).not.toBeInTheDocument()
    fireEvent.click(within(dialog).getByRole('button', { name: 'Deactivate', hidden: true }))

    expect(await screen.findByText('Account deactivated')).toBeInTheDocument()
    expect(updateAccountMock).toHaveBeenCalledWith('a1', expect.objectContaining({ isActive: false }))
    expect(deleteAccountMock).not.toHaveBeenCalled()
  })

  it('keeps the Deactivate dialog open with the error when deactivating fails', async () => {
    updateAccountMock.mockRejectedValue(new Error('Server unavailable'))
    renderPage()
    await screen.findByRole('table', { name: 'Accounts' })

    fireEvent.click(screen.getByRole('button', { name: 'Delete Barclays' }))
    fireEvent.click(await screen.findByRole('button', { name: 'Deactivate' }))

    expect(await screen.findByText('Server unavailable')).toBeInTheDocument()
    expect(screen.getByRole('dialog', { name: "Can't delete Barclays" })).toBeInTheDocument()
  })

  it('shows only Close for an inactive account with records', async () => {
    renderPage()
    await screen.findByRole('table', { name: 'Accounts' })

    fireEvent.click(screen.getByRole('button', { name: 'Delete Chase' }))
    const dialog = await screen.findByRole('dialog', { name: "Can't delete Chase" })
    expect(dialog).toHaveTextContent('Chase has transactions and cannot be deleted. It is already inactive.')

    expect(within(dialog).queryByRole('button', { name: 'Deactivate' })).not.toBeInTheDocument()
    fireEvent.click(within(dialog).getByRole('button', { name: 'Close', hidden: true }))
    await waitFor(() => expect(screen.queryByRole('dialog', { name: "Can't delete Chase" })).not.toBeInTheDocument())
  })

  it('[AC P60-F06-admin-accounts-page-04] deletes an unused account after confirmation and toasts', async () => {
    deleteAccountMock.mockResolvedValue(undefined)
    renderPage()
    await screen.findByRole('table', { name: 'Accounts' })
    getAccountsMock.mockResolvedValue([BARCLAYS, CHASE])

    fireEvent.click(screen.getByRole('button', { name: 'Delete Monzo' }))
    const dialog = await screen.findByRole('dialog', { name: 'Delete account' })
    fireEvent.click(within(dialog).getByRole('button', { name: 'Delete', hidden: true }))

    expect(await screen.findByText('Account deleted')).toBeInTheDocument()
    expect(deleteAccountMock).toHaveBeenCalledWith('a3')
    await waitFor(() => expect(screen.queryByRole('row', { name: /Monzo/ })).not.toBeInTheDocument())
  })

  it('shows a refused delete on the page and moves focus to it', async () => {
    deleteAccountMock.mockRejectedValue(new ApiError('Monzo has transactions and cannot be deleted. Deactivate it instead.', 409))
    renderPage()
    await screen.findByRole('table', { name: 'Accounts' })

    fireEvent.click(screen.getByRole('button', { name: 'Delete Monzo' }))
    fireEvent.click(within(await screen.findByRole('dialog', { name: 'Delete account' })).getByRole('button', { name: 'Delete', hidden: true }))

    expect(await screen.findByText('Monzo has transactions and cannot be deleted. Deactivate it instead.')).toBeInTheDocument()
    expect(screen.queryByText('Account deleted')).not.toBeInTheDocument()
    const alert = getErrorAlert({ hidden: true })
    expect(alert).toHaveTextContent('Monzo has transactions and cannot be deleted.')
    await waitFor(() => expect(alert).toHaveFocus())
  })

  it.each([
    { position: 'the next row', before: [MONZO, BARCLAYS], after: [BARCLAYS], target: ['button', 'Delete Barclays'] },
    { position: 'the previous row', before: [BARCLAYS, MONZO], after: [BARCLAYS], target: ['button', 'Delete Barclays'] },
    { position: 'the page heading', before: [MONZO], after: [], target: ['heading', 'Accounts'] },
  ] as const)('moves focus to $position after deleting an account', async ({ before, after, target: [role, name] }) => {
    getAccountsMock.mockResolvedValue([...before])
    deleteAccountMock.mockResolvedValue(undefined)
    renderPage()
    await screen.findByRole('table', { name: 'Accounts' })
    getAccountsMock.mockResolvedValue([...after])

    const deleteMonzo = screen.getByRole('button', { name: 'Delete Monzo' })
    deleteMonzo.focus()
    fireEvent.click(deleteMonzo)
    fireEvent.click(within(await screen.findByRole('dialog', { name: 'Delete account' })).getByRole('button', { name: 'Delete', hidden: true }))

    await waitFor(() => expect(screen.getByRole(role, { name, hidden: true })).toHaveFocus())
  })

  it("explains why New account is unavailable when the templates couldn't be loaded", async () => {
    getAccountTemplatesMock.mockRejectedValue(new Error('Server unavailable'))
    renderPage()

    const newAccount = await screen.findByRole('button', {
      name: 'New account',
      description: "Account templates couldn't be loaded. Try again to add an account.",
    })
    expect(newAccount).toHaveAttribute('aria-disabled', 'true')
    fireEvent.click(newAccount)
    expect(screen.queryByRole('dialog', { name: 'New account' })).not.toBeInTheDocument()
  })

  it('gives New account no disabled reason once templates have loaded', async () => {
    renderPage()
    await screen.findByRole('table', { name: 'Accounts' })

    const newAccount = screen.getByRole('button', { name: 'New account' })
    expect(newAccount).not.toHaveAttribute('aria-disabled')
    expect(newAccount).not.toHaveAccessibleDescription()
  })
})
