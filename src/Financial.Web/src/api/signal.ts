type Listener<T> = (value: T) => void

export function createSignal<T>() {
  const listeners = new Set<Listener<T>>()

  return {
    listen(listener: Listener<T>): () => void {
      listeners.add(listener)
      return () => {
        listeners.delete(listener)
      }
    },
    report(value: T): void {
      listeners.forEach((listener) => listener(value))
    },
  }
}
