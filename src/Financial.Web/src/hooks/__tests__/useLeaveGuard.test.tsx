import { act, fireEvent, render, screen } from '@testing-library/react'
import { useState } from 'react'
import { createMemoryRouter, RouterProvider } from 'react-router-dom'
import { describe, expect, it, vi } from 'vitest'
import { useLeaveGuard } from '../useLeaveGuard'

function GuardedPage({ isDirty, onSwitch }: { isDirty: boolean; onSwitch: () => void }) {
  const guard = useLeaveGuard(isDirty)
  return (
    <>
      <p>Form</p>
      <input aria-label="Amount" onFocus={guard.recordFocus} />
      <button onClick={() => guard.confirmDiscard(onSwitch)}>Switch</button>
      {guard.isPromptOpen && (
        <>
          <button onClick={guard.keepEditing}>Keep editing</button>
          <button onClick={guard.discard}>Discard</button>
        </>
      )}
    </>
  )
}

function renderGuard(isDirty: boolean) {
  const onSwitch = vi.fn()
  const router = createMemoryRouter([
    { path: '/', element: <GuardedPage isDirty={isDirty} onSwitch={onSwitch} /> },
    { path: '/other', element: <p>Other page</p> },
  ])
  render(<RouterProvider router={router} />)
  return { router, onSwitch }
}

const click = (name: string) => fireEvent.click(screen.getByRole('button', { name }))

describe('useLeaveGuard', () => {
  it('holds back a move to another page until the changes are discarded', async () => {
    const { router } = renderGuard(true)
    screen.getByLabelText('Amount').focus()
    screen.getByRole('button', { name: 'Switch' }).focus()

    await act(() => router.navigate('/other'))
    expect(screen.getByText('Form')).toBeInTheDocument()

    click('Keep editing')
    expect(screen.queryByRole('button', { name: 'Discard' })).not.toBeInTheDocument()
    expect(screen.getByLabelText('Amount')).toHaveFocus()
    expect(screen.getByText('Form')).toBeInTheDocument()

    await act(() => router.navigate('/other'))
    click('Discard')
    expect(await screen.findByText('Other page')).toBeInTheDocument()
  })

  it('lets a move go when nothing changed, and never holds back one within the page', async () => {
    const { router } = renderGuard(false)
    await act(() => router.navigate('/other'))
    expect(screen.getByText('Other page')).toBeInTheDocument()

    const dirty = renderGuard(true)
    await act(() => dirty.router.navigate('/?tab=2'))
    expect(screen.queryByRole('button', { name: 'Discard' })).not.toBeInTheDocument()
  })

  it('goes on by itself once the changes are saved while it waits', async () => {
    function SavingPage() {
      const [isDirty, setIsDirty] = useState(true)
      return (
        <>
          <GuardedPage isDirty={isDirty} onSwitch={vi.fn()} />
          <button onClick={() => setIsDirty(false)}>Saved</button>
        </>
      )
    }
    const router = createMemoryRouter([
      { path: '/', element: <SavingPage /> },
      { path: '/other', element: <p>Other page</p> },
    ])
    render(<RouterProvider router={router} />)
    await act(() => router.navigate('/other'))
    expect(screen.getByText('Form')).toBeInTheDocument()

    click('Saved')

    expect(await screen.findByText('Other page')).toBeInTheDocument()
  })

  it('asks before an action on the page itself, with the same prompt', () => {
    const { onSwitch } = renderGuard(true)

    click('Switch')
    expect(onSwitch).not.toHaveBeenCalled()
    click('Discard')

    expect(onSwitch).toHaveBeenCalledTimes(1)
    expect(screen.queryByRole('button', { name: 'Discard' })).not.toBeInTheDocument()
  })

  it.each([
    [true, true],
    [false, false],
  ])('turns the browser warning on only while there are changes: %s', (isDirty, isWarned) => {
    renderGuard(isDirty)
    const event = new Event('beforeunload', { cancelable: true })

    window.dispatchEvent(event)

    expect(event.defaultPrevented).toBe(isWarned)
  })
})
