import { act, renderHook } from '@testing-library/react'
import { useEffect, type ReactNode } from 'react'
import type { InvestmentScope, SelectedNode } from '../api/types'
import { SelectedNodeProvider, useSelectedNode } from '../context/SelectedNodeContext'

export function createSelectedNodeWrapper(scope: InvestmentScope = 'active') {
  let setNodeRef: ((node: SelectedNode | null) => void) | undefined

  function NodeControl() {
    const { setSelectedNode } = useSelectedNode()
    setNodeRef = setSelectedNode
    return null
  }

  function Wrapper({ children }: { children: ReactNode }) {
    return (
      <SelectedNodeProvider scope={scope}>
        <NodeControl />
        {children}
      </SelectedNodeProvider>
    )
  }

  return {
    wrapper: Wrapper,
    setNode: (node: SelectedNode | null) => act(() => { setNodeRef?.(node) }),
  }
}

export function createPreselectedNodeWrapper(node: SelectedNode) {
  function MountWhenSelected({ children }: { children: ReactNode }) {
    const { selectedNode, setSelectedNode } = useSelectedNode()
    useEffect(() => setSelectedNode(node), [setSelectedNode])
    return selectedNode ? children : null
  }

  return function Wrapper({ children }: { children: ReactNode }) {
    return (
      <SelectedNodeProvider>
        <MountWhenSelected>{children}</MountWhenSelected>
      </SelectedNodeProvider>
    )
  }
}

export function isLoadingOnFirstRender(useLoadingHook: () => { isLoading: boolean }, node: SelectedNode): boolean {
  const loadingByRender: boolean[] = []
  renderHook(
    () => {
      const result = useLoadingHook()
      loadingByRender.push(result.isLoading)
      return result
    },
    { wrapper: createPreselectedNodeWrapper(node) },
  )
  return loadingByRender[0]
}
