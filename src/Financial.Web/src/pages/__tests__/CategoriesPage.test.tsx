import { fireEvent, render, screen, waitFor, within } from '../../test/renderWithFluent'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import CategoriesPage from '../CategoriesPage'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { CategoryDto } from '../../api/types'
import { never } from '../../test-utils/deferred'
import { duplicateNameRejection, expectDuplicateUnderName } from '../../test-utils/duplicateName'
import { category } from '../../test/category'
import { WithAppToaster } from '../../test/withAppToaster'
import { ApiError } from '../../api/apiError'

const { getCategoriesMock, createCategoryMock, updateCategoryMock, deleteCategoryMock } = vi.hoisted(() => ({
  getCategoriesMock: vi.fn<FinancialApiClient['getCategories']>(),
  createCategoryMock: vi.fn<FinancialApiClient['createCategory']>(),
  updateCategoryMock: vi.fn<FinancialApiClient['updateCategory']>(),
  deleteCategoryMock: vi.fn<FinancialApiClient['deleteCategory']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: {
    getCategories: getCategoriesMock,
    createCategory: createCategoryMock,
    updateCategory: updateCategoryMock,
    deleteCategory: deleteCategoryMock,
  } as Partial<FinancialApiClient>,
}))

const CATEGORIES: CategoryDto[] = [
  category('c1', 'Mercado', { expenseCount: 1 }),
  category('c2', 'Extras'),
  category('c3', 'Reserva', { active: false }),
]

function dialogButton(name: string) {
  return within(screen.getByRole('dialog', { hidden: true })).getByRole('button', { name, hidden: true })
}

