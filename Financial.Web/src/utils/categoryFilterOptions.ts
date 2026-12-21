import { DIRECT_SUFFIX } from './categoryBreakdown'
import { PATH_SEPARATOR } from './categoryTree'

export interface ColumnFilterOption {
  label: string
  values: string[]
}

function selfAndAncestorPaths(path: string): string[] {
  const names = path.split(PATH_SEPARATOR)
  return names.map((_, index) => names.slice(0, index + 1).join(PATH_SEPARATOR))
}

function compareInTreeOrder(a: string, b: string): number {
  const namesA = a.split(PATH_SEPARATOR)
  const namesB = b.split(PATH_SEPARATOR)
  const level = namesA.findIndex((name, index) => name !== namesB[index])
  if (level === -1) return namesA.length - namesB.length
  return namesA[level].localeCompare(namesB[level] ?? '', undefined, { sensitivity: 'accent' })
}

export function categoryFilterOptions(rowPaths: string[]): ColumnFilterOption[] {
  const paths = [...new Set(rowPaths.flatMap(selfAndAncestorPaths))].sort(compareInTreeOrder)
  return paths.flatMap((path) => {
    const pathsBelow = rowPaths.filter((rowPath) => rowPath.startsWith(path + PATH_SEPARATOR))
    if (!rowPaths.includes(path)) return [{ label: path, values: pathsBelow }]
    const category = { label: path, values: [path, ...pathsBelow] }
    return pathsBelow.length === 0 ? [category] : [category, { label: path + DIRECT_SUFFIX, values: [path] }]
  })
}
