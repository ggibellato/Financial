import { createMemoryRouter, Outlet, RouterProvider } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { act, render, screen } from '../../test/renderWithFluent'
import PageCrash from '../PageCrash'

function BrokenPage(): never {
  throw new Error('Broken page')
}

describe('PageCrash', () => {
  afterEach(() => vi.restoreAllMocks())

  it('takes the place of a page that throws, keeps the menu around it and goes away on another page', async () => {
    vi.spyOn(console, 'error').mockImplementation(() => {})
    const router = createMemoryRouter([
      {
        path: '/',
        element: (
          <>
            <nav>Menu</nav>
            <Outlet />
          </>
        ),
        children: [
          {
            errorElement: <PageCrash />,
            children: [
              { index: true, element: <BrokenPage /> },
              { path: 'other', element: <p>Other page</p> },
            ],
          },
        ],
      },
    ])
    render(<RouterProvider router={router} />)

    expect(await screen.findByRole('alert')).toHaveTextContent('Something went wrong')
    expect(screen.getByRole('button', { name: 'Reload' })).toBeInTheDocument()
    expect(screen.getByText('Menu')).toBeInTheDocument()

    await act(() => router.navigate('/other'))

    expect(screen.getByText('Other page')).toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })
})
