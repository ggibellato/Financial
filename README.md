# Financial

Personal financial management tool for consolidating investment transactions across brokers in Brazil and the United Kingdom.

## Prerequisites

- .NET 10.0 SDK
- Node.js 26+

## Data file

The Investment and CashFlow domains each load their data from their own JSON file, and a third file permanently caches resolved FX rates so they never need re-fetching from Frankfurter after the first lookup. All three example files are tracked under `data/` — copy them locally before first run (the real data files themselves are git-ignored):

- Investment: copy `data/data-investment.example.json` to `data/data-investment.json`.
- CashFlow: copy `data/data-cashflow.example.json` to `data/data-cashflow.json`. It holds one account per template — "Current account" (Bank), "Credit card", "Savings" (Pots, with the "Savings" category its deposits use), "Easy access saver" (Savings) and "Mãe" (Settlement) — so every account screen can be tried; rename, deactivate or add accounts from Admin → Accounts. A Development run (`dotnet run --project Financial.Api`) reads and writes `data/dev/data-cashflow.json` instead, so local runs and smoke tests never change `data/data-cashflow.json`, the copy of the live file that parity reads. Create it by copying `data/data-cashflow.json` (or the example) to `data/dev/data-cashflow.json`.
- FX rates: copy `data/data-fx-rates.example.json` to `data/data-fx-rates.json`. This one is optional — a missing file just starts with an empty rate cache.

Configure the paths via environment variable or `appsettings.json`. Each domain's storage settings live under their own JSON element — `Investment`, `CashFlow`, and `FxRates` — never at the config root:

- Investment: `Investment:DataJsonFile` (env: `Investment__DataJsonFile`). Defaults to `data-investment.json` in the application directory if unset.
- CashFlow: `CashFlow:DataJsonFile` (env: `CashFlow__DataJsonFile`). Defaults to `data-cashflow.json` in the application directory if unset.
- FX rates: `FxRates:DataJsonFile` (env: `FxRates__DataJsonFile`). Defaults to `data-fx-rates.json` in the application directory if unset.

Each domain has its own distinct default filename, so leaving either one unset no longer risks the two domains sharing a file.

### Storage providers

The Investment, CashFlow, and FxRates domains each select their storage backend independently, under their own config element.

**Investment** — via `Investment:Repository:Provider` (env: `Investment__Repository__Provider`):

- **`LocalJson`** (default) — reads/writes the file set by `Investment:DataJsonFile`.
- **`GoogleDrive`** — reads/writes a JSON file stored in Google Drive. Requires `Investment:GoogleDrive:CredentialsPath` (path to the service-account credentials JSON) and `Investment:GoogleDrive:FilePath` (the Drive file ID or path).

**CashFlow** — via `CashFlow:Repository:Provider` (env: `CashFlow__Repository__Provider`):

- **`LocalJson`** (default) — reads/writes the file set by `CashFlow:DataJsonFile`.
- **`GoogleDrive`** — requires `CashFlow:GoogleDrive:CredentialsPath` and `CashFlow:GoogleDrive:FilePath`.

**FX rates** — via `FxRates:Repository:Provider` (env: `FxRates__Repository__Provider`):

- **`LocalJson`** (default) — reads/writes the file set by `FxRates:DataJsonFile`.
- **`GoogleDrive`** — requires `FxRates:GoogleDrive:CredentialsPath` and `FxRates:GoogleDrive:FilePath`.

A Drive `FilePath` ending in `.gz` is stored gzipped: the app unzips it on load and uploads it gzipped on every save, about a tenth of the plain JSON's size. Any other name is stored as plain JSON. `appsettings.Production.json` names all three files `.json.gz`. Local files (`LocalJson`) are always plain JSON. Every save to Drive is one simple upload (`uploadType=media`) that replaces the whole file.

To open or edit a Drive copy by hand, unzip the download and zip it again before uploading:

```powershell
./scripts/gzip-data-file.ps1 -Path <download>.json.gz -Expand   # writes <download>.json
./scripts/gzip-data-file.ps1 -Path <edited>.json                # writes <edited>.json.gz
```

The script never overwrites: it stops if the target file already exists.

### Calendar integration (optional)

