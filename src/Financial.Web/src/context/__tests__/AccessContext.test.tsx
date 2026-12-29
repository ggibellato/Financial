import { beforeEach, describe, expect, it, vi } from 'vitest'
import { reportAccessDenied } from '../../api/accessDenied'
import { ApiError, NETWORK_FAILURE_STATUS } from '../../api/apiError'
import type { FinancialApiClient } from '../../api/financialApiClient'
import { act, fireEvent, render, screen } from '../../test/renderWithFluent'
import { AccessProvider, useCanSave } from '../AccessContext'

const { getAccessMock } = vi.hoisted(() => ({ getAccessMock: vi.fn<FinancialApiClient['getAccess']>() }))

vi.mock('../../api/financialApiClient', () => ({ apiClient: { getAccess: getAccessMock } }))

const DENIED = new ApiError("This account can't open this app.", 403, { code: 'accessDenied', email: 'stranger@example.com' })

function Page() {
  return <button type="button">{useCanSave() ? 'Save' : 'Only look'}</button>
}

const renderApp = async () => {
  await act(async () => {
    render(
      <AccessProvider>
        <Page />
      </AccessProvider>,
    )
  })
}

const expectNoPage = () => {
  expect(screen.queryByRole('button', { name: /Save|Only look/ })).not.toBeInTheDocument()
}

describe('AccessProvider', () => {
  beforeEach(() => {
    getAccessMock.mockReset()
  })

  it.each([
    [true, 'Save'],
    [false, 'Only look'],
  ])('shows the app with canSave %s', async (canSave, label) => {
    getAccessMock.mockResolvedValue({ email: 'a@example.com', role: 'any', canSave, readOnlyReason: null })

    await renderApp()

    expect(screen.getByRole('button', { name: label })).toBeInTheDocument()
  })

  it('[AC P79-F03-read-only-screens-06] shows only the loading state until the answer arrives', async () => {
    getAccessMock.mockReturnValue(new Promise(() => {}))

    await renderApp()

    expect(screen.getByRole('status')).toHaveTextContent('Loading…')
    expect(screen.queryByRole('button')).not.toBeInTheDocument()
  })

  it.each([
    ['the server does not respond', new ApiError('Failed to fetch', NETWORK_FAILURE_STATUS), "Couldn't check your access."],
    ['the access file is broken', new ApiError("The app can't check who may open it. Look at the app's log.", 503, { code: 'accessUnavailable' }), "The app can't check who may open it. Look at the app's log."],
    ['nobody is signed in', new ApiError('Sign in to open this app.', 401, { code: 'signInRequired' }), 'Sign in to open this app.'],
  ])('[AC P79-F03-read-only-screens-06] shows the error and Try again, never the app, when %s', async (_, error, message) => {
    getAccessMock.mockRejectedValueOnce(error).mockResolvedValueOnce({ email: null, role: 'admin', canSave: true, readOnlyReason: null })

    await renderApp()

    expect(screen.getByRole('alert')).toHaveTextContent(message)
    expect(screen.getAllByRole('button').map((button) => button.textContent)).toEqual(['Try again'])

    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'Try again' }))
    })

    expect(screen.getByRole('button', { name: 'Save' })).toBeInTheDocument()
  })

  it('[AC P79-F03-read-only-screens-07] shows an account that is not on the list its email, and no app', async () => {
    getAccessMock.mockRejectedValue(DENIED)

    await renderApp()

    expect(screen.getByRole('alert')).toHaveTextContent("This account can't open this app.You are signed in as stranger@example.com.")
    expectNoPage()
  })

  it('[AC P79-F03-read-only-screens-07] replaces the app when access ends during use', async () => {
    getAccessMock.mockResolvedValue({ email: 'a@example.com', role: 'viewer', canSave: false, readOnlyReason: 'readOnlyAccess' })
    await renderApp()

    act(() => reportAccessDenied(DENIED))

    expect(screen.getByRole('heading', { name: "This account can't open this app." })).toBeInTheDocument()
    expectNoPage()
  })

  it('keeps the app open after any other refusal', async () => {
    getAccessMock.mockResolvedValue({ email: 'a@example.com', role: 'viewer', canSave: false, readOnlyReason: 'readOnlyAccess' })
    await renderApp()

    act(() => reportAccessDenied(new ApiError('This account can only read. Nothing was saved.', 403, { code: 'readOnlyAccess' })))

    expect(screen.getByRole('button', { name: 'Only look' })).toBeInTheDocument()
  })
})