describe('CategoriesPage', () => {
  beforeEach(() => {
    getCategoriesMock.mockReset()
    createCategoryMock.mockReset()
    updateCategoryMock.mockReset()
    deleteCategoryMock.mockReset()
    getCategoriesMock.mockResolvedValue(CATEGORIES)
  })

  it('renders only active categories by default', async () => {
    render(<CategoriesPage />)

    await waitFor(() => expect(screen.getByText('Mercado')).toBeInTheDocument())
    expect(screen.getByText('Extras')).toBeInTheDocument()
    expect(screen.queryByText('Reserva')).not.toBeInTheDocument()
  })

  it('shows inactive categories once the Show inactive switch is toggled', async () => {
    render(<CategoriesPage />)
    await waitFor(() => expect(screen.getByText('Mercado')).toBeInTheDocument())

    fireEvent.click(screen.getByLabelText('Show inactive'))

    expect(screen.getByText('Reserva')).toBeInTheDocument()
  })

  it('shows the empty state when there are no categories', async () => {
    getCategoriesMock.mockResolvedValue([])
    render(<CategoriesPage />)

    expect(await screen.findByText('No categories yet — create one to get started.')).toBeInTheDocument()
  })

  it('shows an error state with retry on load failure', async () => {
    getCategoriesMock.mockRejectedValue(new Error('Network down'))
    render(<CategoriesPage />)

    expect(await screen.findByRole('alert')).toHaveTextContent('Network down')
  })

  it('creates a category through the New category dialog', async () => {
    createCategoryMock.mockResolvedValue(category('c4', 'Lazer'))
    render(<CategoriesPage />)
    await waitFor(() => expect(screen.getByText('Mercado')).toBeInTheDocument())

    fireEvent.click(screen.getByRole('button', { name: 'New category' }))
    fireEvent.change(screen.getByLabelText(/^Name/), { target: { value: 'Lazer' } })
    fireEvent.click(screen.getByRole('button', { name: 'Add category' }))

    await waitFor(() =>
      expect(createCategoryMock).toHaveBeenCalledWith({ name: 'Lazer', active: true, isInvestment: false, isTithe: false, parentId: null }),
    )
    await waitFor(() => expect(screen.queryByRole('heading', { name: 'New category' })).not.toBeInTheDocument())
  })

  it('shows a loading state before data arrives', () => {
    getCategoriesMock.mockReturnValue(never())
    render(<CategoriesPage />)

    expect(screen.getByRole('status')).toHaveTextContent('Loading')
  })

  it('keeps the New category dialog open with the duplicate under Name when the create is refused', async () => {
    createCategoryMock.mockRejectedValue(duplicateNameRejection('A category named "Lazer" already exists.'))
    render(<CategoriesPage />)
    await waitFor(() => expect(screen.getByText('Mercado')).toBeInTheDocument())

    fireEvent.click(screen.getByRole('button', { name: 'New category' }))
    fireEvent.change(screen.getByLabelText(/^Name/), { target: { value: 'Lazer' } })
    fireEvent.click(screen.getByRole('button', { name: 'Add category' }))

    await expectDuplicateUnderName('A category named "Lazer" already exists.')
    expect(screen.getByRole('heading', { name: 'New category' })).toBeInTheDocument()
  })

  it('edits a category through its row action', async () => {
    updateCategoryMock.mockResolvedValue(category('c1', 'Mercado Renamed', { expenseCount: 1 }))
    render(<CategoriesPage />)
    await waitFor(() => expect(screen.getByText('Mercado')).toBeInTheDocument())

    fireEvent.click(screen.getByRole('button', { name: 'Edit Mercado' }))
    expect(screen.getByRole('heading', { name: 'Edit category' })).toBeInTheDocument()
    fireEvent.change(screen.getByLabelText(/^Name/), { target: { value: 'Mercado Renamed' } })
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() =>
      expect(updateCategoryMock).toHaveBeenCalledWith('c1', {
        name: 'Mercado Renamed',
        active: true,
        isInvestment: false,
        isTithe: false,
        parentId: null,
      }),
    )
  })

  it('keeps a sub-category under its parent when its edit is saved', async () => {
    getCategoriesMock.mockResolvedValue([...CATEGORIES, category('c5', 'Fruit', { parentId: 'c1', path: 'Mercado › Fruit', depth: 1 })])
    updateCategoryMock.mockResolvedValue(category('c5', 'Fresh fruit', { parentId: 'c1', path: 'Mercado › Fresh fruit', depth: 1 }))
    render(<CategoriesPage />)
    await waitFor(() => expect(screen.getByText('Fruit')).toBeInTheDocument())

    fireEvent.click(screen.getByRole('button', { name: 'Edit Mercado › Fruit' }))
    fireEvent.change(screen.getByLabelText(/^Name/), { target: { value: 'Fresh fruit' } })
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() =>
      expect(updateCategoryMock).toHaveBeenCalledWith('c5', {
        name: 'Fresh fruit',
        active: true,
        isInvestment: false,
        isTithe: false,
        parentId: 'c1',
      }),
    )
  })

  it('[AC P75-F03-delete-a-sub-level-in-use-01] deletes an unused category, reloads and says so', async () => {
    deleteCategoryMock.mockResolvedValue(undefined)
    render(<CategoriesPage />, { wrapper: WithAppToaster })
    fireEvent.click(await screen.findByRole('button', { name: 'Delete Extras' }))
    expect(screen.getByText('“Extras” will be permanently removed.')).toBeInTheDocument()
    getCategoriesMock.mockResolvedValue([CATEGORIES[0]])

    fireEvent.click(dialogButton('Delete'))

    expect(await screen.findByText('Deleted Extras.')).toBeInTheDocument()
    expect(deleteCategoryMock).toHaveBeenCalledExactlyOnceWith('c2', false)
    await waitFor(() => expect(screen.queryByText('Extras')).not.toBeInTheDocument())
  })

  it('keeps the dialog open with both buttons unavailable while the delete runs', async () => {
    deleteCategoryMock.mockReturnValue(never())
    render(<CategoriesPage />)
    fireEvent.click(await screen.findByRole('button', { name: 'Delete Extras' }))

    fireEvent.click(dialogButton('Delete'))

    expect(dialogButton('Delete')).toHaveAttribute('aria-disabled', 'true')
    expect(dialogButton('Cancel')).toBeDisabled()
    expect(screen.getByText('“Extras” will be permanently removed.')).toBeInTheDocument()
  })

  describe('sub-levels', () => {
    const TREE: CategoryDto[] = [
      category('gleison', 'Gleison', { subcategoryCount: 1 }),
      category('clothes', 'Clothes', { parentId: 'gleison', path: 'Gleison › Clothes', depth: 1, subcategoryCount: 1 }),
      category('sport', 'Sportswear', { parentId: 'clothes', path: 'Gleison › Clothes › Sportswear', depth: 2 }),
      category('mercado', 'Mercado'),
    ]

    beforeEach(() => getCategoriesMock.mockResolvedValue(TREE))

    it('[AC P75-F02-manage-sub-levels-01] lists sub-levels under their parent named by path, and collapses and expands them', async () => {
      render(<CategoriesPage />)
      await screen.findByRole('row', { name: 'Gleison › Clothes › Sportswear' })
      const toggle = screen.getByRole('button', { name: 'Hide sub-categories of Gleison' })
      expect(toggle).toHaveAttribute('aria-expanded', 'true')

      fireEvent.click(toggle)

      expect(screen.queryByRole('row', { name: 'Gleison › Clothes' })).not.toBeInTheDocument()
      expect(screen.queryByRole('row', { name: 'Gleison › Clothes › Sportswear' })).not.toBeInTheDocument()
      const collapsed = screen.getByRole('button', { name: 'Show sub-categories of Gleison' })
      expect(collapsed).toHaveAttribute('aria-expanded', 'false')
      fireEvent.click(collapsed)
      expect(screen.getByRole('row', { name: 'Gleison › Clothes › Sportswear' })).toBeInTheDocument()
    })

    it('[AC P75-F02-manage-sub-levels-02] opens Add sub-category with that row as Parent', async () => {
      render(<CategoriesPage />)
      fireEvent.click(await screen.findByRole('button', { name: 'Add sub-category under Gleison › Clothes' }))

      expect(screen.getByRole('heading', { name: 'New category' })).toBeInTheDocument()
      expect(screen.getByRole('combobox', { name: 'Parent' })).toHaveValue('clothes')
    })

    it('creates a sub-level under the chosen parent and keeps it visible after the reload', async () => {
      createCategoryMock.mockResolvedValue(category('running', 'Running', { parentId: 'sport', depth: 3 }))
      render(<CategoriesPage />)
      fireEvent.click(await screen.findByRole('button', { name: 'Hide sub-categories of Gleison' }))
      fireEvent.click(screen.getByRole('button', { name: 'Add sub-category under Gleison' }))
      fireEvent.change(screen.getByLabelText(/^Name/), { target: { value: 'Shoes' } })
      fireEvent.click(screen.getByRole('button', { name: 'Add category' }))

      await waitFor(() =>
        expect(createCategoryMock).toHaveBeenCalledWith({ name: 'Shoes', active: true, isInvestment: false, isTithe: false, parentId: 'gleison' }),
      )
      expect(await screen.findByRole('button', { name: 'Hide sub-categories of Gleison' })).toBeInTheDocument()
    })

    it('[AC P75-F02-manage-sub-levels-03] moves a category to the parent chosen in edit', async () => {
      updateCategoryMock.mockResolvedValue(category('clothes', 'Clothes', { parentId: 'mercado' }))
      render(<CategoriesPage />)
      fireEvent.click(await screen.findByRole('button', { name: 'Edit Gleison › Clothes' }))
      fireEvent.change(screen.getByRole('combobox', { name: 'Parent' }), { target: { value: 'mercado' } })
      fireEvent.click(screen.getByRole('button', { name: 'Save' }))

      await waitFor(() =>
        expect(updateCategoryMock).toHaveBeenCalledWith('clothes', { name: 'Clothes', active: true, isInvestment: false, isTithe: false, parentId: 'mercado' }),
      )
    })

    it('[AC P75-F02-manage-sub-levels-08] hides an inactive parent and its sub-levels until Show inactive is on', async () => {
      getCategoriesMock.mockResolvedValue([
        category('gleison', 'Gleison', { active: false, subcategoryCount: 1 }),
        category('clothes', 'Clothes', { parentId: 'gleison', path: 'Gleison › Clothes', depth: 1, isEffectivelyActive: false }),
        category('mercado', 'Mercado'),
      ])
      render(<CategoriesPage />)
      await screen.findByRole('row', { name: 'Mercado' })
      expect(screen.queryByRole('row', { name: 'Gleison' })).not.toBeInTheDocument()
      expect(screen.queryByRole('row', { name: 'Gleison › Clothes' })).not.toBeInTheDocument()

      fireEvent.click(screen.getByLabelText('Show inactive'))

      expect(screen.getByRole('row', { name: 'Gleison › Clothes' })).toBeInTheDocument()
    })

    it('[AC P75-F02-manage-sub-levels-09] marks a category that is active itself below an inactive one', async () => {
      getCategoriesMock.mockResolvedValue([
        category('gleison', 'Gleison', { active: false, subcategoryCount: 1 }),
        category('clothes', 'Clothes', { parentId: 'gleison', path: 'Gleison › Clothes', depth: 1, isEffectivelyActive: false }),
        category('books', 'Books', { parentId: 'gleison', path: 'Gleison › Books', depth: 1, active: false }),
      ])
      render(<CategoriesPage />)
      fireEvent.click(await screen.findByLabelText('Show inactive'))

      const activeCell = (path: string) => within(screen.getByRole('row', { name: path })).getAllByRole('cell')[1]
      expect(activeCell('Gleison › Clothes')).toHaveTextContent('Active:Yes (parent inactive)')
      expect(activeCell('Gleison › Books')).toHaveTextContent('Active:No')
    })

    it('[AC P75-F02-manage-sub-levels-10] blocks deleting a category that has sub-categories', async () => {
      render(<CategoriesPage />)
      fireEvent.click(await screen.findByRole('button', { name: 'Delete Gleison' }))

      expect(screen.getByText('Delete or move the sub-categories of “Gleison” first.')).toBeInTheDocument()
      const confirmButtons = screen.getAllByRole('button', { name: 'Delete' })
      expect(confirmButtons[confirmButtons.length - 1]).toBeDisabled()
    })

    it('[AC P75-F02-manage-sub-levels-11] closes the dialog, reloads and says so when the category was deleted in the meantime', async () => {
      updateCategoryMock.mockRejectedValue(new ApiError("Category 'clothes' was not found.", 404))
      render(<CategoriesPage />)
      fireEvent.click(await screen.findByRole('button', { name: 'Edit Gleison › Clothes' }))
      fireEvent.change(screen.getByLabelText(/^Name/), { target: { value: 'Clothing' } })
      getCategoriesMock.mockResolvedValue([category('mercado', 'Mercado')])
      fireEvent.click(screen.getByRole('button', { name: 'Save' }))

      expect(await screen.findByText('This category no longer exists.')).toBeInTheDocument()
      expect(screen.queryByRole('heading', { name: 'Edit category' })).not.toBeInTheDocument()
      await waitFor(() => expect(screen.queryByRole('row', { name: 'Gleison' })).not.toBeInTheDocument())
    })

    it('[AC P75-F02-manage-sub-levels-13] shows the new path of every sub-level after a parent is renamed', async () => {
      updateCategoryMock.mockResolvedValue(category('gleison', 'G. Gibellato', { subcategoryCount: 1 }))
      render(<CategoriesPage />)
      fireEvent.click(await screen.findByRole('button', { name: 'Edit Gleison' }))
      fireEvent.change(screen.getByLabelText(/^Name/), { target: { value: 'G. Gibellato' } })
      getCategoriesMock.mockResolvedValue([
        category('gleison', 'G. Gibellato', { subcategoryCount: 1 }),
        category('clothes', 'Clothes', { parentId: 'gleison', path: 'G. Gibellato › Clothes', depth: 1 }),
      ])
      fireEvent.click(screen.getByRole('button', { name: 'Save' }))

      expect(await screen.findByRole('row', { name: 'G. Gibellato › Clothes' })).toBeInTheDocument()
    })

    describe('deleting a sub-level in use', () => {
      const IN_USE = TREE.map((row) => (row.id === 'clothes' ? { ...row, expenseCount: 42 } : row))
      const MOVE = 'Move to Gleison and delete'

      beforeEach(() => getCategoriesMock.mockResolvedValue(IN_USE))

      it('[AC P75-F03-delete-a-sub-level-in-use-02] sends nothing before the move is confirmed', async () => {
        render(<CategoriesPage />)
        fireEvent.click(await screen.findByRole('button', { name: 'Delete Gleison › Clothes' }))

        expect(
          screen.getByText("Delete Gleison › Clothes? Its 42 expenses and 1 sub-category move to Gleison. Gleison's totals don't change. This can't be undone."),
        ).toBeInTheDocument()
        await waitFor(() => expect(dialogButton('Cancel')).toHaveFocus())
        fireEvent.click(dialogButton('Cancel'))

        await waitFor(() => expect(screen.queryByRole('dialog', { hidden: true })).not.toBeInTheDocument())
        expect(deleteCategoryMock).not.toHaveBeenCalled()
      })

      it('moves to the parent, reloads and says what moved', async () => {
        deleteCategoryMock.mockResolvedValue(undefined)
        render(<CategoriesPage />, { wrapper: WithAppToaster })
        fireEvent.click(await screen.findByRole('button', { name: 'Delete Gleison › Clothes' }))
        getCategoriesMock.mockResolvedValue([category('gleison', 'Gleison', { expenseCount: 42 })])

        fireEvent.click(dialogButton(MOVE))

        expect(await screen.findByText('Deleted Clothes. 42 expenses and 1 sub-category moved to Gleison.')).toBeInTheDocument()
        expect(deleteCategoryMock).toHaveBeenCalledExactlyOnceWith('clothes', true)
        await waitFor(() => expect(screen.queryByRole('row', { name: 'Gleison › Clothes', hidden: true })).not.toBeInTheDocument())
      })

      it.each([
        ['refused', 409, 'Sportswear has 2 expenses. Move them to Clothes to delete it.'],
        ['of a category deleted elsewhere', 404, "Category 'sport' was not found."],
      ])('reloads the table behind the dialog after a delete %s', async (_, status, message) => {
        deleteCategoryMock.mockRejectedValue(new ApiError(message, status))
        render(<CategoriesPage />)
        fireEvent.click(await screen.findByRole('button', { name: 'Delete Gleison › Clothes › Sportswear' }))
        getCategoriesMock.mockResolvedValue(IN_USE.map((row) => (row.id === 'sport' ? { ...row, expenseCount: 2 } : row)))

        fireEvent.click(dialogButton('Delete'))

        expect(await screen.findByText(message)).toBeInTheDocument()
        await waitFor(() => expect(getCategoriesMock).toHaveBeenCalledTimes(2))
        fireEvent.click(dialogButton('Cancel'))
        fireEvent.click(await screen.findByRole('button', { name: 'Delete Gleison › Clothes › Sportswear', hidden: true }))
        await waitFor(() => expect(dialogButton('Move to Clothes and delete')).toBeEnabled())
      })

      it('[AC P75-F03-delete-a-sub-level-in-use-10] keeps the dialog open with the error and tries again with the same button', async () => {
        deleteCategoryMock.mockRejectedValueOnce(new ApiError('The data could not be saved.', 500)).mockResolvedValueOnce(undefined)
        render(<CategoriesPage />, { wrapper: WithAppToaster })
        fireEvent.click(await screen.findByRole('button', { name: 'Delete Gleison › Clothes' }))
        fireEvent.click(dialogButton(MOVE))

        expect(await within(screen.getByRole('dialog', { hidden: true })).findByText('The data could not be saved.')).toBeInTheDocument()
        expect(getCategoriesMock).toHaveBeenCalledOnce()
        fireEvent.click(dialogButton(MOVE))

        expect(await screen.findByText(/^Deleted Clothes/)).toBeInTheDocument()
        expect(deleteCategoryMock).toHaveBeenCalledTimes(2)
        await waitFor(() => expect(screen.queryByRole('dialog', { hidden: true })).not.toBeInTheDocument())
      })
    })
  })
})
