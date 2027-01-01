> Part of the `testing-guide-Financial` skill (see `../SKILL.md`).

# E2E Environment

## Before adding an E2E test

E2E is slow, brittle and costly to keep, so the suite stays a small, deliberate set. A new spec (or a
new `test` in an existing spec) must answer all four in the PR description:

1. **Critical?** Does it cover a critical user journey or business-critical flow (money moving
   between accounts, a statement paid, a total the user acts on)?
2. **Unreachable lower?** Does it verify something Unit, Integration or page tests cannot — the SPA
   and the published API agreeing at runtime, routing through the real server, a real browser's
   focus and keyboard behaviour?
3. **Not cheaper lower?** Could the same risk be caught faster and more reliably at a lower layer?
   If yes, write that test instead.
4. **Stable signal?** Will it stay deterministic on seeded data (no live prices, no clock
   dependence, cleans up or uses a unique run id) and fail with a message that points at the cause?

When an E2E run finds a defect, also add the focused lower-level test that would have caught it.

Decided in Phase 3 (2026-09-06): **the CI `web-e2e` job is the E2E environment.** It is the only
place more than one deployed process runs — the published `Financial.Api.dll` (serving the
built SPA from `wwwroot`) and Playwright's Chromium — over real HTTP against real JSON files.

## What is real

| Piece | In the web-e2e job |
|---|---|
| API | `dotnet publish src/Financial.Api/Financial.Api.csproj --configuration Release --output publish`, then `dotnet Financial.Api.dll` with `ASPNETCORE_URLS=http://localhost:8080` |
| SPA | `npm run build` with `.env` = `API_BASE_URL=/api/v1/financial`, copied into `publish/wwwroot/` |
| Data | `src/Tests/Financial.Api.Tests/TestData/data.test.json` → `/tmp/data.smoke-test.json`; `data-cashflow.test.json` → `/tmp/data-cashflow.smoke-test.json`; `Investment__Repository__Provider=LocalJson`, `CashFlow__Repository__Provider=LocalJson` |
| Access | The access check is on. The job writes an access file with a random secret, `admin@example.com` and `viewer@example.com` (`Access__RequirePerson=true`, `Access__FilePath`), and gives Playwright the same secret in `E2E_DOOR_IN_SECRET`. Every request carries the secret `door-in` would add and a proof for the admin, or for the viewer in `viewer.spec.ts` (`tests/e2e/people.ts`). Google is played by a key made for the run: `make-google-key.mjs` writes the private half for Playwright (`E2E_GOOGLE_KEY_FILE`) and the public half into `wwwroot`, where the app reads it (`GoogleSignIn__KeysUrl`) |
| Readiness | `curl -sf http://localhost:8080/api/v1/financial/health` polled up to 30 s |
| Driver | `npm run smoke-test` in `Financial.Web` — `playwright test --grep @smoke` (`@playwright/test`, Chromium headless, `SMOKE_APP_URL=http://localhost:8080`); on failure the job uploads `playwright-report/` and `test-results/` (trace, screenshot, video) |
| Providers | Frankfurter/Yahoo/Google are simply unreachable or unused; nothing is faked — the seeded data avoids live prices and observability is disabled |

Trigger rules live in `.github/scripts/detect-changes.sh`: the job runs when either side of
the HTTP boundary changes (backend, web, `types.ts`, the OpenAPI snapshot) and on every push
to `main`. It `needs: changes` only and runs in parallel with `backend` and `web`.

## Running it locally

