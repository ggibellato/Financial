import { useState } from 'react'
import {
  Switch,
  Table,
  TableBody,
  TableHeader,
  TableHeaderCell,
  TableRow,
} from '@fluentui/react-components'
import { AddRegular } from '@fluentui/react-icons'
import AdminEntityPage from '../components/AdminEntityPage'
import CategoryFormDialog from '../components/CategoryFormDialog'
import CategoryNameCell from '../components/CategoryNameCell'
import DeleteCategoryDialog from '../components/DeleteCategoryDialog'
import DataTableCell from '../components/grid/DataTableCell'
import RowActionsCell, { IconAction } from '../components/grid/RowActionsCell'
import { useCategories } from '../hooks/useCategories'
import { useConfirmedDelete } from '../hooks/useConfirmedDelete'
import { useSuccessToast } from '../hooks/useSuccessToast'
import { isConflict, isNotFound } from '../api/apiError'
import type { CategoryDto } from '../api/types'
import ActionsColumnHeader from '../components/grid/ActionsColumnHeader'
import { categoryDeletedMessage, moveDestination } from '../utils/categoryDelete'
import { selfAndAncestorIds, visibleCategoryRows } from '../utils/categoryTree'
import { deleteFailedMessage } from '../utils/formatters'

const CATEGORY_GONE = 'This category no longer exists.'

interface CategoryDialog {
  category: CategoryDto | null
  parentId: string | null
}

function activeLabel(category: CategoryDto): string {
  if (!category.active) return 'No'
  return category.isEffectivelyActive ? 'Yes' : 'Yes (parent inactive)'
}

export default function CategoriesPage() {
  const {
    categories,
    isLoading,
    error,
    retry,
    createCategory,
    updateCategory,
    deleteCategory,
  } = useCategories()
  const [dialog, setDialog] = useState<CategoryDialog | null>(null)
  const [collapsedIds, setCollapsedIds] = useState<ReadonlySet<string>>(new Set())
  const [notFoundMessage, setNotFoundMessage] = useState<string | null>(null)
  const { showSuccess } = useSuccessToast()
  const destinationOf = (category: CategoryDto) => moveDestination(category, categories)
  const remove = async (category: CategoryDto) => {
    try {
      await deleteCategory(category.id, destinationOf(category) !== undefined)
    } catch (err: unknown) {
      if (isNotFound(err) || isConflict(err)) retry()
      throw err
    }
  }
  const deletion = useConfirmedDelete(
    remove,
    () => deleteFailedMessage('category'),
    (category) => showSuccess(categoryDeletedMessage(category, destinationOf(category))),
  )
  const [showInactive, setShowInactive] = useState(false)

  const rows = visibleCategoryRows(categories, collapsedIds, showInactive)

  const openDialog = (next: CategoryDialog) => {
    setNotFoundMessage(null)
    setDialog(next)
  }

  const toggleCollapsed = (id: string) =>
    setCollapsedIds((current) => {
      const next = new Set(current)
      if (!next.delete(id)) next.add(id)
      return next
    })

  const expandAncestorsOf = (parentId: string | null) => {
    if (parentId === null) return
    const ancestors = new Set(selfAndAncestorIds(categories, parentId))
    setCollapsedIds((current) => new Set([...current].filter((id) => !ancestors.has(id))))
  }

  const save = (name: string, active: boolean, isInvestment: boolean, isTithe: boolean, parentId: string | null) =>
    dialog?.category
      ? updateCategory(dialog.category.id, { name, active, isInvestment, isTithe, parentId })
      : createCategory({ name, active, isInvestment, isTithe, parentId })

  const handleFormSubmit = async (name: string, active: boolean, isInvestment: boolean, isTithe: boolean, parentId: string | null) => {
    try {
      const saved = await save(name, active, isInvestment, isTithe, parentId)
      expandAncestorsOf(parentId)
      setDialog(null)
      return saved
    } catch (err: unknown) {
      if (!isNotFound(err)) throw err
      setDialog(null)
      setNotFoundMessage(CATEGORY_GONE)
      retry()
    }
  }

  const requestDelete = (category: CategoryDto) => {
    setNotFoundMessage(null)
    deletion.request(category)
  }

  return (
    <AdminEntityPage
      title="Categories"
      createLabel="New category"
      onCreate={() => openDialog({ category: null, parentId: null })}
      belowHeader={
        <Switch
          label="Show inactive"
          checked={showInactive}
          onChange={(e) => setShowInactive(e.target.checked)}
        />
      }
      actionError={notFoundMessage}
      isLoading={isLoading}
      loadError={error}
      onRetry={retry}
      isEmpty={rows.length === 0}
      emptyMessage={categories.length === 0 ? 'No categories yet — create one to get started.' : 'No active categories.'}
      dialogs={
        <>
          {dialog && (
            <CategoryFormDialog
              category={dialog.category}
              categories={categories}
              initialParentId={dialog.parentId}
              onCancel={() => setDialog(null)}
              onSubmit={handleFormSubmit}
            />
          )}
          {deletion.target && (
            <DeleteCategoryDialog
              category={deletion.target}
              destination={destinationOf(deletion.target)}
              open={deletion.isOpen}
              isDeleting={deletion.isDeleting}
              error={deletion.error}
              onConfirm={deletion.confirm}
              onCancel={deletion.cancel}
            />
          )}
        </>
      }
    >
      <Table aria-label="Categories" className="data-table">
        <TableHeader>
          <TableRow>
            <TableHeaderCell>Name</TableHeaderCell>
            <TableHeaderCell>Active</TableHeaderCell>
            <TableHeaderCell>Investment</TableHeaderCell>
            <TableHeaderCell>Tithe</TableHeaderCell>
            <ActionsColumnHeader />
          </TableRow>
        </TableHeader>
        <TableBody>
          {rows.map((category) => (
            <TableRow key={category.id} aria-label={category.path}>
              <DataTableCell label="Name">
                <CategoryNameCell
                  name={category.name}
                  path={category.path}
                  depth={category.depth}
                  isExpanded={category.hasSubcategories ? !collapsedIds.has(category.id) : undefined}
                  onToggle={() => toggleCollapsed(category.id)}
                  reservesArrow
                />
              </DataTableCell>
              <DataTableCell label="Active">{activeLabel(category)}</DataTableCell>
              <DataTableCell label="Investment">{category.isInvestment ? 'Yes' : 'No'}</DataTableCell>
              <DataTableCell label="Tithe">{category.isTithe ? 'Yes' : 'No'}</DataTableCell>
              <RowActionsCell
                itemName={category.path}
                onEdit={() => openDialog({ category, parentId: category.parentId })}
                onDelete={() => requestDelete(category)}
              >
                <IconAction
                  label={`Add sub-category under ${category.path}`}
                  icon={<AddRegular />}
                  onClick={() => openDialog({ category: null, parentId: category.id })}
                />
              </RowActionsCell>
            </TableRow>
          ))}
        </TableBody>
      </Table>
    </AdminEntityPage>
  )
}
