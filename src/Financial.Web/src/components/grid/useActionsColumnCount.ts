import { useCanSave } from '../../context/AccessContext'

export function useActionsColumnCount(): number {
  return useCanSave() ? 1 : 0
}
