import { act, fireEvent, render as renderApp, screen, waitFor, within } from '@testing-library/react'
import type { ReactElement } from 'react'
import { MemoryRouter, Navigate, Route, Routes } from 'react-router-dom'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import App from '../App'
import { apiClient } from '../api/financialApiClient'
import { reportSignInExpired } from '../api/signInExpired'
import type { AccessDto } from '../api/types'
import { NAV_TREE, findNavLocation } from '../navigation/navTree'
import { mockMatchMedia } from '../test/mockMatchMedia'

const AppWithRoutes = ({ initialEntry = '/investments/active-investments' }: { initialEntry?: string }) => (
  <MemoryRouter initialEntries={[initialEntry]}>
    <Routes>
      <Route path="/" element={<App />}>
        <Route path="investments/active-investments" element={<p>Investments domain content</p>} />
        <Route path="cashflow/mensais" element={<p>CashFlow domain content</p>} />
        <Route path="cashflow/form" element={<input aria-label="Description" />} />
        <Route path="*" element={<Navigate to="/investments/active-investments" replace />} />
      </Route>
    </Routes>
  </MemoryRouter>
)

const ADMIN: AccessDto = { email: null, role: 'admin', canSave: true, readOnlyReason: null }
const VIEWER: AccessDto = { email: 'viewer@example.com', role: 'viewer', canSave: false, readOnlyReason: 'readOnlyAccess' }

const ADMIN_ON_READ_ONLY_PUBLIC_ADDRESS: AccessDto = { email: 'admin@example.com', role: 'admin', canSave: false, readOnlyReason: 'publicReadOnly' }

const answerAccess = (access: AccessDto) => vi.spyOn(apiClient, 'getAccess').mockResolvedValue(access)

const render = async (ui: ReactElement) => {
  await act(async () => {
    renderApp(ui)
  })
}

const openRailCategory = (label: string) =>
  fireEvent.click(within(screen.getByRole('navigation', { name: 'Main' })).getByRole('button', { name: label }))

