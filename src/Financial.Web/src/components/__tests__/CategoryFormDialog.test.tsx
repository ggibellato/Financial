import { fireEvent, render, screen, waitFor } from '../../test/renderWithFluent'
import { describe, expect, it, vi } from 'vitest'
import CategoryFormDialog from '../CategoryFormDialog'
import type { CategoryDto } from '../../api/types'
import { category } from '../../test/category'
import { duplicateNameRejection } from '../../test-utils/duplicateName'

const DIZIMO = category('dizimo', 'Dizimo', { isTithe: true })
const GLEISON = category('gleison', 'Gleison', { hasSubcategories: true })
const ARIANA = category('ariana', 'Ariana')
const CLOTHES = category('clothes', 'Clothes', {
  parentId: 'gleison',
  path: 'Gleison › Clothes',
  depth: 1,
  hasSubcategories: true,
  hasReferences: true,
})
const SPORT = category('sport', 'Sportswear', { parentId: 'clothes', path: 'Gleison › Clothes › Sportswear', depth: 2 })
const RUNNING = category('running', 'Running', { parentId: 'sport', path: 'Gleison › Clothes › Sportswear › Running', depth: 3 })
const BOOKS = category('books', 'Books', { parentId: 'gleison', path: 'Gleison › Books', depth: 1 })
const TREE = [ARIANA, DIZIMO, GLEISON, CLOTHES, SPORT, RUNNING, BOOKS]

function renderDialog(
  editing: CategoryDto | null,
  initialParentId: string | null = editing?.parentId ?? null,
  onSubmit = vi.fn().mockResolvedValue(undefined),
) {
  render(
    <CategoryFormDialog
      category={editing}
      categories={TREE}
      initialParentId={initialParentId}
      onCancel={vi.fn()}
      onSubmit={onSubmit}
    />,
  )
  return onSubmit
}

const parentSelect = () => screen.getByRole('combobox', { name: 'Parent' })
const chooseParent = (id: string) => fireEvent.change(parentSelect(), { target: { value: id } })

