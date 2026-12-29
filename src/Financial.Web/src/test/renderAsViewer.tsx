import type { ReactElement } from 'react'
import type { RenderOptions } from '@testing-library/react'
import AsViewer from './AsViewer'
import { render } from './renderWithFluent'

export function renderAsViewer(ui: ReactElement, options?: RenderOptions) {
  return render(<AsViewer>{ui}</AsViewer>, options)
}
