import { useState } from 'react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import userEvent from '@testing-library/user-event'
import { fireEvent, render, screen, waitFor } from '../../test/renderWithFluent'
import ConfirmDialog, { type ConfirmDialogProps } from '../ConfirmDialog'

function renderDialog(overrides: Partial<ConfirmDialogProps> = {}) {
  const onConfirm = vi.fn()
  const onCancel = vi.fn()
  render(
    <ConfirmDialog
      open
      title="Delete Expense"
      message="Delete this expense? This cannot be undone."
      confirmLabel="Delete"
      cancelLabel="Cancel"
      onConfirm={onConfirm}
      onCancel={onCancel}
      {...overrides}
    />,
  )
  return { onConfirm, onCancel }
}

describe('ConfirmDialog', () => {
  afterEach(() => {
    delete (Element.prototype as Partial<Element>).animate
  })

  it('names the dialog by its title and describes it by its message', () => {
    renderDialog()

    const dialog = screen.getByRole('dialog', { name: 'Delete Expense' })
    expect(dialog).toHaveAccessibleDescription('Delete this expense? This cannot be undone.')
  })

  it('shows only the cancel button when there is no confirm label', () => {
    const { onCancel } = renderDialog({ confirmLabel: undefined, cancelLabel: 'Close' })

    expect(screen.queryByRole('button', { name: 'Delete' })).not.toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Close' }))
    expect(onCancel).toHaveBeenCalledOnce()
  })

  it('reports confirm and cancel, and Escape counts as cancel', () => {
    const { onConfirm, onCancel } = renderDialog()

    fireEvent.click(screen.getByRole('button', { name: 'Delete' }))
    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }))
    fireEvent.keyDown(screen.getByRole('dialog'), { key: 'Escape' })

    expect(onConfirm).toHaveBeenCalledOnce()
    expect(onCancel).toHaveBeenCalledTimes(2)
  })

  it('offers an alternative beside confirm, unavailable while busy', () => {
    const onAlternative = vi.fn()
    const dialog = (isBusy: boolean) => (
      <ConfirmDialog open title="Update record" message="Update it?" confirmLabel="Update" alternativeLabel="Add as new" cancelLabel="Cancel" isBusy={isBusy} onConfirm={vi.fn()} onAlternative={onAlternative} onCancel={vi.fn()} />
    )
    const { rerender } = render(dialog(false))

    fireEvent.click(screen.getByRole('button', { name: 'Add as new' }))
    expect(onAlternative).toHaveBeenCalledOnce()

    rerender(dialog(true))
    expect(screen.getByRole('button', { name: 'Add as new' })).toBeDisabled()
  })

  it('shows an error inside the dialog and can disable the confirm button', () => {
    renderDialog({ error: 'Could not delete. Check the connection and try again.', confirmDisabled: true })

    expect(screen.getByText('Could not delete. Check the connection and try again.')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Delete' })).toBeDisabled()
  })

  it('moves focus to an error that appears after a failed confirm', async () => {
    const dialog = (error: string | null) => (
      <ConfirmDialog open title="Delete Expense" message="Delete this expense?" confirmLabel="Delete" cancelLabel="Cancel" error={error} onConfirm={vi.fn()} onCancel={vi.fn()} />
    )
    const { rerender } = render(dialog(null))

    rerender(dialog('Could not delete. Check the connection and try again.'))

    await waitFor(() => expect(screen.getByRole('group', { name: 'Could not delete. Check the connection and try again.', hidden: true })).toHaveFocus())
  })

  it('marks both buttons unavailable while busy and ignores Escape', () => {
    const { onCancel } = renderDialog({ isBusy: true })

    const confirm = screen.getByRole('button', { name: 'Delete' })
    expect(confirm).not.toBeDisabled()
    expect(confirm).toHaveAttribute('aria-disabled', 'true')
    expect(screen.getByRole('button', { name: 'Cancel' })).toBeDisabled()
    fireEvent.keyDown(screen.getByRole('dialog'), { key: 'Escape' })
    expect(onCancel).not.toHaveBeenCalled()
  })

  it('keeps focus on the confirm button from the click through a busy confirm', async () => {
    const user = userEvent.setup()
    render(<BusyOnConfirm onConfirm={vi.fn()} />)

    await user.click(confirmButton())

    expect(confirmButton()).toHaveAttribute('aria-disabled', 'true')
    expect(confirmButton()).toHaveFocus()
  })

  it('takes focus on confirm when the click itself does not move it from Cancel', async () => {
    render(<BusyOnConfirm onConfirm={vi.fn()} focusesCancel />)
    await waitFor(() => expect(screen.getByRole('button', { name: 'Cancel', hidden: true })).toHaveFocus())

    fireEvent.click(confirmButton())

    expect(confirmButton()).toHaveFocus()
  })

  it('confirms once when the busy confirm button is pressed again by click or keyboard', async () => {
    const user = userEvent.setup()
    const onConfirm = vi.fn()
    render(<BusyOnConfirm onConfirm={onConfirm} />)

    await user.click(confirmButton())
    await user.click(confirmButton())
    await user.keyboard('{Enter}')
    await user.keyboard(' ')

    expect(onConfirm).toHaveBeenCalledOnce()
  })

  it('announces its progress only while busy', () => {
    const dialog = (isBusy: boolean, busyAnnouncement?: string) => (
      <ConfirmDialog open title="Deactivate account" message="Deactivate Chase?" confirmLabel="Deactivate" cancelLabel="Cancel" isBusy={isBusy} busyAnnouncement={busyAnnouncement} onConfirm={vi.fn()} onCancel={vi.fn()} />
    )
    const { rerender } = render(dialog(false))
    const status = screen.getByRole('status')
    expect(status).toBeEmptyDOMElement()

    rerender(dialog(true))
    expect(status).toHaveTextContent('Saving…')

    rerender(dialog(true, 'Deactivating…'))
    expect(status).toHaveTextContent('Deactivating…')

    rerender(dialog(false))
    expect(status).toBeEmptyDOMElement()
  })

  it('keeps its message and error while it closes after the caller clears them', () => {
    const dialog = (open: boolean, message: string, error: string | null) => (
      <ConfirmDialog open={open} title="Unmark statement" message={message} cancelLabel="Cancel" error={error} onConfirm={vi.fn()} onCancel={vi.fn()} />
    )
    const { rerender } = render(dialog(true, 'Unmark March 2026 as paid?', 'Could not unmark.'))
    holdAnimationsRunning()

    rerender(dialog(false, '', null))

    const dialogElement = screen.getByRole('dialog', { hidden: true })
    expect(dialogElement).toHaveTextContent('Unmark March 2026 as paid?')
    expect(dialogElement).toHaveTextContent('Could not unmark.')
  })

  it('renders nothing while closed', () => {
    renderDialog({ open: false })

    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  })

  it('returns focus to the opener when it unmounts while open', async () => {
    const { rerender } = render(<Opener showOpener showDialog={false} />)
    screen.getByRole('button', { name: 'Delete Chase' }).focus()

    rerender(<Opener showOpener showDialog />)
    await screen.findByRole('dialog', { hidden: true })
    rerender(<Opener showOpener showDialog={false} />)

    await waitFor(() => expect(screen.getByRole('button', { name: 'Delete Chase', hidden: true })).toHaveFocus())
  })

  it('leaves focus alone when the opener unmounted with it', async () => {
    const { rerender } = render(<Opener showOpener showDialog={false} />)
    const opener = screen.getByRole('button', { name: 'Delete Chase' })
    opener.focus()

    rerender(<Opener showOpener showDialog />)
    await screen.findByRole('dialog', { hidden: true })
    rerender(<Opener showOpener={false} showDialog={false} />)

    expect(opener).not.toHaveFocus()
    expect(document.body).toHaveFocus()
  })
})

