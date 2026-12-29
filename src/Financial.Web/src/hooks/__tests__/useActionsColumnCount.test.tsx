import { renderHook } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import AsViewer from '../../test/AsViewer'
import { useActionsColumnCount } from '../useActionsColumnCount'

describe('useActionsColumnCount', () => {
  it('counts the actions column of a person who can save', () => {
    expect(renderHook(() => useActionsColumnCount()).result.current).toBe(1)
  })

  it('counts no actions column for a viewer', () => {
    expect(renderHook(() => useActionsColumnCount(), { wrapper: AsViewer }).result.current).toBe(0)
  })
})