CashFlow can optionally connect a calendar so credit-card due dates sync to a dedicated
"Financial - Credit Card Due Dates" calendar. The app defines a standard `ICalendarProvider`
contract in `Financial.CashFlow.Application`; Google Calendar is wired in as the first (and
currently only) implementation, in `Financial.CashFlow.Infrastructure`. This needs an OAuth 2.0
**Web application** client (not a service account) from
[Google Cloud Console](https://console.cloud.google.com/apis/credentials), with the Calendar API
enabled and an authorized redirect URI matching `CashFlow:GoogleCalendar:RedirectUri` below.
Leaving these unset keeps the integration disabled - the rest of the app is unaffected - and
attempting to connect returns an error rather than crashing the app.

- `CashFlow:GoogleCalendar:ClientId` / `ClientSecret` — the OAuth client's id and secret.
- `CashFlow:GoogleCalendar:RedirectUri` — must exactly match `{API_BASE_URL}/api/v1/financial/integrations/calendar/callback` as registered in Google Cloud Console (e.g. `http://localhost:5190/api/v1/financial/integrations/calendar/callback` for local dev). The route is provider-agnostic even though Google is the only connected provider.
- `CashFlow:GoogleCalendar:CredentialsPath` — local file storing the connection's tokens, separate from `data-cashflow.json` and from the `GoogleDrive` credentials above. Defaults to `data/google-calendar-credentials.json` if unset (git-ignored, like every other local credentials file).

Once connected, setting or clearing a statement's due date on the card's Statements tab
automatically syncs one persistent 10:00-11:00 local-time event per active card, on the latest due date
it has (with 1-day and 1-hour-before reminders), in the background - it never blocks or fails the save itself. `POST .../integrations/calendar/credit-cards/{id}/resync` and
`POST .../integrations/calendar/resync-all` manually retry a failed sync; `GET
.../integrations/calendar/credit-cards/sync-status` reports each card's current sync state.

Connect, disconnect, and monitor per-card sync status from **Settings > Integrations** -
(`/settings/integrations`) in `Financial.Web`.

### Application configuration

Personalise the following sections in `appsettings.json` (or via environment variable overrides) before first use:

- **`Watchlist:Items`** — grouped list of tickers shown in the Dividend Check page combobox.
- **`Dividends:DefaultExchange`** — exchange used when fetching dividend data (defaults to `BVMF`).
- **`Investment:PriceQuotes:CacheDuration`** — how long a successfully fetched live quote is reused, in memory, for the same ticker/exchange (or bond name, or crypto currency) before the provider is asked again (`hh:mm:ss`, defaults to `00:05:00`; `00:00:00` disables the cache). Failed lookups are never cached. Applies to every live lookup, including the asset page's Refresh button and the Fetch current prices screen, so a Refresh within this window returns the cached quote.
- **`Investment:PriceQuotes:ProviderFailureCooldown`** — after a price provider fails for a ticker, how long its fallback provider is tried first for that ticker (`hh:mm:ss`, defaults to `00:30:00`). For example, a ticker Google Finance doesn't track goes straight to Yahoo, and a blocked Status Invest is skipped for bonds. The cooled-down provider is still tried if the other one fails, and is tried first again once the cooldown ends.
- **`Investment:PriceQuotes:Cvm:CacheDirectory`** — where the CVM daily fund reports (`inf_diario_fi_YYYYMM.zip`, about 10 MB a month) are cached for pricing Brazilian funds that have a CNPJ (defaults to `data/cvm-cache`, resolved against the app folder, so Docker keeps it in the mounted `data/` volume; Development uses the repo-root `data/cvm-cache`). The folder is safe to delete: files are downloaded again when needed.
- **`Investment:PriceQuotes:Cvm:DownloadTimeout`** — how long one month file may take to download (`hh:mm:ss`, defaults to `00:01:00`).
- **`Investment:PriceQuotes:Cvm:RevalidateAfter`** — how old a cached month file can get before it is re-checked with CVM in the background; the cached copy keeps answering meanwhile (`hh:mm:ss`, defaults to `12:00:00`). A failed download is not retried for `ProviderFailureCooldown`.
- **`Investment:PriceQuotes:Cvm:KeepMonths`** — how many months of CVM files the cache keeps, counting the current month (a whole number, 2 or more, defaults to `3`). Each time a month file is downloaded, older month files are deleted, except those read in the last day (a quota recalculation reads older months several times); a file fetched for an older date stays until a download a day after its last use.
- **`Cors:AllowedOrigins`** — array of allowed origins for the API's CORS policy (`Financial.Api/Program.cs`). Not present in the base `appsettings.json` (only `AllowedHosts`, an unrelated ASP.NET Core key) or in `appsettings.Production.json` — it's set in `appsettings.Development.json` to the Web dev server's URLs. If unset, all cross-origin requests are blocked. You only need to touch this if running the API and Web dev servers separately instead of via Docker (where both are served from the same origin, so CORS doesn't apply).

## Run

