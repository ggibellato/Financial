# Web App (Financial.Web)

A separate npm project, outside `Financial.slnx`: the only front end, and the only client of the API in this repository. UI rules are in `docs/rules/ui.md` and [docs/ui](../ui/README.md).

## Structure

A single-page app with `react-router-dom` v7. Under `src/`:

- `pages/` — one per route, loaded lazily.
- `components/` — reusable UI, with `dashboard/` and `grid/`.
- `hooks/` — data fetching and form state.
- `api/` — HTTP client, error type and the generated API types.
- `context/` — `SelectedNodeContext` (selected node of the Investment tree) and `ColourModeContext` (light/dark).
- `navigation/`, `theme/`, `styles/`, `utils/`, and the test helpers `test/` and `test-utils/`.

`App.tsx` is the shell: sidebar, breadcrumb, colour-mode button, save-status banner, payments-due banner and toasts.

TypeScript is `strict`, with `noUnusedLocals`, `noUnusedParameters`, `noFallthroughCasesInSwitch` and `erasableSyntaxOnly`.

## Data

- No state or data-fetching library, only `fetch`. The runtime dependencies are React, `react-router-dom`, `recharts`, `@fluentui/react-components` and `@fluentui/react-icons`.
- `useAsyncResource` is the shared fetch hook (data, loading, error, retry) and `useCrudResource` the shared reducer of the admin lists. Some hooks with more actions, such as `useMensais` and `useTransactions`, have their own reducer *(observed)*.
- `api/financialApiClient.ts` has one typed method per call. Errors become an `ApiError` with the HTTP `status` (0 for a network failure) and, when sent, a `code` and `balance`.
- `api/types.ts` aliases the types generated from the OpenAPI snapshot, plus a few hand-written UI types. `openapiFreshness.test.ts` guards the generated file.
- `API_BASE_URL` is fixed at build time: it has no `VITE_` prefix, so `vite.config.ts` wires it in with `define`. In Docker and production it must be the relative path `/api/v1/financial`, never empty: otherwise API calls get the app's HTML instead of JSON.
- The dev server sends `/api` to `http://localhost:5190`, or to `API_PROXY_TARGET`.

## Pages

Routes are in `navigation/routes.tsx` and the sidebar in `navigation/navTree.ts`: two lists, kept in step by `routes.test.tsx`. `main.tsx` puts them in React Router's data router, which `useLeaveGuard` needs to hold back a navigation. A page that throws is replaced by `PageCrash`, with the menu still there.

| Category | Pages |
|---|---|
| Investments | Dashboard, Active investments, Historic investments, Shares dividend check, Read assets current values, Tax |
| CashFlow | Accounts (with a screen per account), Annual summary, Mensais, Investment snapshots, Assets and insurance |
| Admin | Investment: Assets, Brokers, Portfolios. CashFlow: Accounts, Asset lines, Categories, Income sources, Investment accounts, Recurring bills |
| Settings | Appearance, Reporting currency, Tithe, Integrations |

`/` opens the last-visited area (Accounts or Active investments). Addresses of removed pages (Monthly, Reserva, Controle Mãe, Admin Banks, Credit cards and Reserve buckets) redirect to their replacements.

## Styling and tests

- Fluent UI React v9 ([ADR-004](../ui/decisions/ADR-004-fluent-component-library-adoption.md)), with the light and dark themes in `theme/fluentTheme.ts`. Layout uses `makeStyles` and plain CSS files beside the component, no CSS Modules. `styles/data-table.css` and `styles/charts.css` are global.
- Confirmations use the Fluent dialogs `ConfirmDialog`, `ConfirmDeleteDialog` and `DiscardChangesDialog`, never `window.confirm`.
- Vitest tests sit in `__tests__/` beside the code. Playwright specs are in `tests/e2e/`. See the `testing-guide-Financial` skill.
