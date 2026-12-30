import { Toaster } from '@fluentui/react-components'
import { describe, expect, it, vi } from 'vitest'
import { reportSignInExpired } from '../../api/signInExpired'
import { APP_TOASTER_ID } from '../../hooks/useSuccessToast'
import { act, render, screen } from '../../test/renderWithFluent'
import SignInExpiredBar from '../SignInExpiredBar'

vi.mock('../../api/financialApiClient', () => ({ apiClient: { getAccess: vi.fn() } }))

const renderBar = () => {
  const view = (hasField: boolean) => (
    <>
      <Toaster toasterId={APP_TOASTER_ID} />
      <SignInExpiredBar />
      {hasField && <input aria-label="Description" />}
    </>
  )
  const { rerender } = render(view(true))
  return { removeField: () => rerender(view(false)) }
}

const signInLink = () => screen.getByRole('link', { name: 'Sign in' })

describe('SignInExpiredBar', () => {
  it('appears when the sign-in expires, and opens the sign-in in a new tab', () => {
    renderBar()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()

    act(() => reportSignInExpired(true))

    expect(screen.getByRole('alert')).toHaveTextContent('Your sign-in expired. Keep this page open, sign in again in a new tab, then come back.')
    expect(signInLink()).toHaveAttribute('href', '/')
    expect(signInLink()).toHaveAttribute('target', '_blank')
  })

  it('goes away after the sign-in, says so, and puts the focus back where it was', async () => {
    renderBar()
    screen.getByLabelText('Description').focus()
    act(() => reportSignInExpired(true))
    act(() => signInLink().focus())

    act(() => reportSignInExpired(false))

    expect(screen.queryByRole('link', { name: 'Sign in' })).not.toBeInTheDocument()
    expect(screen.getByLabelText('Description')).toHaveFocus()
    expect(await screen.findByText('You are signed in again.')).toBeInTheDocument()
  })

  it('keeps the focus at the top of the page when the place it came from is gone', () => {
    const { removeField } = renderBar()
    screen.getByLabelText('Description').focus()
    act(() => reportSignInExpired(true))
    act(() => signInLink().focus())
    removeField()

    act(() => reportSignInExpired(false))

    expect(document.activeElement).not.toBe(document.body)
  })

  it('leaves the focus alone when it is elsewhere, and says nothing while the sign-in works', () => {
    renderBar()
    act(() => reportSignInExpired(false))
    expect(screen.queryByText('You are signed in again.')).not.toBeInTheDocument()

    act(() => reportSignInExpired(true))
    screen.getByLabelText('Description').focus()
    act(() => reportSignInExpired(false))

    expect(screen.getByLabelText('Description')).toHaveFocus()
  })
})
