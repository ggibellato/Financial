import { fireEvent, render, screen, waitFor } from '../../test/renderWithFluent'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import CategoriesPage from '../CategoriesPage'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { CategoryDto } from '../../api/types'
import { never } from '../../test-utils/deferred'
import { duplicateNameRejection, expectDuplicateUnderName } from '../../test-utils/duplicateName'
import { category } from '../../test/category'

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
  category('c1', 'Mercado', { hasReferences: true }),
  category('c2', 'Extras'),
  category('c3', 'Reserva', { active: false }),
]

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
    updateCategoryMock.mockResolvedValue(category('c1', 'Mercado Renamed', { hasReferences: true }))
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

    fireEvent.click(screen.getByRole('button', { name: 'Edit Fruit' }))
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

  it('disables delete confirmation when the category still has references', async () => {
    render(<CategoriesPage />)
    await waitFor(() => expect(screen.getByText('Mercado')).toBeInTheDocument())

    fireEvent.click(screen.getByRole('button', { name: 'Delete Mercado' }))

    expect(screen.getByText(/still used by a transaction and cannot be deleted/)).toBeInTheDocument()
    const confirmButtons = screen.getAllByRole('button', { name: 'Delete' })
    expect(confirmButtons[confirmButtons.length - 1]).toBeDisabled()
  })

  it('deletes a category with no references', async () => {
    deleteCategoryMock.mockResolvedValue(undefined)
    render(<CategoriesPage />)
    await waitFor(() => expect(screen.getByText('Extras')).toBeInTheDocument())

    fireEvent.click(screen.getByRole('button', { name: 'Delete Extras' }))

    expect(screen.getByText(/will be permanently removed/)).toBeInTheDocument()
    const confirmButtons = screen.getAllByRole('button', { name: 'Delete' })
    fireEvent.click(confirmButtons[confirmButtons.length - 1])

    await waitFor(() => expect(deleteCategoryMock).toHaveBeenCalledWith('c2'))
  })

  it('says the row is being deleted and keeps its Delete focusable but inert', async () => {
    deleteCategoryMock.mockReturnValue(new Promise(() => undefined))
    render(<CategoriesPage />)
    await waitFor(() => expect(screen.getByText('Extras')).toBeInTheDocument())

    fireEvent.click(screen.getByRole('button', { name: 'Delete Extras' }))
    const confirmButtons = screen.getAllByRole('button', { name: 'Delete' })
    fireEvent.click(confirmButtons[confirmButtons.length - 1])

    const deleting = await screen.findByRole('button', { name: 'Deleting Extras' })
    expect(deleting).toHaveAttribute('aria-disabled', 'true')
    expect(deleting).toBeEnabled()
    fireEvent.click(deleting)
    await waitFor(() => expect(screen.queryByText(/will be permanently removed/)).not.toBeInTheDocument())
    expect(deleteCategoryMock).toHaveBeenCalledOnce()
  })

  it('blocks the other rows\' Delete while one delete runs, and says why', async () => {
    deleteCategoryMock.mockReturnValue(new Promise(() => undefined))
    render(<CategoriesPage />)
    await waitFor(() => expect(screen.getByText('Extras')).toBeInTheDocument())

    fireEvent.click(screen.getByRole('button', { name: 'Delete Extras' }))
    const confirmButtons = screen.getAllByRole('button', { name: 'Delete' })
    fireEvent.click(confirmButtons[confirmButtons.length - 1])

    await screen.findByRole('button', { name: 'Deleting Extras' })
    const other = screen.getByRole('button', { name: 'Delete Mercado' })
    expect(other).toHaveAttribute('aria-disabled', 'true')
    expect(other).toHaveAccessibleDescription('Another delete is in progress.')
  })
})
