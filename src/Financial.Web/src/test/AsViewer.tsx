import type { ReactNode } from 'react'
import { CanSaveContext } from '../context/AccessContext'

export default function AsViewer({ children }: { children: ReactNode }) {
  return <CanSaveContext.Provider value={false}>{children}</CanSaveContext.Provider>
}
