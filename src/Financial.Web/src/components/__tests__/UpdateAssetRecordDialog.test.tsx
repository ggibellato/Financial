import { describe, expect, it, vi } from 'vitest'
import { render, screen } from '../../test/renderWithFluent'
import UpdateAssetRecordDialog, { type UpdateAssetRecordDialogProps } from '../UpdateAssetRecordDialog'

function renderDialog(props: Partial<UpdateAssetRecordDialogProps> = {}) {
  render(
    <UpdateAssetRecordDialog
      open
      savedDate="2026-07-01"
      typedDate="2026-07-01"
      newRecordDate="2027-01-01"
      leavesOutInactive={false}
      onUpdate={vi.fn()}
      onAddAsNew={vi.fn()}
      onCancel={vi.fn()}
      {...props}
    />,
  )
  return screen.getByRole('dialog', { name: 'Update the record for 1 Jul 2026?' })
}

describe('UpdateAssetRecordDialog', () => {
  it('says that a changed date moves the record', () => {
    expect(renderDialog({ typedDate: '2027-01-01' })).toHaveAccessibleDescription(
      'Updating moves the record for 1 Jul 2026 to 1 Jan 2027 and replaces its saved values. To keep them, add these values as a new record for 1 Jan 2027.',
    )
  })

  it('says when inactive lines are left out of the new record', () => {
    expect(renderDialog({ leavesOutInactive: true })).toHaveAccessibleDescription(
      'Updating replaces the values saved for 1 Jul 2026. To keep them, add these values as a new record for 1 Jan 2027, without the inactive lines.',
    )
  })

  it('offers no new record when there is no free date for it, and says what to do', () => {
    expect(renderDialog({ newRecordDate: null })).toHaveAccessibleDescription(
      'Updating replaces the values saved for 1 Jul 2026. To keep them, cancel and change the date. You can then add a new record.',
    )
    expect(screen.queryByRole('button', { name: 'Add as new record', hidden: true })).not.toBeInTheDocument()
  })
})