function confirmButton() {
  return screen.getByRole('button', { name: 'Delete', hidden: true })
}

function BusyOnConfirm({ onConfirm, focusesCancel }: { onConfirm: () => void; focusesCancel?: boolean }) {
  const [isBusy, setIsBusy] = useState(false)
  return (
    <ConfirmDialog
      open
      title="Delete Expense"
      message="Delete this expense?"
      confirmLabel="Delete"
      cancelLabel="Cancel"
      focusesCancel={focusesCancel}
      isBusy={isBusy}
      onConfirm={() => {
        setIsBusy(true)
        onConfirm()
      }}
      onCancel={vi.fn()}
    />
  )
}

function Opener({ showOpener, showDialog }: { showOpener: boolean; showDialog: boolean }) {
  return (
    <>
      {showOpener && <button>Delete Chase</button>}
      {showDialog && (
        <ConfirmDialog open title="Delete Account" message="Delete Chase?" cancelLabel="Cancel" onConfirm={vi.fn()} onCancel={vi.fn()} />
      )}
    </>
  )
}

function holdAnimationsRunning() {
  Element.prototype.animate = function () {
    return { playState: 'running', cancel() {}, pause() {}, play() {}, finish() {}, reverse() {}, persist() {} } as unknown as Animation
  }
}
