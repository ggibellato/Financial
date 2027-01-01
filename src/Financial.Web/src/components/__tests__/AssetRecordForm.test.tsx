import { describe, expect, it, vi } from 'vitest'
import { fireEvent, render, screen, within } from '../../test/renderWithFluent'
import type { AssetRecordDto } from '../../api/types'
import { assetRecord, assetRecordLine, NOTHING_SUGGESTED } from '../../test/assetRecord'
import { assetRecordFormValues, type AssetRecordFormErrors } from '../../utils/assetRecordForm'
import AssetRecordForm from '../AssetRecordForm'

const RECORD = assetRecord({
  lines: [
    assetRecordLine({ assetLineId: 'f', name: 'Flat', section: 'Brazil', currency: 'BRL' }),
    assetRecordLine({ assetLineId: 'c', name: 'Chip', note: 'Two ISA accounts', value: 100.5 }),
    assetRecordLine({ assetLineId: 'o', name: 'Old account', isActive: false, value: -0.5 }),
    assetRecordLine({ assetLineId: 'x', name: 'XE', section: 'LifeInsurance', value: 328000 }),
  ],
})

function renderForm(record: AssetRecordDto = RECORD, errors: AssetRecordFormErrors = { amounts: {} }, isSaving = false) {
  const handlers = { onDateChange: vi.fn(), onAmountsChange: vi.fn(), onSave: vi.fn(), onCancel: vi.fn(), onDelete: vi.fn() }
  render(<AssetRecordForm record={record} values={assetRecordFormValues(record)} errors={errors} startedFrom={null} suggestions={NOTHING_SUGGESTED} isSaving={isSaving} saveError={null} {...handlers} />)
  return handlers
}

const group = (name: string) => within(screen.getByRole('group', { name }))

describe('AssetRecordForm', () => {
  it('groups the lines by section, each labelled with its currency and state', () => {
    renderForm()

    expect(screen.getByRole('form', { name: 'Record for 1 Jul 2026' })).toBeInTheDocument()
    expect(group('Brazil').getByRole('textbox', { name: 'Flat (BRL)' })).toHaveValue('')
    expect(group('United Kingdom').getByRole('textbox', { name: 'Chip (GBP)' })).toHaveValue('100.50')
    expect(group('United Kingdom').getByRole('textbox', { name: 'Old account (GBP) (inactive)' })).toHaveValue('-0.50')
    expect(group('Life insurance').getByRole('textbox', { name: 'XE (GBP)' })).toHaveValue('328,000.00')
  })

  it('puts a note behind an info button, only on a line that has one', () => {
    renderForm()

    const info = screen.getByRole('button', { name: /information/ })
    fireEvent.click(info)

    expect(screen.getByText('Two ISA accounts')).toBeInTheDocument()
  })

  it('[AC P78-F02-asset-records-11] shows a total only in the totalled sections, and none before a value is typed', () => {
    renderForm()

    expect(group('United Kingdom').getByText('£100.00')).toBeInTheDocument()
    expect(group('Brazil').getByRole('img', { name: 'No values' })).toBeInTheDocument()
    expect(group('Life insurance').queryByText(/Total/)).not.toBeInTheDocument()
  })

  it('leaves out a section without lines', () => {
    renderForm(assetRecord({ lines: [RECORD.lines[1]] }))

    expect(screen.queryByRole('group', { name: 'Brazil' })).not.toBeInTheDocument()
  })

  it('passes on what is typed', () => {
    const { onDateChange, onAmountsChange, onSave, onCancel, onDelete } = renderForm()

    fireEvent.change(screen.getByLabelText(/^Date/), { target: { value: '2026-07-02' } })
    fireEvent.change(screen.getByRole('textbox', { name: 'Chip (GBP)' }), { target: { value: '7' } })
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))
    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }))
    fireEvent.click(screen.getByRole('button', { name: 'Delete record' }))

    expect(onDateChange).toHaveBeenCalledWith('2026-07-02')
    expect(onAmountsChange).toHaveBeenCalledWith({ c: '7' })
    expect(onSave).toHaveBeenCalledTimes(1)
    expect(onCancel).toHaveBeenCalledTimes(1)
    expect(onDelete).toHaveBeenCalledTimes(1)
  })

  it('names a new record and offers no delete', () => {
    renderForm({ ...RECORD, id: null, date: null })

    expect(screen.getByRole('form', { name: 'New record' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Add record' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Delete record' })).not.toBeInTheDocument()
  })

  it('[AC P78-F02-asset-records-04] shows each message next to its field, and lists them when there are several', () => {
    renderForm(RECORD, { date: 'Enter a date.', amounts: { c: 'Enter a number, for example 1,234.56.' } })

    expect(screen.getByLabelText(/^Date/)).toHaveAccessibleDescription('Enter a date.')
    expect(screen.getByRole('textbox', { name: 'Chip (GBP)' })).toHaveAccessibleDescription('Enter a number, for example 1,234.56.')
    expect(screen.getByRole('textbox', { name: 'Flat (BRL)' })).not.toHaveAttribute('aria-invalid', 'true')

    fireEvent.click(screen.getByRole('button', { name: 'Save' }))
    const summary = within(screen.getByRole('group', { name: 'Fix 2 fields before saving' }))
    expect(summary.getAllByRole('button').map((entry) => entry.textContent)).toEqual(['Enter a date.', 'United Kingdom: Enter a number, for example 1,234.56.'])
  })

  it('locks the fields and the buttons while saving', () => {
    renderForm(RECORD, { amounts: {} }, true)

    expect(screen.getByRole('textbox', { name: 'Chip (GBP)' })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Delete record' })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Saving…' })).toBeInTheDocument()
  })
})
