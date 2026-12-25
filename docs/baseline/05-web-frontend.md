# Web Frontend (Financial.Web)

See legend in [README.md](README.md). Financial.Web is a separate npm project, not part of `Financial.slnx`. It is the only front end and the only client of `Financial.Api` in this repository.

## Overall structure

**CONFIRMED** — SPA with client-side routing via `react-router-dom` v7 (`BrowserRouter` in `main.tsx`). Under `src/`:

- `pages/` — route-level containers, loaded lazily.
- `components/` — reusable UI, with `components/dashboard/` and `components/grid/` for the dashboard panels and shared grid parts.
- `hooks/` — data fetching and form state.
- `api/` — HTTP client, error type, type aliases and the generated OpenAPI types.
- `context/` — two React contexts: `SelectedNodeContext` (selected node of the Investment tree, and its scope) and `ColourModeContext` (light/dark).
- `navigation/`, `theme/`, `styles/`, `utils/`, and the test helpers `test/` and `test-utils/`.

`App.tsx` is the shell: sidebar, breadcrumb, colour-mode button, save-status banner, payments-due banner and toasts.

**OBSERVED** — pages call one or more hooks and compose components. Derived values are computed partly in hooks, partly in `utils/` and partly in the components.

## TypeScript

**CONFIRMED** — `strict: true` in both `tsconfig.app.json` and `tsconfig.node.json`, plus `noUnusedLocals`, `noUnusedParameters`, `noFallthroughCasesInSwitch` and `erasableSyntaxOnly`.

**CONFIRMED** — API types are generated. `npm run generate-api-types` writes `src/api/generated/openapi.ts` from the OpenAPI snapshot in `Tests/Financial.Api.Tests/Contract/`. `api/types.ts` aliases those types and adds a few hand-written UI types. `openapiFreshness.test.ts` guards the generated file. See [06-api.md](06-api.md).

## State / data fetching

**CONFIRMED — no external state or data-fetching library.** The runtime dependencies are React, `react-router-dom`, `recharts` (charts), `@fluentui/react-components` and `@fluentui/react-icons`. HTTP uses `fetch` directly.

**OBSERVED** — `useAsyncResource` is the shared fetch primitive (data, loading, error, retry) and most data hooks use it. `useCrudResource` is the shared reducer for the admin lists. Some hooks with extra actions, such as `useMensais` and `useTransactions`, have their own `useReducer`.

Confirmations use Fluent dialogs (`ConfirmDialog`, `ConfirmDeleteDialog`, `DiscardChangesDialog`). `window.confirm` is not used.

## API client

**CONFIRMED** — `api/financialApiClient.ts` is a hand-written factory (`createFinancialApiClient`) with one typed method per call. The base URL comes from `API_BASE_URL`, which has no `VITE_` prefix and is wired into `vite.config.ts` through `define`, so it is fixed at build time. It must be a relative path in Docker/production (`/api/v1/financial`), never empty: otherwise the SPA fallback route returns HTML instead of JSON. The dev server proxies `/api` to `http://localhost:5190`, or to `API_PROXY_TARGET` when set.

Errors become a typed `ApiError` with the HTTP `status` (0 for a network failure) and, when the API sends them, a problem `code` and `balance`. The UI uses the code to recognise a pot overdraft, a duplicate name and an unavailable price source.

## Routing

**CONFIRMED** — page routes are declared in `navigation/routes.tsx` and the sidebar in `navigation/navTree.ts`. They are two lists, and `navigation/__tests__/routes.test.tsx` checks that they agree.

The sidebar has four categories:

| Category | Pages |
|---|---|
| Investments | Dashboard, Active investments, Historic investments, Shares dividend check, Read assets current values, Tax |
| CashFlow | Accounts (with an account screen per account), Annual summary, Mensais, Investment snapshots |
| Admin | Investment: Assets, Brokers, Portfolios. CashFlow: Accounts, Categories, Income sources, Investment accounts, Recurring bills |
| Settings | Appearance, Reporting currency, Tithe, Integrations |

`RootRedirect` sends `/` to the last-visited area (Accounts or Active investments). The addresses of removed pages (Monthly, Reserva, Controle Mãe, and Admin Banks, Credit cards and Reserve buckets) redirect to their replacements.

## Styling

**CONFIRMED** — Fluent UI React v9 is the component library (`docs/ui/decisions/ADR-004-fluent-component-library-adoption.md`), with the app's light and dark themes in `theme/fluentTheme.ts`. Layout uses Fluent's `makeStyles` and plain CSS files beside components and pages (no CSS Modules, no other framework). `styles/data-table.css` and `styles/charts.css` are global. UI rules are in `docs/rules/ui.md` and `docs/ui/`.

## Testing

**CONFIRMED** — Vitest + jsdom + `@testing-library/react`, with queries by role and text. Tests sit in a `__tests__/` folder beside the code they cover; `src/acceptance/` holds one cross-component acceptance test. `setupTests.ts` registers the matchers, cleans up after each test, pins the time zone to Europe/London and works around a Fluent UI import problem in Vitest.

Playwright specs live in `tests/e2e/` and run against a published app on test data. The ones tagged `@smoke` run on pull requests, all of them run nightly. See [11-testing.md](11-testing.md) and [12-deployment.md](12-deployment.md).

## Known inconsistencies (descriptive, not a to-do list)

- Two lists of pages (routes and sidebar), kept in step by a test.
- Some hooks keep their own reducer instead of building on `useAsyncResource`.
