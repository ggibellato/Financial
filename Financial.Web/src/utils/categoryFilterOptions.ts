import type { ColumnFilterOption } from '../components/grid/ColumnFilterChecklist'
import { DIRECT_SUFFIX } from './categoryBreakdown'
import { PATH_SEPARATOR } from './categoryTree'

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
    const values = rowPaths.filter((rowPath) => rowPath === path || rowPath.startsWith(path + PATH_SEPARATOR))
    const category = { label: path, values }
    const hasDirectLine = values.length > 1 && values.includes(path)
    return hasDirectLine ? [category, { label: path + DIRECT_SUFFIX, values: [path] }] : [category]
  })
}
