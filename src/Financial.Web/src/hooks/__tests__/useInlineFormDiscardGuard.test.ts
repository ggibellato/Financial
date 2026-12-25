import { act, renderHook } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { useInlineFormDiscardGuard } from '../useInlineFormDiscardGuard'

const EDITED = { id: 'edited' }
const OTHER = { id: 'other' }

function renderGuard(isDirty: boolean) {
  const actions = {
    showNewForm: vi.fn(),
    showEditForm: vi.fn(),
    cancelForm: vi.fn(),
    requestDelete: vi.fn(),
  }
  const { result } = renderHook(() => useInlineFormDiscardGuard({ isDirty, editingId: EDITED.id, ...actions }))
  return { result, actions }
}

describe('useInlineFormDiscardGuard', () => {
  it('runs every action at once when the form is clean', () => {
    const { result, actions } = renderGuard(false)

    act(() => result.current.openNewForm())
    act(() => result.current.openEditForm(OTHER))
    act(() => result.current.cancelForm())
    act(() => result.current.requestDelete(EDITED))

    expect(actions.showNewForm).toHaveBeenCalledOnce()
    expect(actions.showEditForm).toHaveBeenCalledWith(OTHER)
    expect(actions.cancelForm).toHaveBeenCalledOnce()
    expect(actions.requestDelete).toHaveBeenCalledWith(EDITED)
    expect(result.current.dialogProps.open).toBe(false)
  })

  it('asks first when the form is dirty and runs the action on discard', () => {
    const { result, actions } = renderGuard(true)

    act(() => result.current.openEditForm(OTHER))

    expect(actions.showEditForm).not.toHaveBeenCalled()
    expect(result.current.dialogProps.open).toBe(true)

    act(() => result.current.dialogProps.onDiscard())

    expect(actions.showEditForm).toHaveBeenCalledWith(OTHER)
    expect(result.current.dialogProps.open).toBe(false)
  })

  it('asks before deleting the row being edited but deletes another row at once', () => {
    const { result, actions } = renderGuard(true)

    act(() => result.current.requestDelete(OTHER))
    expect(actions.requestDelete).toHaveBeenCalledWith(OTHER)
    expect(result.current.dialogProps.open).toBe(false)

    act(() => result.current.requestDelete(EDITED))
    expect(actions.requestDelete).toHaveBeenCalledOnce()
    expect(result.current.dialogProps.open).toBe(true)
  })
})
