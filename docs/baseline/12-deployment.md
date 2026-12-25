# Docker, Deploy and Tools

CI is described in [ci-affected-pipeline.md](../ci-affected-pipeline.md). Running the app locally is in the [README](../../README.md#run).

## Ports

| Port | What |
|---|---|
| 8080 | The deployed install, on real data |
| 8081 | The compose container, for the user's own testing; this machine only |
| 5190 / 5173 | Local API / web dev server |

Check `netstat` before a local smoke test, and never run one on 8080 or 8081.

## Docker

The `Dockerfile` builds the web app and the API into one image, served from one port. The container runs as the non-root user `app` (UID 1654): on a Linux host, give it write access to the mounted folder (`sudo chown -R 1654 data`).

**Compose test container** — `docker compose -f infra/test/docker-compose.yml up --build`, for trying a branch beside the deployed install.

- It runs in the Development environment, mounts `./data` and saves to the user's `data/data-investment.json` and `data/data-cashflow.json`. It is the user's own test container, not one for automated checks.
- Pass `--build` after a code change or a branch switch, otherwise it runs the previous image.
- Its calendar integration is always off, so test data never reaches the real calendar.
- The browser keeps the colour mode per port: set one app to light and the other to dark to tell them apart.

**Without compose:**

```bash
docker build -t financial .
docker run -p 8082:8080 -v ./data:/app/data \
  -e Investment__DataJsonFile=/app/data/data-investment.json \
  -e Investment__Repository__Provider=LocalJson \
  -e CashFlow__DataJsonFile=/app/data/data-cashflow.json \
  -e CashFlow__Repository__Provider=LocalJson \
  -e FxRates__DataJsonFile=/app/data/data-fx-rates.json \
  -e FxRates__Repository__Provider=LocalJson \
  financial
```

### Build caching

- Base images are pinned to exact patch tags, so they are not downloaded again when a patch is published. Dependabot proposes each update. CI builds with a floating `10.0.x` SDK and reads its Node version from `Financial.Web/.nvmrc`: change that file together with the `node` tag, and update the tags in the same change that needs a newer .NET or Node.
- `package*.json` and the `.csproj` files are copied before the source, so a code-only change skips `npm ci` and `dotnet restore`.
- NuGet and npm packages are kept in BuildKit cache mounts. `.dockerignore` keeps `data/`, `docs/`, `Tests/` and other folders out of the build.
- Docker removes build cache above its limit (20 GB by default in Docker Desktop), which can force a new download. `docker system df` shows the size, `docker builder prune` clears old entries, and the limit is `builder.gc.defaultKeepStorage` in Docker Desktop's Docker Engine settings.

## Local deploy

`./scripts/deploy.ps1` publishes what is on disk (API and web app) to the git-ignored `deploy/` folder. It is manual and not part of CI. The build machine must match the run machine. On each run it:

1. Builds the new version in `deploy/Financial.Web.new` while the old one keeps running. If a build fails, it stops there and the running app is untouched.
2. Adds `appsettings.Production.json`, filled with the values of `scripts/deploy.local.json`.
3. Stops the instance running from `deploy/` and puts the new version in `deploy/Financial.Web`. If Windows blocks the swap, the old version stays: close whatever holds its files and run the script again, or start the old version.
4. Copies the launcher scripts from `scripts/deploy-templates/` and writes the branch and commit to `deploy/deploy-info.txt`.

**First run:** it creates `scripts/deploy.local.json` from the tracked example. Before starting the app, set the Google values ([google-setup.md](../google-setup.md#where-the-values-go)), and set `LogDirectory` to a folder outside `deploy/`: left blank, every deploy deletes the logs.

**Start:** `deploy/start-web.ps1`, then open `http://localhost:8080` (it also answers on the local network). The port, the `production` label and the sending of traces, metrics and logs are set in `appsettings.Production.json`. The script warns when the [observability stack](../../infra/observability/README.md) is not running, but starts the app anyway. The deployed app stores its data on Google Drive. Swagger is at `/swagger` in every environment.

## When a release changes the CashFlow data version

The API refuses to start on an older `data-cashflow.json`, and restarting never migrates it.

**Deployed install (Google Drive):**

1. Stop the app, so it can't save its copy over the migrated one.
2. Download `data-cashflow.json.gz` and keep the download as the backup.
3. Unzip a copy: `./scripts/gzip-data-file.ps1 -Path <copy>.json.gz -Expand`.
4. `dotnet run --project Tools/CashFlowSpreadsheetImport -- migrate --input <copy>.json --output <new>.json`
5. Zip the result: `./scripts/gzip-data-file.ps1 -Path <new>.json`. Upload it in place of `data-cashflow.json.gz`.
6. Run `./scripts/deploy.ps1` and start the app.

**Local or compose:** stop the app, copy `data/data-cashflow.json` to another file (the backup), run `migrate --input <copy> --output <new>`, replace `data/data-cashflow.json` with `<new>` and start the app.

## Import and data tools

Separate programs under `Tools/`, not deployed. Always work on a copy of the data.

### CashFlowSpreadsheetImport

Reads the `Despesas.xlsx` workbook and writes a CashFlow data file.

```bash
dotnet run --project Tools/CashFlowSpreadsheetImport -- <workbook.xlsx> --output <output.json> [--mensais-only]
```

- An existing output file is backed up beside it first. The live `data/data-cashflow.json` is refused.
- A full import does not carry over transfers, balance adjustments, tithe carry-forwards or categories added by the user (intended). It prints how many of each the existing file holds. `--mensais-only` keeps the existing data.

| Exit code | Meaning |
|---|---|
| 0 | Written |
| 1 | Workbook not found, or the existing output is not the current version (run `migrate` on it first) |
| 2 | Missing or invalid arguments, or the output is the live file |
| 3 | The existing output could not be read |

**`migrate --input <path> --output <path>`** upgrades a CashFlow file to the version this build reads, running every step it needs. A current file is copied unchanged. An existing output is backed up. The two paths must differ, and neither may be the live file.

| Exit code | Meaning |
|---|---|
| 0 | Written |
| 1 | Live file, same paths, missing input, input newer than this build, or a step failed |
| 2 | Missing or invalid arguments |

Nothing is written on any code other than 0.

### InvestmentBalanceHoldingMigration

Converts holdings recorded with invented units into holdings tracked by balance. Each Buy becomes a Deposit with the same id, date and amount. Each price becomes a balance entry (unit value × units held on its date), with the original unit value in its note.

```bash
dotnet run --project Tools/InvestmentBalanceHoldingMigration -- --data <copy.json> --holding "<broker>/<portfolio>/<asset>" [--holding ...] [--write] [--quantity-at snapshot-date|retrieved-at]
```

- **Without `--write` it is a dry run**: it prints the result and writes nothing. The invested amount and the current value must match before and after within 0.01, or nothing is written.
- With `--write` it backs the file up and writes all named holdings or none. The live `data/data-investment.json` is refused.
- A holding with sales, other transaction types, tax withheld on a purchase, credits or realised gains is refused. One already tracked by balance is skipped.
- A purchase dated after the latest price makes the current value differ: record a current balance in the app first.
- A price entered after a later deposit is listed with both possible values: the units on its date, and the units on the day it was entered less the deposits in between. Choose one with `--quantity-at`. The choice applies to the whole run; to choose per holding, run the tool once for each on the same copy.

| Exit code | Meaning |
|---|---|
| 0 | Written, a clean dry run, or all already migrated |
| 1 | A holding not found or refused, a choice needed, a figure that does not match, the live file, an unreadable file or a write failure. Nothing was written |
| 2 | Missing or invalid arguments |

Steps: stop the app, copy the file (or download it from Drive and unzip a copy), keep the original as the backup, dry run on a second copy until it is clean, run with `--write`, put the file in place (zipped, for Drive) and start the app.

### Others

- `InvestmentDataQualityReport` — prints the data-quality report of an Investment file. Writes nothing.
- `ImportGoogleSpreadSheets` — old Windows desktop tool for a one-time Investment import from Google Sheets. It needs its window, so run it from Visual Studio. The logic is in the library `InvestmentSpreadsheetImport`.
