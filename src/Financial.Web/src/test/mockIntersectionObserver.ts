import { act } from '@testing-library/react'
import { vi } from 'vitest'

export function mockIntersectionObserver() {
  const watching = new Map<Element, (isIntersecting: boolean) => void>()
  class FakeIntersectionObserver {
    private readonly targets: Element[] = []
    private readonly callback: IntersectionObserverCallback
    constructor(callback: IntersectionObserverCallback) {
      this.callback = callback
    }
    observe(target: Element) {
      this.targets.push(target)
      watching.set(target, (isIntersecting) => this.callback([{ isIntersecting, target } as IntersectionObserverEntry], this as unknown as IntersectionObserver))
    }
    disconnect() {
      this.targets.forEach((target) => watching.delete(target))
    }
  }
  vi.stubGlobal('IntersectionObserver', FakeIntersectionObserver)
  const flushPendingEffects = () => act(async () => {})
  const report = async (isIntersecting: boolean) => {
    await flushPendingEffects()
    await act(async () => [...watching.values()].forEach((notify) => notify(isIntersecting)))
  }
  return {
    scrollNearTheEnd: () => report(true),
    stayAwayFromTheEnd: () => report(false),
    isWatching: () => watching.size > 0,
  }
}