### API (Financial.Api)

```bash
dotnet run --project Financial.Api
```

Listens on `http://localhost:5190`.

**Diagnostics.** `GET /api/v1/financial/health` reports liveness plus, for each bounded context, the
storage provider, sync state, last error and last successful save. It answers `200` whenever the
process is serving - a storage fault shows in the body, not the status code, so a probe does not
restart the container over an outage a restart cannot fix.

There is deliberately **no endpoint that returns repository paths**. One existed, gated on
`ASPNETCORE_ENVIRONMENT` - a guard one environment variable away from being off, and
`docker-compose.yml` runs `Development`, so anyone starting the app that way published their
data-file path on a port with no authentication in front of it. Where an install stores its data is
answerable from its own compose file and environment; the API does not need to answer it.

### Web (Financial.Web)

```bash
cd Financial.Web
npm install
npm run dev
```

Listens on `http://localhost:5173`. Copy `Financial.Web/.env.example` to `Financial.Web/.env` and set `API_BASE_URL` to point at the API.

## Docker

The API and web frontend are packaged into a single image. The .NET server serves both the REST API and the React SPA from the same port.

### Build the image

```bash
docker build -t financial .
```

### Run the container

```bash
docker run -p 8080:8080 \
  -v ./data:/app/data \
  -e Investment__DataJsonFile=/app/data/data-investment.json \
  -e Investment__Repository__Provider=LocalJson \
  -e CashFlow__DataJsonFile=/app/data/data-cashflow.json \
  -e CashFlow__Repository__Provider=LocalJson \
  -e FxRates__DataJsonFile=/app/data/data-fx-rates.json \
  -e FxRates__Repository__Provider=LocalJson \
  financial
```

Open `http://localhost:8080` in your browser.

The container runs as the base image's non-root `app` user (UID 1654). On Docker Desktop the mounted `./data` is writable as is; on a Linux host, give UID 1654 write access to it (`sudo chown -R 1654 data`).

### Build caching

Rebuilds reuse as much as possible:

- The base images in the `Dockerfile` are pinned to exact patch tags, so they download once and are not pulled again when a new patch is published. Dependabot proposes each bump. CI reads its Node version from `Financial.Web/.nvmrc`: change it together with the Dockerfile's `node` tag.
- `package*.json` and the `.csproj` files are copied before the source, so a code-only change skips `npm ci` and `dotnet restore` entirely.
- NuGet and npm packages live in BuildKit cache mounts, so a dependency change downloads only the new packages.
- `.dockerignore` keeps `data/`, `docs/`, `Tests/` and the other non-image folders out of the build context.

Docker evicts build cache above its `builder.gc.defaultKeepStorage` limit (20 GB by default in Docker Desktop), oldest first, which can force the base images to download again. `docker system df` shows the build-cache size; `docker builder prune` clears stale entries, or raise the limit in Docker Desktop's Docker Engine settings.

### Run with Docker Compose (recommended)

```bash
docker compose up --build
```

Open `http://localhost:8081`. The container is for testing the current branch beside the deployed install, which keeps port 8080. It can only be opened from this machine. Always pass `--build` after a code change or a branch switch, otherwise it runs the previous image. The browser keeps the colour mode per port, so setting one app to light and the other to dark tells them apart.

This mounts `./data` into the container and wires the environment variables (including the CashFlow ones above) automatically. The calendar integration is switched off here: the compose file blanks the Google Calendar client id, secret and redirect URI (overriding any in `.env`), so a container running on local test data can never connect and write test values into your real calendar. Use `scripts/deploy.ps1` for a calendar-connected install. Subsequent starts without code changes:

```bash
docker compose up
```

Stop and remove containers:

```bash
docker compose down
```

## Observability

