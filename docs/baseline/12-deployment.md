# Build & Deployment

See legend in [README.md](README.md).

## CI (`.github/workflows/build.yml`)

**CONFIRMED — a pull request runs only the jobs its changes can affect; a push to `main` runs all of them.** Rules and details are in `docs/ci-affected-pipeline.md`.

| Job | Runs on | Does |
|---|---|---|
| `changes` | Ubuntu | Decides which jobs are needed; on pull requests also scans the added lines for test-hygiene violations |
| `ci-scripts` | Ubuntu | Self-tests of the CI scripts, on every run |
| `backend` | Windows | Release build, all .NET tests except `E2E` and `Live`, coverage gate |
| `web-tests` | Ubuntu | Vitest with coverage in three shards; lint in the first |
| `web` | Ubuntu | Merges the shards' coverage, coverage gate, `npm run build` (`tsc -b && vite build`) |
| `web-e2e` | Ubuntu | Publishes the API with the built SPA, starts it on copies of the seeded test data, waits for `/api/v1/financial/health`, runs the Playwright `@smoke` specs |
| `coverage-comment` | Ubuntu | One coverage comment on the pull request |
| `baseline-reminder` | Ubuntu | After a merge, a comment when coverage has risen above the baseline |
| `ci-status` | Ubuntu | The single required check: passes when every job succeeded or was skipped |

Other workflows:

- `nightly.yml` — mutation testing, all Playwright specs, the live verifications and an acceptance-criteria report. It opens or updates an issue when a blocking job fails.
- `security.yml` — CodeQL, NuGet and npm audits, Gitleaks and Trivy, on pull requests, on pushes to `main` and weekly. See `README.md` §Security scanning.
- `semantic-pr.yml` — Conventional Commit PR titles (`feat|fix|docs|chore|refactor|test|perf|ci|build`).

## Docker

**CONFIRMED.** `Dockerfile` + `docker-compose.yml` build a single image: the React SPA and the API are built together, and the API serves both from one port (8080) in production — `MapFallbackToFile("index.html")` handles the SPA fallback route. `./data` is volume-mounted for the JSON files. The container runs as a non-root user, and the base images are pinned to exact versions.

```
docker build -t financial .
docker run -p 8080:8080 -v ./data:/app/data \
  -e Investment__DataJsonFile=/app/data/data-investment.json \
  -e Investment__Repository__Provider=LocalJson \
  -e CashFlow__DataJsonFile=/app/data/data-cashflow.json \
  -e CashFlow__Repository__Provider=LocalJson \
  -e FxRates__DataJsonFile=/app/data/data-fx-rates.json \
  -e FxRates__Repository__Provider=LocalJson \
  financial
```

Recommended path: `docker compose up --build` (wires the above automatically). It publishes the app on `http://localhost:8081`, this machine only, so it can run beside the deployed install on 8080. It runs in the Development environment, reads and writes the user's `./data` files, and has the calendar integration switched off.

## Local (non-Docker) run

```
dotnet run --project Financial.Api        # http://localhost:5190
cd Financial.Web && npm run dev            # http://localhost:5173, proxies /api to 5190
```

Dev config reads `data/data-investment.json`, `data/dev/data-cashflow.json` and `data/data-fx-rates.json` from the repo root, and CORS allows the Vite dev server ports. Do not run against ports that overlap the live install (8080) or the compose test container (8081) — check `netstat` before smoke-testing locally.

## Local deploy tooling (`scripts/deploy.ps1`) — manual, not part of CI/CD

**CONFIRMED.** Publishes the current local state of `Financial.Api` and the React SPA (framework-dependent — build machine must match run machine) into a git-ignored `deploy/` folder:

- Publishes the API and builds the SPA into `deploy/Financial.Web.new`, while the deployed version keeps running.
- Deploys `appsettings.Production.json` (excluded from `dotnet publish` output by default) and stamps in the machine-local Google Drive credentials path, calendar settings and log folder.
- Stops any running instance launched from `deploy/`, then swaps the new version into `deploy/Financial.Web`.
- Copies launcher scripts from `scripts/deploy-templates/`.
- Writes `deploy/deploy-info.txt` with the deployed branch/commit.

The deployed app runs against `GoogleDriveJson` storage, fixed via the checked-in `appsettings.Production.json`. First run creates `scripts/deploy.local.json` from the tracked `.example.json` (git-ignored except the example) — must be edited to set `GoogleDriveCredentialsPath` before starting. `LogDirectory` in the same file moves the log files out of the release folder, where every deploy would delete them. Start it with `deploy/start-web.ps1`, which also turns on sending traces, metrics and logs to the stack described in `observability/README.md`.

## Import tooling — not part of the runtime

**CONFIRMED.** Separate programs under `Tools/`, not deployed:

- `CashFlowSpreadsheetImport` — reads `Despesas.xlsx` and writes a CashFlow data file. Its `migrate` command upgrades an older CashFlow data file to the version the API needs.
- `ImportGoogleSpreadSheets` — legacy WPF desktop utility for a one-time Investment import from Google Sheets. Windows only, and it needs its window. The import logic is in the library `InvestmentSpreadsheetImport`.
- `InvestmentBalanceHoldingMigration` — converts holdings recorded with invented units into holdings tracked by balance. A dry run unless `--write` is given.
- `InvestmentDataQualityReport` — prints the data-quality report of an Investment data file. It writes nothing.

The first and third back up an existing output file and refuse the repo's live data file. Work on a copy in every case (see [07-data-persistence.md](07-data-persistence.md)).
