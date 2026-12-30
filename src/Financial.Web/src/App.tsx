import { Suspense, useEffect, useRef, useState, type ReactNode } from 'react'
import { Outlet, useLocation } from 'react-router-dom'
import { Button, FluentProvider, Toaster, makeStyles } from '@fluentui/react-components'
import { setStoredDomain } from './utils/domainStorage'
import Sidebar from './components/Sidebar'
import Breadcrumb from './components/Breadcrumb'
import LoadingState from './components/LoadingState'
import SignInExpiredBar from './components/SignInExpiredBar'
import SyncStatusBanner from './components/SyncStatusBanner'
import PaymentDueBanner from './components/PaymentDueBanner'
import RouteAnnouncer from './components/RouteAnnouncer'
import ColourModeToggleButton from './components/ColourModeToggleButton'
import ReadOnlyLabel from './components/ReadOnlyLabel'
import ChangesOnlyPage from './components/ChangesOnlyPage'
import { AccessProvider, useCanSave, useIsPublicReadOnly } from './context/AccessContext'
import { ColourModeProvider, useColourMode } from './context/ColourModeContext'
import { APP_TOASTER_ID } from './hooks/useSuccessToast'
import { findNavLocation } from './navigation/navTree'
import { financialDarkTheme, financialLightTheme } from './theme/fluentTheme'
import './App.css'

function HamburgerIcon() {
  return (
    <svg
      xmlns="http://www.w3.org/2000/svg"
      width="20"
      height="20"
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth="2"
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
    >
      <line x1="3" y1="6" x2="21" y2="6" />
      <line x1="3" y1="12" x2="21" y2="12" />
      <line x1="3" y1="18" x2="21" y2="18" />
    </svg>
  )
}

const useAppShellStyles = makeStyles({
  mobileNavToggle: {
    display: 'none',
    '@media (max-width: 599px)': {
      display: 'inline-flex',
    },
  },
})

function AppShell() {
  const styles = useAppShellStyles()
  const location = useLocation()
  const canSave = useCanSave()
  const isPublicReadOnly = useIsPublicReadOnly()
  const isPageHidden = !canSave && !!findNavLocation(location.pathname)?.onlyForChanges
  const [mobileNavOpen, setMobileNavOpen] = useState(false)
  const mobileNavToggleRef = useRef<HTMLButtonElement>(null)
  const wasMobileNavOpenRef = useRef(false)

  useEffect(() => {
    if (location.pathname.startsWith('/investments')) {
      setStoredDomain('investments')
    } else if (location.pathname.startsWith('/cashflow')) {
      setStoredDomain('cashflow')
    }
  }, [location.pathname])

  // https://react.dev/learn/you-might-not-need-an-effect#adjusting-some-state-when-a-prop-changes
  const [previousPathname, setPreviousPathname] = useState(location.pathname)
  if (previousPathname !== location.pathname) {
    setPreviousPathname(location.pathname)
    if (mobileNavOpen) setMobileNavOpen(false)
  }

  // Navigating unmounts the just-clicked NavLink in the same pass, dropping focus to <body>.
  useEffect(() => {
    if (wasMobileNavOpenRef.current && !mobileNavOpen) {
      mobileNavToggleRef.current?.focus()
    }
    wasMobileNavOpenRef.current = mobileNavOpen
  }, [mobileNavOpen])

  return (
    <>
      <RouteAnnouncer />
      <PaymentDueBanner />
      <Toaster toasterId={APP_TOASTER_ID} position="top" pauseOnHover pauseOnWindowBlur />
      <div className="app">
        <Sidebar mobileOpen={mobileNavOpen} onMobileOpenChange={setMobileNavOpen} />
        <main className="app__content">
          <SignInExpiredBar />
          <SyncStatusBanner />
          <div className={isPublicReadOnly ? 'app__topbar app__topbar--two-lines-on-phone' : 'app__topbar'}>
            <Button
              ref={mobileNavToggleRef}
              className={styles.mobileNavToggle}
              appearance="subtle"
              icon={<HamburgerIcon />}
              aria-label="Open navigation"
              onClick={() => setMobileNavOpen(true)}
            />
            <Breadcrumb />
            <div className="app__topbar-end">
              {!canSave && <ReadOnlyLabel />}
              <ColourModeToggleButton />
            </div>
          </div>
          <Suspense fallback={<LoadingState />}>
            {isPageHidden ? <ChangesOnlyPage /> : <Outlet />}
          </Suspense>
        </main>
      </div>
    </>
  )
}

function ThemeProvider({ children }: { children: ReactNode }) {
  const { colourMode } = useColourMode()
  return <FluentProvider theme={colourMode === 'dark' ? financialDarkTheme : financialLightTheme}>{children}</FluentProvider>
}

function App() {
  return (
    <ColourModeProvider>
      <ThemeProvider>
        <AccessProvider>
          <AppShell />
        </AccessProvider>
      </ThemeProvider>
    </ColourModeProvider>
  )
}

export default App