Distributed tracing (OpenTelemetry) is built in and **off by default** — a plain `dotnet run` needs no observability backend and exports nothing. `docker-compose.yml` turns it on for the test container, which sends its traces to `http://host.docker.internal:4317` and works normally when nothing listens there. The deployed install turns it on too: `deploy/start-web.ps1` launches the app with `Observability__Enabled=true`, so traces go to the default `http://localhost:4317`, where the [observability stack](#observability-stack-of-the-deployed-install) listens. When enabled, every API request produces a correlated trace spanning controller → Application service → JSON storage save. Request metrics are derived from the traces by the OpenTelemetry Collector. With `Observability:ExportMetrics` on, as in the deployed install and the test container, the app also sends its own metrics: the memory and CPU figures built into .NET, and the age of the oldest change not saved yet. With `Observability:ExportLogs` on, as in the same two, it also sends its log lines, each with the trace ID of the request that wrote it. The log files are written either way, one per day, in the folder set by `LogFiles:Directory` (default `logs`, beside the app), and the last 14 are kept. Service and storage span attributes are restricted to an allow-list (bounded context, entity type, entity GUID, operation name/result, error type) — never financial values, account names, or exception messages. The HTTP request span also records the JSON request body (amounts and descriptions included) with credentials masked: credential and account/card-number fields by name, and JWTs, `Bearer`/`Basic` values, long opaque tokens and card numbers by shape. Bodies larger than the limit and invalid JSON are left out entirely. Only the `Content-Type`, `Accept` and `User-Agent` headers are recorded, never `Authorization` or cookies.

Configuration (`appsettings.json` or `Observability__*` environment variables):

| Key | Default | Meaning |
|---|---|---|
| `Observability:Enabled` | `false` | Master switch; when off, a no-op tracer is used |
| `Observability:Backend` | `Jaeger` | `Jaeger` or `Langfuse`; anything else fails startup |
| `Observability:Endpoint` | `http://localhost:4317` | OTLP endpoint (gRPC for Jaeger; HTTP path for Langfuse) |
| `Observability:ExportMetrics` | `false` | Also sends metrics, every 15 seconds. The endpoint must be an OpenTelemetry Collector: Jaeger accepts only traces, and with `Backend=Langfuse` startup fails |
| `Observability:ExportLogs` | `false` | Also sends the log lines. Same condition as `ExportMetrics`: only to an OpenTelemetry Collector |
| `Observability:Langfuse:PublicKey` / `:SecretKey` | empty | Required when `Backend=Langfuse`; missing keys fail startup |
| `Observability:RequestCapture:Enabled` | `true` | Records the masked request body and safe headers on the request span (only while `Observability:Enabled` is on) |
| `Observability:RequestCapture:MaxBodyBytes` | `16384` | 1 to 1048576; bodies larger than this are recorded as omitted, not truncated. Out of range fails startup |
| `Observability:RequestCapture:AdditionalRedactedFields` | empty | Extra JSON field names to mask; matched ignoring case, `_` and `-` |

### Observability stack of the deployed install

`observability/docker-compose.yml` runs six containers, reachable from this machine only. Start it once, from the repo folder; it then starts with Docker:

```bash
docker compose -f observability/docker-compose.yml up -d
```

| Service | Address | Role |
|---|---|---|
| OpenTelemetry Collector | `127.0.0.1:4317` | Receives the app's traces, metrics and logs, passes the traces to Jaeger and Tempo and the logs to Loki, and derives request counts and durations from them. Also checks the health of the deployed install every 15 seconds (`observability/otel-collector.yaml`) |
| Prometheus | `http://localhost:9090` | Reads the Collector's metrics every 15 seconds and keeps them for 90 days (`observability/prometheus.yml`) |
| Jaeger | `http://localhost:16686` | Shows the traces and keeps them on disk for 7 days (`observability/jaeger.yaml`). The automatic `health` and `sync-status` calls are left out (`filter/polling` in `observability/otel-collector.yaml`); Prometheus still counts them |
| Tempo | None; read it through Grafana | Gets the same traces as Jaeger and keeps them for 7 days (`observability/tempo.yaml`). Both run side by side until one is chosen |
| Loki | None; read it through Grafana | Keeps the log lines for 7 days (`observability/loki.yaml`). Lines of the automatic `health` and `sync-status` calls, and of the Google Calendar sign-in callback (its address holds a one-time code), are left out unless they are warnings or errors; the log files keep them all |
| Grafana | `http://localhost:3000` | Dashboards and alerts on the data of Prometheus, Jaeger, Tempo and Loki. Asks for a login; the first one is `admin` / `admin`, and it asks for a new password (`observability/grafana/`) |

The metrics are in the Docker volume `observability_prometheus-data`, the traces in `observability_jaeger-data` and `observability_tempo-data`, the logs in `observability_loki-data` and Grafana's login and alert history in `observability_grafana-data`. All survive `docker compose down`, but `docker compose down -v` deletes them. The main metrics are `traces_span_metrics_calls_total`, `traces_span_metrics_duration_seconds_bucket`, `httpcheck_status`, `dotnet_process_memory_working_set_bytes`, `dotnet_process_cpu_time_seconds_total` and `financial_storage_unsaved_changes_age_seconds` (by `document`; always 0 with local storage, which saves at once).

The deployed install and the test container share this stack. The standard attribute `deployment.environment.name`, set through `OTEL_RESOURCE_ATTRIBUTES`, tells them apart; in Prometheus it is the label `deployment_environment_name`:

| App | Port | Label | Health check |
|---|---|---|---|
| Deployed install (`deploy/start-web.ps1`) | 8080 | `production` | Yes |
| Test container (`docker compose up --build`) | 8081 | `development` | No |

Filter on `production` when reading how the real app behaves. For example, the share of successful health checks over 28 days:

```promql
avg_over_time(httpcheck_status{http_status_class="2xx", deployment_environment_name="production"}[28d]) * 100
```

The health check calls `/api/v1/financial/health`. Plain `/health` answers `200` with the web page even though it never reaches the API. After changing a file in `observability/`, except a dashboard, restart its container (for example `docker compose -f observability/docker-compose.yml restart otel-collector`).

**Grafana**

Everything in Grafana is loaded from files, so a new install starts with the same dashboards and alerts:

| File in `observability/grafana/` | Holds | A change is picked up |
|---|---|---|
| `datasources.yaml` | The connections to Prometheus, Jaeger, Tempo and Loki, and the links between a log line and its trace | After a restart of Grafana |
| `dashboards/golden-signals.json` | Traffic, errors and response times by route; memory, CPU, unsaved changes, upload and load times; the latest warnings and errors | Within 30 seconds |
| `dashboards/slos.json` | App status, downtime and error budget, each objective against its target, and saves that reached Google Drive | Within 30 seconds |
| `alerts.yaml` | The five alert rules below | After a restart of Grafana |

The files are in charge: Grafana does not save changes made on its screen to these dashboards and alerts. To change a dashboard, edit it on the screen, export it as JSON with "share with another instance" off, and replace the file. To change an alert, edit `alerts.yaml` and restart `grafana` as above. To add one, create it on the screen in a group that is not in the file yet, export all rules as YAML and replace the file.

| Alert | Fires when | Severity |
|---|---|---|
| App is down | The health check fails for 2 minutes, or its data is missing | critical |
| App is failing | The app answered with a 5xx in the last 5 minutes | warning |
| Half the error budget is spent | More than 13 of the 27 minutes of downtime allowed in 28 days are used | warning |
| Changes are not being saved | A change has waited more than 5 minutes to reach Google Drive | critical |
| Memory is too high | The app uses more than 1 GiB for 15 minutes | warning |

Alerts are shown only inside Grafana (Alerting > Alert rules); their contact point, `empty`, sends nothing.

To search the logs, open Explore, choose Loki and use its query language, LogQL. A line written during a request has the buttons "Open in Jaeger" and "Open in Tempo" in its details. For example, warnings and worse from the deployed install, and every line of one request:

```logql
{service_name="Financial.Api", deployment_environment_name="production"} | severity_number >= 13
{service_name="Financial.Api"} | trace_id="<trace id>"
```

To search the traces, choose Tempo in Explore and use TraceQL. A trace has a button, "Related logs", for the way back to its log lines. A new trace can take up to a minute to show in a search. For example, slow requests of the deployed install:

```traceql
{ resource.deployment.environment.name = "production" && duration > 500ms }
```

Drilldown > Traces explores the same data without a query. If its attribute list is empty, or choosing an attribute gives "unknown identifier", reload the page: on the first visit it reads the names from Prometheus.

### Local backends (optional overlay)

`docker-compose.observability.yml` is never referenced by the base compose file; it only does anything when a profile is explicitly requested. Its Jaeger uses the same ports as the observability stack above, so stop that stack before using the `jaeger` profile.

Jaeger (UI at `http://localhost:16686`):

```bash
docker compose -f docker-compose.yml -f docker-compose.observability.yml --profile jaeger up
```

Langfuse (UI at `http://localhost:3001`, login `local@financial.dev` / `financial-local`):

```bash
OBSERVABILITY_BACKEND=Langfuse \
OBSERVABILITY_ENDPOINT=http://langfuse-web:3000/api/public/otel/v1/traces \
docker compose -f docker-compose.yml -f docker-compose.observability.yml --profile langfuse up
```

Both stacks are ephemeral (no volumes — trace data dies with the containers) and local-only. The Langfuse profile is Langfuse's official self-hosted stack seeded headlessly with throwaway local keys (`pk-lf-local`/`sk-lf-local`). If the configured backend is unreachable, the app starts and works normally — export failures are retried silently in the background.

The observability design docs (spec, plan, task log) are in `docs/specs/001-application-observability/`; its `logging-audit.md` records the logging-gap audit whose findings the structured-logging work addresses.

## Build and test

```bash
# .NET
dotnet restore
dotnet build Financial.slnx
dotnet test Financial.slnx

# Web
cd Financial.Web
npm install
npm run lint
npm test
npm run build
```

Other useful `Financial.Web` scripts: `npm run test:watch` (watch mode), `npm run preview` (preview a production build), `npm run smoke-test` (Playwright `@smoke` specs against a running instance on the test data, also run in CI).

## Security scanning

`.github/workflows/security.yml` runs on every pull request, on every push to `main` and every Monday (new CVEs appear in code that has not changed). One job per check:

| Job | What it checks | Fails on |
|---|---|---|
| `codeql (csharp / javascript-typescript / actions)` | Static analysis (SAST) with the `security-extended` query suite, which adds lower-confidence checks to the default one | — (results only) |
| `codeql-gate` | Reads the open CodeQL alerts for the PR or branch back from GitHub | an open High or Critical alert |
| `dependency-audit` | Known CVEs in NuGet (`dotnet list package --vulnerable --include-transitive`) and npm (`npm audit`) packages | a High or Critical advisory |
| `secrets` | Gitleaks over the whole git history | any secret found |
| `container` | Trivy on the built Docker image (OS and .NET packages) and on the Dockerfile/compose config | a High or Critical finding that has a fix (image) or any High/Critical misconfiguration |
| `security-status` | Summary of the jobs above | any job that did not pass |

Medium and Low findings never fail the run; they are listed in the job summary or the Security tab.

Dependabot (`.github/dependabot.yml`) opens weekly update PRs for NuGet, npm, GitHub Actions and the Dockerfile base images, minor and patch updates grouped per ecosystem; `vitest` and `@vitest/coverage-v8` get their own group because they must move together. Major updates of the .NET images, the .NET-versioned packages (`Microsoft.AspNetCore.*`, `Microsoft.Extensions.*`, `Asp.Versioning.*`, `Serilog.AspNetCore`), TypeScript, jsdom and FluentAssertions are ignored: the projects target .NET 10 and a .NET major is a deliberate upgrade, TypeScript waits for `typescript-eslint` support, jsdom (used only by the web tests) waits until the tests that fail on version 31 are adapted, and FluentAssertions 8 moved to a commercial licence, so the library is likely to be replaced rather than upgraded. Remove the matching `ignore` entry to take one on. Third-party actions and the Gitleaks/Trivy images are pinned to a commit SHA or image digest, and Dependabot keeps the action pins current. It does not see the Gitleaks and Trivy image digests (`GITLEAKS_IMAGE`/`TRIVY_IMAGE` in the workflow): bump those by hand now and then, so the secret rules stay current (Trivy downloads a fresh vulnerability database on every run regardless).

**Minimum package age.** New releases wait before they are adopted, so a hijacked package has time to be noticed. Dependabot's `cooldown` holds NuGet, npm and GitHub Actions updates for 30 days and Docker base images for 7, because those patch releases often carry security fixes; its security updates are not delayed. `min-release-age` in `Financial.Web/.npmrc` applies the same 30 days when npm resolves a new version, indirect packages included. It needs npm 11.10 or later, which the Node version in `.nvmrc` provides. Versions already in `package-lock.json` keep installing whatever their age, so do not delete that file: rebuilding it resolves every package again and can pick older versions. To take an urgent npm fix sooner, add `min-release-age-exclude[]=<package>` to `.npmrc`, install the fix, then remove the line. Nothing enforces the wait on a NuGet package added by hand, so check its release date.

**Reading the results.** CodeQL, Gitleaks and Trivy upload SARIF, so their findings are in the repository's **Security → Code scanning** tab, filterable by tool (`CodeQL`, `gitleaks`, `trivy-image`, `trivy-config`) with the file and line. The NuGet and npm results are in each run's job summary and log. Gitleaks runs with `--redact`, so no secret value is printed in a log or alert.

**Suppressing a finding.** Every suppression carries its written reason:

- CodeQL: dismiss the alert in the Security tab (`False positive`, `Used in tests` or `Won't fix`) with a comment; `codeql-gate` only counts open alerts.
- CodeQL rules that would flag every endpoint go in `.github/codeql/codeql-config.yml` instead: so far the two access-control rules, an accepted risk because the API has no sign-in by design. Anyone who can reach the port can read and change all data, and the deployed install listens on port 8080 on every network interface. `docker-compose.yml` publishes its test container on `127.0.0.1` only.
- Trivy: add the ID to `.trivyignore` with a comment above it, and an `exp:` date when the fix is expected upstream.
- Gitleaks: a real secret is never suppressed: revoke it, then remove it from history. A false positive goes in a `.gitleaks.toml` allowlist with a comment (none needed so far).
- npm/NuGet: update the package (an npm `overrides` entry for a transitive one).

Run the same scans locally: `npm audit` in `Financial.Web`, `dotnet list Financial.slnx package --vulnerable --include-transitive`, `trivy config .`, `docker build -t financial:scan . && trivy image --ignore-unfixed financial:scan`, and Gitleaks with the image and arguments from the workflow.

Not covered yet: dynamic testing (OWASP ZAP) against a running test instance; it must never target the live install on port 8080.

## Import tooling

One-off console/desktop tools for migrating data from spreadsheets into the JSON data files. Not part of the main app runtime.

### CashFlowSpreadsheetImport

Reads a personal expense-tracking Excel workbook and populates `data-cashflow.json`.

```bash
dotnet run --project Tools/CashFlowSpreadsheetImport -- <path-to-Despesas.xlsx> --output <path-to-output.json> [--mensais-only]
```

Both the workbook and `--output` are required; there are no default paths. The tool refuses to run (exit 2) when `--output` is missing or is the live `data/data-cashflow.json`, so always point it at a temp copy of the data file and swap the result in yourself. If the output file already exists, it's backed up automatically (timestamped sibling file) before being overwritten.

A full rebuild does not carry over Transfers, BalanceAdjustments, Tithe carry-forwards or user-added Categories (this is intended). Before writing, the tool prints how many of each the existing output file holds, e.g. `Not carried over: Transfers 12, BalanceAdjustments 3, Tithe carry-forwards 1, Categories 4`. `--mensais-only` keeps existing data and omits that line.

| Exit code | Meaning |
|---|---|
| 0 | Import written |
| 1 | Workbook not found, or the existing output file is not the current data file version (run `migrate` on it first); nothing was written |
| 2 | Missing or invalid arguments, or `--output` is the live data file |
| 3 | Existing output file could not be read; nothing was written |

#### migrate

Upgrades a copy of `data-cashflow.json` to the data file version this build reads. The API refuses to start on an older file (`data-cashflow.json is version 1; this build needs version 5. Run the migrate command first.`), and restarting it never migrates anything.

```bash
dotnet run --project Tools/CashFlowSpreadsheetImport -- migrate --input <path> --output <path>
```

It runs every migration step the input still needs, in order, and writes the result to `--output`, backing up an existing output first. A file that is already current is copied unchanged. Both paths are required, must differ, and must not be the live `data/data-cashflow.json`.

| Exit code | Meaning |
|---|---|
| 0 | Output written (migrated, or copied unchanged when already current) |
| 1 | Live data file passed, same input and output, input missing, input newer than this build, or a step failed; nothing was written |
| 2 | Missing or invalid arguments |

### InvestmentBalanceHoldingMigration

Converts holdings recorded with the old workaround (each deposit a Buy of invented units, each price the balance divided by the unit count) to holdings tracked by Balance: each Buy becomes a Deposit with the same id, date and amount, each price becomes a balance entry (unit value × units held on its date, the original unit value kept in its note), and the holding switches to "Tracked by: Balance".

```bash
dotnet run --project Tools/InvestmentBalanceHoldingMigration -- --data <path-to-copy.json> --holding "<broker>/<portfolio>/<asset>" [--holding ...] [--write] [--quantity-at snapshot-date|retrieved-at]
```

Without `--write` it is a dry run: it converts in memory, prints the result and writes nothing. For each holding it prints the Buys and Deposits, the amounts, the invested amount and current value before and after (each must match within 0.01, or the run is not written), and every converted balance entry. It refuses the live `data/data-investment.json`, backs the file up (timestamped sibling) before writing, and writes all named holdings in one save or none. A holding with sells, other transaction types, tax withheld on a purchase, credits or realised gains is refused; one already tracked by Balance is skipped. A purchase dated after the latest price makes the current value differ: record a current balance in the app first.

A price entered after a later deposit (its retrieved-at date has more units than its own date) is listed with both values, the units on its date and the units on the day it was entered less the deposits in between, and the run is not written until you choose with `--quantity-at snapshot-date` or `--quantity-at retrieved-at`. The choice applies to every such entry in the run; to choose differently per holding, run the tool once per holding on the same copy.

| Exit code | Meaning |
|---|---|
| 0 | Written, a clean dry run, or every holding already migrated |
| 1 | A holding not found or refused, flagged entries without `--quantity-at`, a figure that does not match, the live data file, a missing or unreadable file, or a write failure; nothing was written |
| 2 | Missing or invalid arguments |

Procedure: stop the app; copy `data/data-investment.json` (LocalJson) or download `data-investment.json.gz` from Google Drive (GoogleDrive provider), keep that download as the backup and unzip a copy with `./scripts/gzip-data-file.ps1 -Expand`; dry run on a second copy; fix and rerun until it is clean; run again with `--write`; swap the file in (or gzip it with `./scripts/gzip-data-file.ps1` and upload the `.gz` to Drive in place of `data-investment.json.gz`); restart the app, because the data file is read once at startup and restarting never runs this tool.

### ImportGoogleSpreadSheets

Legacy WPF desktop utility for a one-time import of Investment portfolio data from Google Sheets into `data-investment.json`. Not runnable headless — open and run it from Visual Studio.

## Local deploy tooling

`scripts/deploy.ps1` publishes the current local state of `Financial.Api` (API + SPA) to a local `deploy/` folder. Manual, local-only tooling — not part of CI/CD, and `deploy/` itself is git-ignored.

```powershell
./scripts/deploy.ps1
```

Re-run any time to refresh the deployed copies with whatever is currently on disk. On each run it:

- Publishes `Financial.Api` (framework-dependent — the build machine must match the run machine) into `deploy/Financial.Web.new`, while the deployed version keeps running. If the publish or the SPA build fails, the script stops there and the running app is untouched.
- Deploys its `appsettings.Production.json` (excluded from `dotnet publish` output) and stamps in the machine-local Google Drive credentials path and Google Calendar settings.
- Builds the React SPA and copies it into the new version's `wwwroot`.
- Stops any running instance launched from `deploy/` and puts the new version in its place. If Windows blocks the swap, the old version stays in `deploy/Financial.Web`: close whatever holds its files and run the script again, or start the old version with `deploy/start-web.ps1`.
- Copies the launcher scripts from `scripts/deploy-templates/` into `deploy/`.
- Writes `deploy/deploy-info.txt` with the deployed branch and commit.

First run creates `scripts/deploy.local.json` from `scripts/deploy.local.example.json` (both git-ignored except the example) — edit it to set `GoogleDriveCredentialsPath` to your service-account credentials file before starting the deployed app. Set `LogDirectory` there to a folder outside `deploy/` to keep the log files: left blank, they are inside the release folder and every deploy deletes them. It runs against `GoogleDriveJson` storage, fixed via the checked-in `appsettings.Production.json`.

After deploying, start it with `deploy/start-web.ps1`. It turns traces, metrics and log export on and checks whether the [observability stack](#observability-stack-of-the-deployed-install) is listening on `127.0.0.1:4317`. It doesn't start the stack: if the stack is down, it warns, shows the command to start it, and starts the app anyway. The Swagger UI is served in every environment at `http://localhost:8080/swagger` (document at `/openapi/v1.json`).

The API serves the SPA itself, with no proxy in front. Content-hashed files under `/assets/` are cached by the browser for a year, `index.html` is revalidated on every load so a deploy shows up at once, and JS and CSS are compressed. API responses are neither cached nor compressed.

When a release changes the data file version, migrate the Drive copy before starting it:

1. Stop the running app, so it can't save its copy of the data back to Google Drive while you migrate.
2. Download `data-cashflow.json.gz` from Google Drive and keep the download as the backup.
3. Unzip a copy: `./scripts/gzip-data-file.ps1 -Path <copy>.json.gz -Expand`.
4. Run `dotnet run --project Tools/CashFlowSpreadsheetImport -- migrate --input <copy>.json --output <new>.json`.
5. Zip it, `./scripts/gzip-data-file.ps1 -Path <new>.json`, and upload `<new>.json.gz` to Google Drive in place of `data-cashflow.json.gz`.
6. Run `./scripts/deploy.ps1` and start the app.

The first deploy that names the Drive files `.json.gz` needs them on Drive first. Stop the app, download `data-investment.json`, `data-cashflow.json` and `data-fx-rates.json`, gzip each with `./scripts/gzip-data-file.ps1`, upload the three `.json.gz` files next to the originals, then deploy and start the app. Keep the plain files as the backup, but rename them on Drive (for example `data-cashflow.json.pre-gzip`): the app no longer updates them, and a build from before the switch would otherwise load them without warning.

A local `LocalJson` or `docker-compose up` install reads `data/data-cashflow.json`, which `migrate` refuses as input or output:

1. Stop the app and copy `data/data-cashflow.json` to another file (keep it as the backup).
2. Run `migrate --input <copy> --output <new>`.
3. Replace `data/data-cashflow.json` with `<new>` and start the app.