describe('CategoryFormDialog', () => {
  it('renders in create mode at the top level with an empty name, active on, and both classification flags off', () => {
    renderDialog(null)

    expect(screen.getByRole('heading', { name: 'New category' })).toBeInTheDocument()
    expect(screen.getByLabelText(/^Name/)).toHaveValue('')
    expect(parentSelect()).toHaveValue('')
    expect(screen.getByLabelText('Active')).toBeChecked()
    expect(screen.getByLabelText('Investment')).not.toBeChecked()
    expect(screen.getByLabelText('Tithe')).not.toBeChecked()
  })

  it('renders in edit mode pre-filled with the category being edited', () => {
    renderDialog(category('c1', 'Mercado', { active: false, isInvestment: true, isTithe: true }))

    expect(screen.getByRole('heading', { name: 'Edit category' })).toBeInTheDocument()
    expect(screen.getByLabelText(/^Name/)).toHaveValue('Mercado')
    expect(screen.getByLabelText('Active')).not.toBeChecked()
    expect(screen.getByLabelText('Investment')).toBeChecked()
    expect(screen.getByLabelText('Tithe')).toBeChecked()
  })

  it('submits the trimmed name, the toggled flags and no parent for a top-level category', async () => {
    const onSubmit = renderDialog(null)

    fireEvent.change(screen.getByLabelText(/^Name/), { target: { value: '  Lazer  ' } })
    fireEvent.click(screen.getByLabelText('Investment'))
    fireEvent.click(screen.getByRole('button', { name: 'Add category' }))

    await waitFor(() => expect(onSubmit).toHaveBeenCalledWith('Lazer', true, true, false, null))
  })

  it('[AC P75-F02-manage-sub-levels-03] submits the parent chosen in edit', async () => {
    const onSubmit = renderDialog(BOOKS)

    chooseParent('ariana')
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(onSubmit).toHaveBeenCalledWith('Books', true, false, false, 'ariana'))
  })

  it('[AC P75-F02-manage-sub-levels-04] offers every category by path except the edited one and everything below it', () => {
    renderDialog(CLOTHES)

    const options = Array.from(parentSelect().querySelectorAll('option')).map((option) => option.textContent)
    expect(options).toEqual(['None (top level)', 'Ariana', 'Dizimo', 'Gleison', 'Gleison › Books'])
  })

  it('[AC P75-F02-manage-sub-levels-05] shows the inherited flags, disabled, with the top-level category named', () => {
    renderDialog(null, 'dizimo')

    expect(screen.getByLabelText('Tithe')).toBeChecked()
    expect(screen.getByLabelText('Tithe')).toBeDisabled()
    expect(screen.getByLabelText('Investment')).not.toBeChecked()
    expect(screen.getByLabelText('Investment')).toBeDisabled()
    expect(screen.getAllByText('Inherited from Dizimo')).toHaveLength(2)
  })

  it('[AC P75-F02-manage-sub-levels-07] moves a sub-level of an unflagged tree to the top level with both flags off and editable', async () => {
    const onSubmit = renderDialog(BOOKS)

    chooseParent('')

    expect(screen.getByLabelText('Investment')).toBeEnabled()
    expect(screen.getByLabelText('Tithe')).not.toBeChecked()
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(onSubmit).toHaveBeenCalledWith('Books', true, false, false, null))
  })

  it('[AC P75-F02-manage-sub-levels-06] shows a refused move in the dialog and keeps the chosen parent', async () => {
    const message = 'Moving Clothes into Dizimo would change whether its expenses count as tithe. Change the category on those expenses instead.'
    renderDialog(CLOTHES, 'gleison', vi.fn().mockRejectedValue(new Error(message)))

    chooseParent('dizimo')
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByText(message)).toBeInTheDocument()
    expect(parentSelect()).toHaveValue('dizimo')
  })

  it('[AC P75-F02-manage-sub-levels-12] shows a duplicate name after a parent change on the Parent field', async () => {
    const message = 'A category named "Clothes" already exists under Ariana.'
    renderDialog(CLOTHES, 'gleison', vi.fn().mockRejectedValue(duplicateNameRejection(message)))

    chooseParent('ariana')
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByText(message)).toBeInTheDocument()
    expect(parentSelect()).toHaveAttribute('aria-invalid', 'true')
    expect(screen.getByLabelText(/^Name/)).not.toHaveAttribute('aria-invalid', 'true')
  })

  it('[AC P75-F02-manage-sub-levels-14] notes the sub-categories and both top-level totals before a move', () => {
    renderDialog(CLOTHES)

    chooseParent('ariana')

    expect(
      screen.getByText('Moves this category and its 2 sub-categories to Ariana. Totals of Gleison and Ariana will change for every month.'),
    ).toBeInTheDocument()
  })

  it('names one top-level total when a move stays in the same tree, and counts one sub-category', () => {
    renderDialog(category('sport', 'Sportswear', { ...SPORT, hasSubcategories: true }))

    chooseParent('books')

    expect(
      screen.getByText('Moves this category and its 1 sub-category to Books. Totals of Gleison will change for every month.'),
    ).toBeInTheDocument()
  })

  it('names the category itself as the new total when a category with expenses moves to the top level', () => {
    renderDialog(category('running', 'Running', { ...RUNNING, hasReferences: true }))

    chooseParent('')

    expect(
      screen.getByText('Moves this category to the top level. Totals of Gleison and Running will change for every month.'),
    ).toBeInTheDocument()
  })

  it('shows no move note for a category with no expenses and no sub-categories', () => {
    renderDialog(BOOKS)

    chooseParent('ariana')

    expect(screen.queryByText(/^Moves this category/)).not.toBeInTheDocument()
  })
})
