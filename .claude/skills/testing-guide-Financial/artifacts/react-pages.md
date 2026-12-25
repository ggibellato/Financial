> Part of the `testing-guide-Financial` skill (see `../SKILL.md`).

# React Pages (`src/Financial.Web/src/pages/*Page.tsx`, `src/App.tsx`, `src/navigation/routes.tsx`)

A page composes real hooks, real components and the real `apiClient` module surface; the only
thing replaced is the API itself. This is the SPA's Integration layer and where Web features'
AC-tracing tests draw their setup from.

## What to test

- **Full state matrix** (`docs/rules/ui.md`, `docs/ui/review-checklist.md`): initial render,
  loading (`shows a loading state before data arrives`), empty, error with retry
  (`getCategoriesMock.mockRejectedValue(new Error('Network down'))` → `role="alert"` + "Try again"
  re-fetches), saving (submit disabled), success (list updated), disabled actions, unsaved
  changes (`closes an open create form when switching tabs away and back`).
- **Workflow semantics**: default tab, tab order, month/year scope re-fetching every grid
  (`re-scopes all 4 Summary grids when the month/year value changes`), no refetch on tab switch,
  a mutation on one tab reflected on another (`marking a statement paid from the Credit Card tab updates the Summary tab too`),
  confirmation before destructive actions (`does not unmark a paid statement when the user cancels the confirmation`).
- **Backend errors**: `ApiError` 409 (overdraft/duplicate) → message shown, form kept;
  404 → error state; 5xx → banner.
- **Routing/shell** (`App.test.tsx`, `RootRedirect.test.tsx`, `AppearancePage.test.tsx`):
  sidebar landmark, breadcrumb text, redirect for unknown paths, colour mode persisted in
  `localStorage`.
- **Accessibility at page level**: every action reachable by role/name; dialog focus return
  where the page owns the dialog.
- Negative criteria from the PRD (e.g. "if the endpoint fails the banner renders nothing") get
  their own tagged test (`../references/feature-traceability.md`).

## Layer assignment

- **Integration (frontend)**: real page + hooks + components + router (`MemoryRouter` with
  `initialEntries`) + context providers; `vi.mock('../../api/financialApiClient')` is the
  single fake — the backend is a separate deployable (`../references/mock-health-rules.md`).
  `sessionStorage`/`localStorage` are real jsdom storage, cleared in `afterEach`.
- **Unit**: not for pages — their logic lives in hooks/components.
- **E2E**: only for the few journeys that pass the four questions in
  `../references/e2e-environment.md`; today: app load and asset summary, add expense, Historic
  Summary Average, pay card statement, pots deposit, settle, bankless income and tithe. Failure
  states stay in page tests; never fake the API with `page.route` in a spec.

## Setup pattern

From `src/Financial.Web/src/pages/__tests__/MensaisPage.test.tsx`:

```tsx
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import MensaisPage from '../MensaisPage'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { CategoryDto, RecurringBillDto } from '../../api/types'

const {
  getMensaisBillsMock,
  createMensaisBillMock,
  updateMensaisBillStatusMock,
  getAccountsMock,
  getCategoriesMock,
} = vi.hoisted(() => ({
  getMensaisBillsMock: vi.fn<FinancialApiClient['getMensaisBills']>(),
  createMensaisBillMock: vi.fn<FinancialApiClient['createMensaisBill']>(),
  updateMensaisBillStatusMock: vi.fn<FinancialApiClient['updateMensaisBillStatus']>(),
  getAccountsMock: vi.fn<FinancialApiClient['getAccounts']>(),
  getCategoriesMock: vi.fn<FinancialApiClient['getCategories']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: {
    getMensaisBills: getMensaisBillsMock,
    createMensaisBill: createMensaisBillMock,
    updateMensaisBillStatus: updateMensaisBillStatusMock,
    getAccounts: getAccountsMock,
    getCategories: getCategoriesMock,
  } as Partial<FinancialApiClient>,
}))
```

(Trimmed from the real file, which mocks nine client methods.) Then per test:
`getMensaisBillsMock.mockResolvedValue(BILLS)`, `render(<MensaisPage />)` (through
`renderWithFluent` when Fluent components are on the page), `await screen.findByRole(...)`,
interact with `fireEvent`/`userEvent`, assert with `within(row)`. For routed pages wrap in
`<MemoryRouter initialEntries={['/cashflow/mensais']}>` as `App.test.tsx` does.

A page test asserts the *composition* — the right component for the right state, data flowing
from hook to grid, a mutation on one tab reflected on another. It does not re-assert a
component's or hook's own rule that their Unit tests already prove (`../SKILL.md` §2,
"Test value is a review requirement").

## When to skip

- `AdminEntityPlaceholderPage` beyond one render test.
- Duplicating every component-level state assertion at page level — the page test asserts the
  composition (the right component shows for the right state), the component test asserts its
  internals.
- `lazyPages.tsx` — `React.lazy` wiring; `routes.test.tsx` covers agreement.

## Examples from project

- `src/Financial.Web/src/pages/__tests__/AccountScreenPage.*.test.tsx` — page tests; the richest state/tab matrix in the suite (account tabs, statements, pots), split by workflow so the files run in parallel. Their shared mocks, fixtures and helpers are in `src/test/accountScreenPageHarness.tsx`: import it first in the file (its `vi.mock` must register before `AccountScreenPage` loads) and call `beforeEach(resetAccountScreenMocks)`.
- `src/Financial.Web/src/pages/__tests__/MensaisPage.test.tsx` — Integration; CRUD + status actions + UK expense prompt (P41).
- `src/Financial.Web/src/pages/__tests__/CategoriesPage.test.tsx` — Integration; error state with retry on load failure.
- `src/Financial.Web/src/__tests__/App.test.tsx` — Integration; shell, sidebar landmark, breadcrumb, storage cleanup.
- `src/Financial.Web/src/pages/__tests__/RootRedirect.test.tsx` — Integration; default route.
