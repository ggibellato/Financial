export const SEGMENT_CLASSES: readonly string[] = ['Equity', 'RealEstate']

export const MAX_SEGMENT_LENGTH = 40

export function segmentKey(segment: string): string {
  return segment.trim().toLocaleLowerCase()
}

export const NO_SEGMENT = 'No segment'

interface SegmentedItem {
  assetName: string
  segment: string | null
}

export function groupBySegment<T extends SegmentedItem>(items: readonly T[]): { name: string; items: T[] }[] {
  const byKey = new Map<string, { name: string; items: T[] }>()
  const byName = [...items].sort((a, b) => a.assetName.localeCompare(b.assetName))
  for (const item of byName) {
    const key = item.segment === null ? '' : segmentKey(item.segment)
    const group = byKey.get(key) ?? { name: item.segment ?? NO_SEGMENT, items: [] }
    byKey.set(key, { ...group, items: [...group.items, item] })
  }
  return [...byKey]
    .sort(([a], [b]) => (a === '' ? 1 : b === '' ? -1 : a.localeCompare(b)))
    .map(([, group]) => group)
}

export function distinctSegments(segments: readonly (string | null | undefined)[]): string[] {
  const byKey = new Map<string, string>()
  const named = segments.flatMap((s) => (s?.trim() ? [s.trim()] : [])).sort((a, b) => a.localeCompare(b))
  for (const segment of named) {
    if (!byKey.has(segmentKey(segment))) byKey.set(segmentKey(segment), segment)
  }
  return [...byKey.values()]
}
