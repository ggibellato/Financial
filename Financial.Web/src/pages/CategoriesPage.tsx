import { useState } from 'react'
import {
  Switch,
  Table,
  TableBody,
  TableHeader,
  TableHeaderCell,
  TableRow,
  makeStyles,
  tokens,
} from '@fluentui/react-components'
import { AddRegular, ChevronDownRegular, ChevronRightRegular } from '@fluentui/react-icons'
import AdminEntityPage from '../components/AdminEntityPage'
import CategoryFormDialog from '../components/CategoryFormDialog'
import ConfirmDeleteDialog from '../components/ConfirmDeleteDialog'
import DataTableCell from '../components/grid/DataTableCell'
import RowActionsCell, { IconAction } from '../components/grid/RowActionsCell'
import { rowDeleteState } from '../components/grid/rowDeleteState'
import { useCategories } from '../hooks/useCategories'
import { usePendingDelete } from '../hooks/usePendingDelete'
import { isNotFound } from '../api/apiError'
import type { CategoryDto } from '../api/types'
import TruncatedText from '../components/TruncatedText'
import ActionsColumnHeader from '../components/grid/ActionsColumnHeader'
import { selfAndAncestorIds, visibleCategoryRows } from '../utils/categoryTree'
import { MOBILE_MEDIA_QUERY } from '../styles/breakpoints'

const CATEGORY_GONE = 'This category no longer exists.'

const useStyles = makeStyles({
  name: {
    display: 'flex',
    alignItems: 'center',
    gap: tokens.spacingHorizontalXS,
    minWidth: 0,
  },
  toggleSpacer: {
    flexShrink: 0,
    width: '24px',
  },
  parentPath: {
    display: 'none',
    [`@media ${MOBILE_MEDIA_QUERY}`]: {
      display: 'inline',
      color: tokens.colorNeutralForeground3,
      whiteSpace: 'nowrap',
    },
  },
})

interface CategoryDialog {
  category: CategoryDto | null
  parentId: string | null
}

function activeLabel(category: CategoryDto): string {
  if (!category.active) return 'No'
  return category.isEffectivelyActive ? 'Yes' : 'Yes (parent inactive)'
}

function isDeleteBlocked(category: CategoryDto): boolean {
  return category.hasSubcategories || category.hasReferences
}

function deleteMessage(category: CategoryDto) {
  if (category.hasSubcategories) return <>Delete or move the sub-categories of &ldquo;{category.name}&rdquo; first.</>
  if (category.hasReferences) return <>&ldquo;{category.name}&rdquo; is still used by a transaction and cannot be deleted.</>
  return <>&ldquo;{category.name}&rdquo; will be permanently removed.</>
}

export default function CategoriesPage() {
  const styles = useStyles()
  const {
    categories,
    isLoading,
    error,
    retry,
    createCategory,
    updateCategory,
    deletingId,
    deleteError,
    deleteCategory,
  } = useCategories()
  const [dialog, setDialog] = useState<CategoryDialog | null>(null)
  const [collapsedIds, setCollapsedIds] = useState<ReadonlySet<string>>(new Set())
  const [notFoundMessage, setNotFoundMessage] = useState<string | null>(null)
  const deletion = usePendingDelete((row: CategoryDto) => deleteCategory(row.id))
  const pendingDelete = deletion.pendingRow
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
      actionError={deleteError ?? notFoundMessage}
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
          {pendingDelete && (
            <ConfirmDeleteDialog
              entityLabel="category"
              message={deleteMessage(pendingDelete)}
              confirmDisabled={isDeleteBlocked(pendingDelete)}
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
          {rows.map((category) => {
            const isCollapsed = collapsedIds.has(category.id)
            return (
              <TableRow key={category.id} aria-label={category.path}>
                <DataTableCell label="Name">
                  <div
                    className={styles.name}
                    style={{ paddingInlineStart: `calc(${category.depth} * ${tokens.spacingHorizontalM})` }}
                  >
                    {category.hasSubcategories ? (
                      <IconAction
                        label={`${isCollapsed ? 'Show' : 'Hide'} sub-categories of ${category.path}`}
                        icon={isCollapsed ? <ChevronRightRegular /> : <ChevronDownRegular />}
                        aria-expanded={!isCollapsed}
                        onClick={() => toggleCollapsed(category.id)}
                      />
                    ) : (
                      <span className={styles.toggleSpacer} />
                    )}
                    {category.depth > 0 && (
                      <span className={styles.parentPath} aria-hidden="true">
                        {category.path.slice(0, -category.name.length)}
                      </span>
                    )}
                    <TruncatedText text={category.name} />
                  </div>
                </DataTableCell>
                <DataTableCell label="Active">{activeLabel(category)}</DataTableCell>
                <DataTableCell label="Investment">{category.isInvestment ? 'Yes' : 'No'}</DataTableCell>
                <DataTableCell label="Tithe">{category.isTithe ? 'Yes' : 'No'}</DataTableCell>
                <RowActionsCell
                  itemName={category.path}
                  {...rowDeleteState(deletingId, category.id)}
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
            )
          })}
        </TableBody>
      </Table>
    </AdminEntityPage>
  )
}