Same steps as CI, on a free port, never 8480 (the live install) or 8081 (the user's compose container):

```powershell
netstat -ano | Select-String ":8083"          # must be empty, or pick another port
cd src/Financial.Web; "API_BASE_URL=/api/v1/financial" | Set-Content .env; npm run build; cd ../..
dotnet publish src/Financial.Api/Financial.Api.csproj -c Release -o publish
Copy-Item src/Financial.Web/dist/* publish/wwwroot -Recurse -Force
Copy-Item src/Tests/Financial.Api.Tests/TestData/data.test.json $env:TEMP/data.smoke-test.json
Copy-Item src/Tests/Financial.Api.Tests/TestData/data-cashflow.test.json $env:TEMP/data-cashflow.smoke-test.json
$env:Investment__Repository__Provider='LocalJson'; $env:Investment__DataJsonFile="$env:TEMP/data.smoke-test.json"
$env:CashFlow__Repository__Provider='LocalJson';   $env:CashFlow__DataJsonFile="$env:TEMP/data-cashflow.smoke-test.json"
$env:E2E_DOOR_IN_SECRET=[guid]::NewGuid().ToString('N')
@{ doorInSecret=$env:E2E_DOOR_IN_SECRET; people=@(@{email='admin@example.com';role='admin'}, @{email='viewer@example.com';role='viewer'}) } |
  ConvertTo-Json -Depth 3 | Set-Content $env:TEMP/access.smoke-test.json
$env:Access__RequirePerson='true'; $env:Access__FilePath="$env:TEMP/access.smoke-test.json"
$env:E2E_GOOGLE_KEY_FILE="$env:TEMP/google-key.smoke-test.pem"
node src/Financial.Web/tests/e2e/make-google-key.mjs $env:E2E_GOOGLE_KEY_FILE publish/wwwroot/e2e-google-keys.json
$env:GoogleSignIn__ClientId='e2e.apps.googleusercontent.com'; $env:GoogleSignIn__KeysUrl='http://localhost:8083/e2e-google-keys.json'
$env:ASPNETCORE_URLS='http://localhost:8083'; $env:SMOKE_APP_URL='http://localhost:8083'
Start-Process dotnet -ArgumentList 'Financial.Api.dll' -WorkingDirectory publish
cd src/Financial.Web; npm run smoke-test
```

Do not use `--no-launch-profile` with `dotnet run` for a dev-server variant: it drops
`ASPNETCORE_ENVIRONMENT=Development` and CORS silently breaks. The published build above needs no CORS because the SPA
is same-origin.

Data is seeded by copying the test JSON files and torn down by the OS temp directory / the CI
runner. The add-expense and historic-average specs never clean up: they use a per-run unique description and
the one that seeds expenses skips seeding on a retry. The account-screen journeys (`pay-card-statement`,
`pots-deposit`, `settle`) undo their own change, so a retry or rerun starts from the same seed. **Restart the API on fresh copies before each
local run** — a second run on the same data seeds the Historic Summary Average twice.

## Guard against the live data

`tests/e2e/global-setup.ts` runs before any browser starts and aborts unless:

- `SMOKE_APP_URL` is set (no default; `localhost:5173` used to be one),
- `GET /health` answers within 60 s,
- `E2E_DOOR_IN_SECRET` and `E2E_GOOGLE_KEY_FILE` are set and `GET /access` answers with `admin@example.com` as admin, and
- `GET /categories` contains the inactive `E2E-TEST-DATA` category that only
  `data-cashflow.test.json` has.

The sentinel replaces a "which data file are you on" endpoint on purpose:
`DiagnosticsController` does not serve data-file paths.

## What the suite proves

Nine `@smoke` tests in eight spec files (the PR job runs `npm run smoke-test`; the nightly `e2e-web`
job runs `npm run test:e2e`, every spec) in `src/Financial.Web/tests/e2e/`, each also failing on any console error:

| Spec | Journey |
|---|---|
| `investment-asset` | `/` loads the investment tree; XPI → Default → BCIA11 shows the asset summary |
| `add-expense` | add an expense (`e2e-<runId>`) and see it listed |
| `historic-average` | seed three expenses → Historic Summary Average shows `Mercado` `25.00` (catches frontend/API shape drift that still compiles) |
| `pay-card-statement` | Amex → Statements → pay October 2026 from Barclays → "from Barclays"; then Unmark |
| `pots-deposit` | Reserva → manual deposit with no bank → the Pots total grows by the deposit and its rows list; then delete the deposit |
| `settle` | Mãe → Settle → "Both totals become zero." → "Settled"; then delete the entry |
| `bankless-income-tithe` | a bankless income raises the Tithe tab's income base and tithe (`[AC P61-F03-tithe-tab-and-history-07]`) |
| `viewer` | as a viewer: every page of the menu, every account tab and a holding show no control that saves, send only reads and keep the "Read only" label at desktop and phone width; a direct save gets 403 (`[AC P79-F03-read-only-screens-02..04]`, `[AC P79-CF-cross-feature-02]`). Nightly also: an Admin address shows its message |
| `remembered-month` (nightly only, no `@smoke`) | a month picked on one account is kept on another account, through the side menu and on Investment snapshots, and Add expense then opens on the remembered CashFlow date (`[AC P71-F03-remembered-cashflow-month-01..03]`, `[AC P71-CF-cross-feature-02]`) |

Rules: locate by role, label or visible text; `data-testid` only with a comment saying why; no
CSS classes, XPath, DOM position or fixed waits (`eslint-plugin-playwright` and the F11 hygiene
scan enforce the last). Debug locally with `npx playwright test --headed`, `--ui` or `--debug`.
Still missing: one keyboard-only completion of a critical workflow — the one accessibility check
jsdom cannot make (Fluent's tabster focus is unreliable there), so it passes question 2 above.

## Not the E2E environment

- `ApiEndpointTests` / `WebApplicationFactory<Program>` — one process, Integration.
- `docker compose -f infra/test/docker-compose.yml up` — the deployment shape, and a fine manual check after a merge, but CI
  does not run tests against it; the web-e2e job's published-process layout is equivalent.
