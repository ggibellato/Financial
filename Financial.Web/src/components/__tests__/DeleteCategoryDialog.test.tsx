import { describe, expect, it, vi } from 'vitest'
import type { ComponentProps } from 'react'
import type { CategoryDto } from '../../api/types'
import { category } from '../../test/category'
import { fireEvent, render, screen, waitFor } from '../../test/renderWithFluent'
import DeleteCategoryDialog from '../DeleteCategoryDialog'

const GLEISON = category('gleison', 'Gleison', { subcategoryCount: 1 })

function clothes(overrides: Partial<CategoryDto>) {
  return category('clothes', 'Clothes', { parentId: 'gleison', path: 'Gleison › Clothes', depth: 1, ...overrides })
}

function renderDialog(target: CategoryDto, overrides: Partial<ComponentProps<typeof DeleteCategoryDialog>> = {}) {
  const onConfirm = vi.fn()
  const onCancel = vi.fn()
  render(
    <DeleteCategoryDialog
      category={target}
      parent={target.parentId === null ? undefined : GLEISON}
      open
      isDeleting={false}
      error={null}
      onConfirm={onConfirm}
      onCancel={onCancel}
      {...overrides}
    />,
  )
  return { onConfirm, onCancel }
}

function button(name: string) {
  return screen.getByRole('button', { name, hidden: true })
}

describe('DeleteCategoryDialog', () => {
  it.each([
    [{ expenseCount: 42, subcategoryCount: 1 }, 'Its 42 expenses and 1 sub-category move to Gleison.'],
    [{ expenseCount: 1, subcategoryCount: 2 }, 'Its 1 expense and 2 sub-categories move to Gleison.'],
    [{ expenseCount: 1 }, 'Its 1 expense moves to Gleison.'],
    [{ subcategoryCount: 1 }, 'Its 1 sub-category moves to Gleison.'],
    [{ subcategoryCount: 3 }, 'Its 3 sub-categories move to Gleison.'],
  ])('[AC P75-F03-delete-a-sub-level-in-use-02] says what moves for %o', (counts, moved) => {
    const { onConfirm } = renderDialog(clothes(counts))

    expect(screen.getByRole('dialog', { name: 'Delete category', hidden: true })).toHaveAccessibleDescription(
      `Delete Gleison › Clothes? ${moved} Gleison's totals don't change. This can't be undone.`,
    )
    fireEvent.click(button('Move to Gleison and delete'))
    expect(onConfirm).toHaveBeenCalledOnce()
  })

  it('names a parent that is a sub-level by its path in the message and by its name on the button', () => {
    const sportswear = category('sport', 'Sportswear', { parentId: 'clothes', path: 'Gleison › Clothes › Sportswear', depth: 2, expenseCount: 2 })

    renderDialog(sportswear, { parent: clothes({ subcategoryCount: 1 }) })

    expect(
      screen.getByText("Delete Gleison › Clothes › Sportswear? Its 2 expenses move to Gleison › Clothes. Gleison › Clothes's totals don't change. This can't be undone."),
    ).toBeInTheDocument()
    expect(button('Move to Clothes and delete')).toBeEnabled()
  })

  it('[AC P75-F03-delete-a-sub-level-in-use-02] starts on Cancel when something moves', async () => {
    renderDialog(clothes({ expenseCount: 42 }))

    await waitFor(() => expect(button('Cancel')).toHaveFocus())
  })

  it.each([
    ['sub-level', clothes({})],
    ['top-level category', category('clothes', 'Clothes')],
  ])('[AC P75-F03-delete-a-sub-level-in-use-01] deletes an unused %s with the plain confirmation', (_, target) => {
    const { onConfirm } = renderDialog(target)

    expect(screen.getByText('“Clothes” will be permanently removed.')).toBeInTheDocument()
    expect(button('Cancel')).not.toHaveFocus()
    fireEvent.click(button('Delete'))
    expect(onConfirm).toHaveBeenCalledOnce()
  })

  it.each([
    [
      'a Pots account category, even in use',
      category('emergency', 'Emergency', { parentId: 'reserva', path: 'Reserva › Emergency', depth: 1, expenseCount: 2, potsAccountName: 'Pots' }),
      'Reserva › Emergency is the category of the account Pots. Choose another category for that account first.',
    ],
    [
      'a top-level category with expenses, even with sub-categories',
      category('gleison', 'Gleison', { expenseCount: 1, subcategoryCount: 1 }),
      '“Gleison” is still used by a transaction and cannot be deleted.',
    ],
    ['a top-level category with sub-categories', GLEISON, 'Delete or move the sub-categories of “Gleison” first.'],
  ])('refuses %s', (_, target, message) => {
    renderDialog(target)

    expect(screen.getByText(message)).toBeInTheDocument()
    expect(button('Delete')).toBeDisabled()
  })

  it('disables both buttons while deleting and shows an error', () => {
    renderDialog(clothes({ expenseCount: 2 }), { isDeleting: true, error: 'Could not delete.' })

    expect(button('Move to Gleison and delete')).toBeDisabled()
    expect(button('Cancel')).toBeDisabled()
    expect(screen.getByText('Could not delete.')).toBeInTheDocument()
  })
})