describe('App', () => {
  beforeEach(() => {
    answerAccess(ADMIN)
  })

  afterEach(() => {
    vi.restoreAllMocks()
    sessionStorage.clear()
    localStorage.clear()
  })

  it('renders the sidebar with all three categories', async () => {
    await render(<AppWithRoutes />)

    const sidebar = screen.getByRole('navigation', { name: 'Main' })
    expect(sidebar).toBeInTheDocument()
    expect(within(sidebar).getByText('Investments')).toBeInTheDocument()
    expect(within(sidebar).getAllByText('CashFlow').length).toBeGreaterThan(0)
    expect(within(sidebar).getByText('Admin')).toBeInTheDocument()
  })

  it('keeps the page and what was typed in it when the sign-in expires and comes back', async () => {
    await render(<AppWithRoutes initialEntry="/cashflow/form" />)
    fireEvent.change(screen.getByLabelText('Description'), { target: { value: 'Groceries' } })

    act(() => reportSignInExpired(true))
    expect(screen.getByRole('link', { name: 'Sign in' })).toBeInTheDocument()
    expect(screen.getByLabelText('Description')).toHaveValue('Groceries')

    act(() => reportSignInExpired(false))
    expect(screen.queryByRole('link', { name: 'Sign in' })).not.toBeInTheDocument()
    expect(screen.getByLabelText('Description')).toHaveValue('Groceries')
  })

  it('renders the breadcrumb above the routed content', async () => {
    await render(<AppWithRoutes />)

    expect(screen.getByRole('navigation', { name: 'Breadcrumb' })).toHaveTextContent('InvestmentsActive investments')
  })

  it('switches to the cashflow domain content', async () => {
    await render(<AppWithRoutes />)

    openRailCategory('CashFlow')
    fireEvent.click(screen.getByRole('link', { name: 'Mensais' }))

    expect(screen.getByText('CashFlow domain content')).toBeInTheDocument()
    expect(screen.queryByText('Investments domain content')).not.toBeInTheDocument()
  })

  it('switches back to the investments domain content', async () => {
    await render(<AppWithRoutes initialEntry="/cashflow/mensais" />)

    openRailCategory('Investments')
    fireEvent.click(screen.getByRole('link', { name: 'Active investments' }))

    expect(screen.getByText('Investments domain content')).toBeInTheDocument()
    expect(screen.queryByText('CashFlow domain content')).not.toBeInTheDocument()
  })

  it('active nav link receives active class', async () => {
    await render(<AppWithRoutes initialEntry="/cashflow/mensais" />)

    openRailCategory('CashFlow')
    expect(screen.getByRole('link', { name: 'Mensais' })).toHaveClass('active')
    expect(screen.getByRole('link', { name: 'Accounts' })).not.toHaveClass('active')
  })

  it('persists the active domain to sessionStorage on navigation', async () => {
    await render(<AppWithRoutes />)

    openRailCategory('CashFlow')
    fireEvent.click(screen.getByRole('link', { name: 'Mensais' }))

    expect(sessionStorage.getItem('financial.selectedDomain')).toBe('cashflow')
  })

  it('announces the page the user navigated to and titles the document with it', async () => {
    await render(<AppWithRoutes />)

    openRailCategory('CashFlow')
    fireEvent.click(screen.getByRole('link', { name: 'Mensais' }))

    expect(await screen.findByRole('status')).toHaveTextContent('Mensais')
    await waitFor(() => expect(document.title).toBe('Mensais - CashFlow - Financial'))
  })

  it('renders_the_light_fluent_theme_by_default', async () => {
    await render(<AppWithRoutes />)

    const provider = document.querySelector('.fui-FluentProvider') as HTMLElement
    const providerClasses = Array.from(provider.classList).map((c) => `.${c}`)
    const themeRule = Array.from(document.styleSheets)
      .flatMap((sheet) => Array.from(sheet.cssRules))
      .find(
        (rule) =>
          'selectorText' in rule &&
          providerClasses.includes((rule as CSSStyleRule).selectorText) &&
          (rule as CSSStyleRule).cssText.includes('--colorNeutralBackground1:'),
      ) as CSSStyleRule | undefined

    expect(themeRule).toBeDefined()
    expect(themeRule!.cssText).toContain('--colorNeutralBackground1: #ffffff;')
  })

  it('renders_the_colour_mode_toggle_button_in_the_topbar', async () => {
    await render(<AppWithRoutes />)

    expect(screen.getByRole('button', { name: /switch to dark mode/i })).toBeInTheDocument()
  })

  describe('mobile navigation (below the phone breakpoint)', () => {
    const originalMatchMedia = window.matchMedia

    beforeEach(() => {
      mockMatchMedia(true)
    })

    afterEach(() => {
      window.matchMedia = originalMatchMedia
    })

    it('nav links are not in the DOM until the hamburger toggle opens the drawer', async () => {
      await render(<AppWithRoutes />)

      expect(screen.queryByRole('link', { name: 'Mensais' })).not.toBeInTheDocument()

      fireEvent.click(screen.getByRole('button', { name: 'Open navigation' }))

      expect(screen.getByRole('link', { name: 'Mensais' })).toBeInTheDocument()
    })

    it('clicking a nav link navigates and closes the drawer, returning focus to the toggle', async () => {
      await render(<AppWithRoutes />)

      const toggle = screen.getByRole('button', { name: 'Open navigation' })
      fireEvent.click(toggle)
      fireEvent.click(screen.getByRole('link', { name: 'Mensais' }))

      expect(screen.getByText('CashFlow domain content')).toBeInTheDocument()
      expect(screen.queryByRole('link', { name: 'Mensais' })).not.toBeInTheDocument()
      expect(document.activeElement).toBe(toggle)
    })
  })

  it('shows no label to a person who can save', async () => {
    await render(<AppWithRoutes />)

    expect(screen.queryByText('Read only')).not.toBeInTheDocument()
  })

  describe('as a viewer', () => {
    const pagesOnlyForChanges = NAV_TREE.flatMap((category) => [...category.children, ...(category.groups ?? []).flatMap((group) => group.children)])
      .map((page) => page.route)
      .filter((route) => findNavLocation(route)?.onlyForChanges)
    const AppWithEveryPage = ({ initialEntry }: { initialEntry: string }) => (
      <MemoryRouter initialEntries={[initialEntry]}>
        <Routes>
          <Route path="/" element={<App />}>
            <Route path="*" element={<p>Page content</p>} />
          </Route>
        </Routes>
      </MemoryRouter>
    )

    beforeEach(() => {
      answerAccess(VIEWER)
    })

    it('[AC P79-F03-read-only-screens-04] shows the Read only label beside the page', async () => {
      await render(<AppWithRoutes />)

      expect(screen.getByText('Read only')).toBeInTheDocument()
      expect(screen.getByText('Investments domain content')).toBeInTheDocument()
    })

    it('hides the Admin pages, Assets and insurance, and every setting but Appearance', () => {
      expect(pagesOnlyForChanges).toEqual([
        '/cashflow/assets-and-insurance',
        '/admin/investment/assets',
        '/admin/investment/brokers',
        '/admin/investment/portfolios',
        '/admin/cashflow/accounts',
        '/admin/cashflow/asset-lines',
        '/admin/cashflow/categories',
        '/admin/cashflow/income-sources',
        '/admin/cashflow/investment-accounts',
        '/admin/cashflow/recurring-bills',
        '/settings/reporting-currency',
        '/settings/tithe',
        '/settings/integrations',
      ])
    })

    const otherWaysToWriteAnAddress = [
      '/admin/cashflow/categories/',
      '/Admin/cashflow/categories',
      '/admin/cashflow/c%61tegories',
      '/settings/tithe/',
      '/CashFlow/assets-and-insurance/',
    ]

    it.each([...pagesOnlyForChanges, ...otherWaysToWriteAnAddress])('[AC P79-F03-read-only-screens-05] shows a message instead of %s', async (route) => {
      await render(<AppWithEveryPage initialEntry={route} />)

      expect(screen.getByRole('heading', { name: 'This page is only for changing data.' })).toBeInTheDocument()
      expect(screen.getByText('Your access is read-only.')).toBeInTheDocument()
      expect(screen.getByRole('link', { name: 'Go to the dashboard' })).toHaveAttribute('href', '/investments/dashboard')
      expect(screen.queryByText('Page content')).not.toBeInTheDocument()
    })

    it('says only Read only for a reason it does not know', async () => {
      answerAccess({ ...VIEWER, readOnlyReason: 'aNewReason' })

      await render(<AppWithRoutes />)

      expect(screen.getByText('Read only')).toBeInTheDocument()
    })

    it('[AC P79-CF-cross-feature-03] shows the admin the same screens, and why, while the public address is read-only', async () => {
      answerAccess(ADMIN_ON_READ_ONLY_PUBLIC_ADDRESS)

      await render(<AppWithEveryPage initialEntry="/admin/cashflow/categories" />)

      expect(screen.getByText('Read only: public address')).toBeInTheDocument()
      expect(screen.getByRole('heading', { name: 'This page is only for changing data.' })).toBeInTheDocument()
      expect(screen.getByText('Saving from the public address is turned off.')).toBeInTheDocument()
      expect(within(screen.getByRole('navigation', { name: 'Main' })).queryByRole('button', { name: 'Admin' })).not.toBeInTheDocument()
      expect(screen.queryByText('Page content')).not.toBeInTheDocument()
    })

    it('opens the pages of the menu', async () => {
      await render(<AppWithEveryPage initialEntry="/settings/appearance" />)

      expect(screen.getByText('Page content')).toBeInTheDocument()
    })
  })
})
