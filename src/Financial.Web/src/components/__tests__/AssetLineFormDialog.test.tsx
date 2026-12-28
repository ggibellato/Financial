import { fireEvent, render, screen, waitFor, within } from '../../test/renderWithFluent'
import { describe, expect, it, vi } from 'vitest'
import type { AssetLineBrokerDto, AssetLineDto } from '../../api/types'
import { account } from '../../test/account'
import { assetLine, assetLineBroker } from '../../test/assetLine'
import { getErrorAlert } from '../../test-utils/errorAlert'
import { duplicateNameRejection, expectDuplicateUnderName } from '../../test-utils/duplicateName'
import { optionNames } from '../../test-utils/optionNames'
import AssetLineFormDialog from '../AssetLineFormDialog'

const CHASE = account({ id: 'a1', name: 'Chase' })
const CLOSED = account({ id: 'a2', name: 'Closed', isActive: false })
const LINKED_COVER = assetLine({ id: 'l1', name: 'Cover', section: 'LifeInsurance', sourceAccountId: 'a1' })

function renderDialog(line: AssetLineDto | null = null, onSubmit = vi.fn().mockResolvedValue(undefined), brokers: AssetLineBrokerDto[] = []) {
  render(<AssetLineFormDialog assetLine={line} accounts={[CHASE, CLOSED]} brokers={brokers} onCancel={vi.fn()} onSubmit={onSubmit} />)
  return onSubmit
}

const XPI = assetLineBroker('XPI', 'BRL', ['FII', 'Acoes'], ['Fundo'])
const FREETRADE = assetLineBroker('FreeTrade', 'GBP', ['ETF'])
const renderWithBrokers = (line: AssetLineDto | null = null) => renderDialog(line, undefined, [XPI, FREETRADE])
const portfolio = (name: string) => screen.getByRole('checkbox', { name })

const change = (label: RegExp, value: string) => fireEvent.change(screen.getByLabelText(label), { target: { value } })
const source = () => screen.queryByLabelText('Suggest value from')
const currency = () => screen.getByLabelText(/^Currency/)
const save = (label = 'Add asset line') => fireEvent.click(screen.getByRole('button', { name: label }))

