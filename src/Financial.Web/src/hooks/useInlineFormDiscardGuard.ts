import { useDiscardPrompt } from './useDiscardPrompt'

interface InlineFormActions<Row extends { id: string }> {
  isDirty: boolean
  editingId: string | null
  showNewForm: () => void
  showEditForm: (row: Row) => void
  cancelForm: () => void
  requestDelete: (row: Row) => void
}

export function useInlineFormDiscardGuard<Row extends { id: string }>({
  isDirty,
  editingId,
  showNewForm,
  showEditForm,
  cancelForm,
  requestDelete,
}: InlineFormActions<Row>) {
  const { confirmDiscard, isPromptOpen, keepEditing, discard } = useDiscardPrompt(isDirty)

  return {
    openNewForm: () => confirmDiscard(showNewForm),
    openEditForm: (row: Row) => confirmDiscard(() => showEditForm(row)),
    cancelForm: () => confirmDiscard(cancelForm),
    requestDelete: (row: Row) => (row.id === editingId ? confirmDiscard(() => requestDelete(row)) : requestDelete(row)),
    dialogProps: { open: isPromptOpen, onKeepEditing: keepEditing, onDiscard: discard },
  }
}
