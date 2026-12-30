import { describe, expect, it, vi } from 'vitest'
import { reportSignIn } from '../../api/signInState'
import { act, render, screen } from '../../test/renderWithFluent'
import SignInExpiredBar from '../SignInExpiredBar'

vi.mock('../../api/financialApiClient', () => ({ apiClient: { getAccess: vi.fn() } }))

describe('SignInExpiredBar', () => {
  it('appears when the sign-in expires, opens the sign-in in a new tab, and goes away after it', () => {
    render(<SignInExpiredBar />)
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()

    act(() => reportSignIn(true))

    expect(screen.getByRole('alert')).toHaveTextContent('Your sign-in expired. Sign in again in a new tab, then come back here.')
    const link = screen.getByRole('link', { name: 'Sign in' })
    expect(link).toHaveAttribute('href', '/')
    expect(link).toHaveAttribute('target', '_blank')

    act(() => reportSignIn(false))
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })
})