describe('AssetLineFormDialog', () => {
  it('[AC P78-F04-suggested-values-from-cashflow-accounts-01] links a line to an account in its currency', async () => {
    const onSubmit = renderDialog()

    change(/^Name/, 'Chip')
    change(/^Section/, 'UnitedKingdom')
    expect(optionNames(source()!)).toEqual(['None', 'Chase'])
    expect(source()).toHaveValue('')
    change(/^Suggest value from/, 'a1')
    save()

    await waitFor(() => expect(onSubmit).toHaveBeenCalledWith(expect.objectContaining({ currency: 'GBP', sourceAccountId: 'a1' })))
  })

  it('[AC P78-F04-suggested-values-from-cashflow-accounts-01] unlinks a line', async () => {
    const onSubmit = renderDialog(LINKED_COVER)

    expect(source()).toHaveValue('a1')
    change(/^Suggest value from/, '')
    save('Save')

    await waitFor(() => expect(onSubmit).toHaveBeenCalledWith(expect.objectContaining({ sourceAccountId: null })))
  })

  it('[AC P78-F04-suggested-values-from-cashflow-accounts-01] hides the field and drops the link in a currency with nothing to link', async () => {
    const onSubmit = renderDialog(LINKED_COVER)

    change(/^Currency/, 'BRL')
    expect(source()).not.toBeInTheDocument()
    save('Save')

    await waitFor(() => expect(onSubmit).toHaveBeenCalledWith(expect.objectContaining({ currency: 'BRL', sourceAccountId: null })))
  })

  it('[AC P78-F05-suggested-values-from-investment-brokers-01] links a BRL line to the portfolios left ticked at a broker', async () => {
    const onSubmit = renderWithBrokers()

    change(/^Name/, 'XP')
    expect(optionNames(source()!)).toEqual(['None', 'XPI'])
    expect(screen.queryByRole('group', { name: /^Portfolios/ })).not.toBeInTheDocument()
    change(/^Suggest value from/, 'broker:XPI')
    const boxes = within(screen.getByRole('group', { name: /^Portfolios/ })).getAllByRole('checkbox')
    expect(boxes).toEqual([portfolio('FII'), portfolio('Acoes'), portfolio('Fundo (historic)')])
    boxes.forEach((box) => expect(box).toBeChecked())
    fireEvent.click(portfolio('Acoes'))
    save()

    await waitFor(() =>
      expect(onSubmit).toHaveBeenCalledWith(
        expect.objectContaining({ currency: 'BRL', sourceAccountId: null, sourceBroker: { name: 'XPI', portfolios: ['FII', 'Fundo'] } }),
      ),
    )
  })

  it('[AC P78-F05-suggested-values-from-investment-brokers-01] refuses a broker with no portfolio ticked', async () => {
    const onSubmit = renderWithBrokers(assetLine({ id: 'l1', name: 'S&P', sourceBroker: { name: 'FreeTrade', portfolios: ['ETF'] } }))

    fireEvent.click(portfolio('ETF'))
    save('Save')

    expect(await screen.findByText('Choose at least one portfolio.')).toBeInTheDocument()
    expect(portfolio('ETF')).toHaveAccessibleDescription('Choose at least one portfolio.')
    expect(onSubmit).not.toHaveBeenCalled()

    fireEvent.click(portfolio('ETF'))
    save('Save')
    await waitFor(() => expect(onSubmit).toHaveBeenCalledTimes(1))
  })

  it('lists accounts and brokers in two groups and moves the link from one to the other', async () => {
    const onSubmit = renderWithBrokers(assetLine({ id: 'l1', name: 'Chip', sourceAccountId: 'a1' }))

    expect(within(screen.getByRole('group', { name: 'Accounts' })).getAllByRole('option').map(({ textContent }) => textContent)).toEqual(['Chase'])
    expect(within(screen.getByRole('group', { name: 'Brokers' })).getAllByRole('option').map(({ textContent }) => textContent)).toEqual(['FreeTrade'])
    change(/^Suggest value from/, 'broker:FreeTrade')
    save('Save')

    await waitFor(() =>
      expect(onSubmit).toHaveBeenCalledWith(
        expect.objectContaining({ sourceAccountId: null, sourceBroker: { name: 'FreeTrade', portfolios: ['ETF'] } }),
      ),
    )
  })

  it('[AC P78-F05-suggested-values-from-investment-brokers-06] keeps a link to a broker that no longer exists while the note changes', async () => {
    const sourceBroker = { name: 'Old broker', portfolios: ['FII'] }
    const onSubmit = renderWithBrokers(assetLine({ id: 'l1', name: 'XP', section: 'Brazil', currency: 'BRL', sourceBroker }))

    expect(optionNames(source()!)).toEqual(['None', 'Old broker (no longer exists)', 'XPI'])
    expect(source()).toHaveValue('broker:Old broker')
    change(/^Note/, 'Closed')
    save('Save')

    await waitFor(() => expect(onSubmit).toHaveBeenCalledWith(expect.objectContaining({ note: 'Closed', sourceBroker })))
  })

  it('drops a broker when the line moves to a currency the broker is not in', async () => {
    const onSubmit = renderWithBrokers(
      assetLine({ id: 'l1', name: 'Cover', section: 'LifeInsurance', currency: 'BRL', sourceBroker: { name: 'XPI', portfolios: ['FII'] } }),
    )

    change(/^Currency/, 'GBP')
    expect(source()).toHaveValue('')
    expect(screen.queryByRole('checkbox')).not.toBeInTheDocument()
    save('Save')

    await waitFor(() => expect(onSubmit).toHaveBeenCalledWith(expect.objectContaining({ currency: 'GBP', sourceBroker: null })))
  })

  it('keeps the link to an account that is now inactive', async () => {
    const onSubmit = renderDialog({ ...LINKED_COVER, sourceAccountId: 'a2' })

    expect(optionNames(source()!)).toEqual(['None', 'Chase', 'Closed (inactive)'])
    save('Save')

    await waitFor(() => expect(onSubmit).toHaveBeenCalledWith(expect.objectContaining({ sourceAccountId: 'a2' })))
  })

  it('[AC P78-F01-asset-lines-01] starts a new line in Brazil, active, and submits the trimmed values', async () => {
    const onSubmit = renderDialog()

    expect(screen.getByRole('heading', { name: 'New asset line' })).toBeInTheDocument()
    expect(screen.getByLabelText(/^Section/)).toHaveValue('Brazil')
    expect(screen.getByRole('switch', { name: 'Active' })).toBeChecked()
    change(/^Name/, ' XP ')
    change(/^Note/, ' Two accounts ')
    save()

    await waitFor(() =>
      expect(onSubmit).toHaveBeenCalledWith({ name: 'XP', section: 'Brazil', currency: 'BRL', sourceAccountId: null, sourceBroker: null, note: 'Two accounts', isActive: true }),
    )
  })

  it('[AC P78-F01-asset-lines-02] fixes the currency by section and offers both in Life insurance', () => {
    renderDialog()

    expect(currency()).toHaveValue('BRL')
    expect(currency()).toHaveAttribute('readonly')

    change(/^Section/, 'LifeInsurance')
    expect(currency()).toHaveValue('GBP')
    expect(optionNames(currency())).toEqual(['BRL', 'GBP'])

    change(/^Currency/, 'BRL')
    change(/^Section/, 'UnitedKingdom')
    expect(currency()).toHaveValue('GBP')
    expect(currency()).toHaveAttribute('readonly')
  })

  it('submits the currency chosen in Life insurance, with no note when it is blank', async () => {
    const onSubmit = renderDialog()

    change(/^Name/, 'Cover')
    change(/^Section/, 'LifeInsurance')
    change(/^Currency/, 'BRL')
    change(/^Note/, '   ')
    save()

    await waitFor(() =>
      expect(onSubmit).toHaveBeenCalledWith({ name: 'Cover', section: 'LifeInsurance', currency: 'BRL', sourceAccountId: null, sourceBroker: null, note: null, isActive: true }),
    )
  })

  it('fills the form from the line being edited and saves the change', async () => {
    const onSubmit = renderDialog(
      assetLine({ id: 'l1', name: 'Cover', section: 'LifeInsurance', currency: 'BRL', note: 'Family', isActive: false }),
    )

    expect(screen.getByRole('heading', { name: 'Edit asset line' })).toBeInTheDocument()
    expect(currency()).toHaveValue('BRL')
    expect(screen.getByLabelText(/^Note/)).toHaveValue('Family')
    fireEvent.click(screen.getByRole('switch', { name: 'Active' }))
    save('Save')

    await waitFor(() =>
      expect(onSubmit).toHaveBeenCalledWith({ name: 'Cover', section: 'LifeInsurance', currency: 'BRL', sourceAccountId: null, sourceBroker: null, note: 'Family', isActive: true }),
    )
  })

  it('[AC P78-F02-asset-records-10] locks the section and currency of a line with values, with the reason', async () => {
    const onSubmit = renderDialog(assetLine({ id: 'l1', name: 'Cover', section: 'LifeInsurance', currency: 'BRL', hasValues: true }))

    for (const [label, value] of [
      [/^Section/, 'Life insurance'],
      [/^Currency/, 'BRL'],
    ] as const) {
      const field = screen.getByLabelText(label)
      expect(field).toHaveValue(value)
      expect(field).toHaveAttribute('readonly')
      expect(field).toHaveAccessibleDescription("Can't change: this line has values in saved records.")
    }

    change(/^Name/, 'Life cover')
    save('Save')
    await waitFor(() =>
      expect(onSubmit).toHaveBeenCalledWith({ name: 'Life cover', section: 'LifeInsurance', currency: 'BRL', sourceAccountId: null, sourceBroker: null, note: null, isActive: true }),
    )
  })

  it.each([
    [/^Name/, 100, 'Name can have at most 100 characters.'],
    [/^Note/, 500, 'Note can have at most 500 characters.'],
  ])('refuses text over the limit of %s and accepts it at the limit', async (label, limit, message) => {
    const onSubmit = renderDialog()
    change(/^Name/, 'XP')

    change(label, 'a'.repeat(limit + 1))
    save()
    expect(await screen.findByText(message)).toBeInTheDocument()
    expect(onSubmit).not.toHaveBeenCalled()

    change(label, 'a'.repeat(limit))
    expect(screen.queryByText(message)).not.toBeInTheDocument()
    save()
    await waitFor(() => expect(onSubmit).toHaveBeenCalledTimes(1))
  })

  it('[AC P78-F01-asset-lines-03] shows a duplicate under Name until the name or the section changes', async () => {
    const message = 'An asset line named "XP" already exists under Brazil.'
    renderDialog(null, vi.fn().mockRejectedValue(duplicateNameRejection(message)))
    change(/^Name/, 'XP')
    save()
    await expectDuplicateUnderName(message)

    change(/^Section/, 'LifeInsurance')

    expect(screen.queryByText(message)).not.toBeInTheDocument()
  })

  it('keeps what was typed when the save fails', async () => {
    renderDialog(null, vi.fn().mockRejectedValue('unknown'))
    change(/^Name/, 'Cover')
    change(/^Section/, 'LifeInsurance')
    change(/^Note/, 'Family')
    save()

    await waitFor(() => expect(getErrorAlert()).toHaveTextContent('The asset line could not be saved.'))
    expect(screen.getByLabelText(/^Name/)).toHaveValue('Cover')
    expect(screen.getByLabelText(/^Section/)).toHaveValue('LifeInsurance')
    expect(screen.getByLabelText(/^Note/)).toHaveValue('Family')
  })
})
