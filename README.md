# Financial

A personal tool to follow investments in Brazil and the United Kingdom, and household cash flow. For one household, self-hosted: a .NET 10 API that also serves a React web app, with the data in JSON files.

> **The app has no sign-in of its own.** Run as below, anyone who can reach the port can read and change the data. The [installed app](infra/production/README.md) stands behind a Google sign-in. See [Authentication](docs/baseline/06-api.md#authentication).

| To know about | Read |
|---|---|
| **Something looks wrong: close the public address, lost phone, security check** | [emergency.md](docs/emergency.md) |
| What the app is for, and what is measured | [context.md](context.md) |
| How it is built and its business rules | [docs/baseline](docs/baseline/README.md) |
| Design records: ADRs (`adr/`), PRDs with their feature specs (`prd/`), Spec Kit specs (`specs/`) | [docs/technical](docs/technical/) |
| The installed app: sign-in, public address, people, commands | [infra/production/README.md](infra/production/README.md) |
| Docker, deploy, data migrations, import tools | [12-deployment.md](docs/baseline/12-deployment.md) |
| Google Drive and Google Calendar | [google-setup.md](docs/google-setup.md) |
| CI, coverage and security scans | [ci-affected-pipeline.md](docs/ci-affected-pipeline.md) |
| Traces, metrics, logs and alerts | [infra/observability/README.md](infra/observability/README.md) |
| Rules for changing the code | [CLAUDE.md](CLAUDE.md) |

## Prerequisites

- .NET 10 SDK
- Node.js 26+
- Docker, only for the test container and the observability stack

## Data files

Copy the examples before the first run. Git ignores the copies.

| Copy | To | Note |
|---|---|---|
| `data/data-investment.example.json` | `data/data-investment.json` | Required |
| `data/data-cashflow.example.json` | `data/dev/data-cashflow.json` | Used by `dotnet run` |
| `data/data-cashflow.example.json` | `data/data-cashflow.json` | Used by the compose container |
| `data/data-fx-rates.example.json` | `data/data-fx-rates.json` | Optional; without it the cache of exchange rates starts empty |

The CashFlow example has one account of each template, to try every screen.

## Run

**API** — `http://localhost:5190`, Swagger at `/swagger`:

```bash
dotnet run --project src/Financial.Api
```

**Web app** — `http://localhost:5173`. First copy `src/Financial.Web/.env.example` to `src/Financial.Web/.env`:

```bash
cd src/Financial.Web
npm install
npm run dev
```

**Both in one container** — `http://localhost:8081`, this machine only.

```bash
docker compose -f infra/test/docker-compose.yml up --build   # always --build after a code change
docker compose -f infra/test/docker-compose.yml down
```

**Your own install** — `./scripts/deploy.ps1`; see [Local deploy](docs/baseline/12-deployment.md#local-deploy).

## Build and test

```bash
dotnet build src/Financial.slnx
dotnet test src/Financial.slnx

cd src/Financial.Web
npm run lint
npm test
npm run build
```

More commands are in [CLAUDE.md](CLAUDE.md#common-commands).

## Settings

Set them in `appsettings.json` or as environment variables (`Investment:DataJsonFile` → `Investment__DataJsonFile`). Times are `hh:mm:ss`.

### Storage

Each document (`Investment`, `CashFlow`, `FxRates`) has its own section:

| Key | Default | Meaning |
|---|---|---|
| `<Section>:DataJsonFile` | `data-investment.json`, `data-cashflow.json`, `data-fx-rates.json` in the app folder | Path of the local file |
| `<Section>:Repository:Provider` | `LocalJson` | `LocalJson` or `GoogleDriveJson`; anything else stops the app at startup |
| `<Section>:GoogleDrive:*` | — | See [google-setup.md](docs/google-setup.md) |

### App

| Key | Default | Meaning |
|---|---|---|
| `Watchlist:Items` | — | Tickers offered on the dividend check, in groups |
| `Dividends:DefaultExchange` | `BVMF` | Exchange used for dividend data |
| `CashFlow:GoogleCalendar:*` | off | See [google-setup.md](docs/google-setup.md#google-calendar) |
| `Access:RequirePerson` | `false` | Refuses every request that has no known person. Needs a sign-in in front of the app; see [Authentication](docs/baseline/06-api.md#authentication) |
| `GoogleSignIn:ClientId` | — | The Google client of the sign-in. Needed when `Access:RequirePerson` is on |
| `Access:FilePath` | empty | The access file: who may open the app. Required when `Access:RequirePerson` is on |
| `Cors:AllowedOrigins` | none | Other origins a browser may call the API from. Needed only when the web dev server runs apart from the API; set in `appsettings.Development.json` |

### Prices

| Key (`Investment:PriceQuotes:…`) | Default | Meaning |
|---|---|---|
| `CacheDuration` | `00:05:00` | How long a quote is reused, also by the Refresh button. `00:00:00` turns the cache off. Failed lookups are never cached |
| `ProviderFailureCooldown` | `00:30:00` | After a source fails for a ticker, how long its fallback is tried first. The failed source is still tried if the fallback fails |
| `Cvm:CacheDirectory` | `data/cvm-cache` in the app folder; the repo's `data/cvm-cache` in Development | Where the CVM fund files are kept, about 10 MB a month. Safe to delete |
| `Cvm:DownloadTimeout` | `00:01:00` | Time allowed to download one month |
| `Cvm:RevalidateAfter` | `12:00:00` | Age at which a month is checked again in the background; the kept copy still answers. A failed download waits for `ProviderFailureCooldown` |
| `Cvm:KeepMonths` | `3` | Months kept, counting the current one (2 or more). Older files are deleted at the next download, except those read in the last day |

## Observability

Off by default: a plain `dotnet run` sends nothing. The compose container and the deployed install turn it on. If nothing listens at the endpoint, the app works normally and retries in the background.

- **Traces** — one per API request, from the controller through the service to the save.
- **Metrics** — memory, CPU and the age of the oldest unsaved change. Request figures are made from the traces by the OpenTelemetry Collector.
- **Logs** — each line with the trace ID of its request. Log files are written whether or not logs are sent: one per day, the last 14 kept.

| Key | Default | Meaning |
|---|---|---|
| `LogFiles:Directory` | `logs`, beside the app | Folder of the log files |
| `Observability:Enabled` | `false` | Main switch. Turning it on needs a restart |
| `Observability:Backend` | `Jaeger` | `Jaeger` or `Langfuse`; anything else stops the app at startup |
| `Observability:Endpoint` | `http://localhost:4317` | OTLP address (gRPC for Jaeger, HTTP path for Langfuse) |
| `Observability:ExportTraces` | `true` | Sends traces. The request figures and most objectives are made from them, so they stop too |
| `Observability:ExportMetrics` | `false` | Sends metrics every 15 seconds. The endpoint must be an OpenTelemetry Collector; with Langfuse the app does not start |
| `Observability:ExportLogs` | `false` | Sends the log lines. Same condition |
| `Observability:Langfuse:PublicKey`, `:SecretKey` | empty | Required with Langfuse; without them the app does not start |
| `Observability:RequestCapture:Enabled` | `true` | Records the masked request body and safe headers, while observability is on. Off in the installed app, whose traces open without a login on this computer |
| `Observability:RequestCapture:MaxBodyBytes` | `16384` | 1 to 1048576; out of range stops the app at startup. A larger body is left out, not cut |
| `Observability:RequestCapture:AdditionalRedactedFields` | empty | More JSON fields to mask; ignores case, `_` and `-` |

**Changing a setting while the app runs.** If the app started with `Observability:Enabled` on, a change to `Enabled` or to the three `Export…` settings in `E:\apps\financial\config\appsettings.Production.json` applies within seconds of saving the file. The other settings in this table need a restart. Type only `true` or `false`: another value makes requests fail until it is corrected, and the app cannot start with it. The next deploy replaces the file.

**What a trace may contain:**

- Service and storage spans hold only an allow-list: context, entity type and GUID, operation, result and error type. Never amounts, account names or exception messages.
- While `RequestCapture` is on, the request span also holds the JSON body, **amounts and descriptions included**. Credentials and account or card numbers are masked by field name; tokens and card numbers also by shape. Invalid JSON is left out.
- Only the `Content-Type`, `Accept` and `User-Agent` headers are recorded, and only while `RequestCapture` is on.

### Langfuse

Langfuse is only for short local tests. It starts together with the test container, and nothing is kept when the containers stop. Open `http://localhost:3001` and log in with `local@financial.dev` / `financial-local`.

```bash
docker compose -f infra/test/docker-compose.yml -f infra/test/docker-compose.langfuse.yml up --build
```

The design documents are in `docs/technical/specs/001-application-observability/`.

## Security scanning

Every pull request is scanned for vulnerabilities and secrets: [ci-affected-pipeline.md](docs/ci-affected-pipeline.md#security-scanning).
