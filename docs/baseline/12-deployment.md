# Docker, Deploy and Tools

CI is described in [ci-affected-pipeline.md](../ci-affected-pipeline.md). Running the app locally is in the [README](../../README.md#run).

## Ports

| Port | What |
|---|---|
| 8480 | The deployed install, on real data, behind the Google sign-in; this machine only |
| 8481 | Its health check, nothing else; this machine only |
| 8081 | The compose container, for the user's own testing; this machine only |
| 5190 / 5173 | Local API / web dev server |

Check `netstat` before a local smoke test, and never run one on 8480, 8481 or 8081.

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

- Base images are pinned to exact patch tags, so they are not downloaded again when a patch is published. Dependabot proposes each update. CI builds with a floating `10.0.x` SDK and reads its Node version from `src/Financial.Web/.nvmrc`: change that file together with the `node` tag, and update the tags in the same change that needs a newer .NET or Node.
- `package*.json` and the `.csproj` files are copied before the source, so a code-only change skips `npm ci` and `dotnet restore`.
- NuGet and npm packages are kept in BuildKit cache mounts. `.dockerignore` keeps `data/`, `docs/`, `src/Tests/` and other folders out of the build.
- Docker removes build cache above its limit (20 GB by default in Docker Desktop), which can force a new download. `docker system df` shows the size, `docker builder prune` clears old entries, and the limit is `builder.gc.defaultKeepStorage` in Docker Desktop's Docker Engine settings.

## Local deploy

The installed app runs in Docker, from its own copy of `infra/production`. `./scripts/deploy.ps1` builds an image from what is on disk and starts it. It is manual and not part of CI. On each run it:

1. Checks that Docker is running and that the keys and the files of the sign-in are in place.
2. Builds the image `financial:<date>-<time>-<commit>` while the installed version keeps running. If the build fails, it stops there.
3. Writes `config\appsettings.Production.json`: the file from the repo plus the Google Calendar client id and return address of `scripts/deploy.local.json`, and the client id of the sign-in from `secrets\oauth2-local` and `secrets\oauth2-public`, which must be the same. It holds no secret.
4. Copies the container files of `infra/production` to `infra` in the install folder, and keeps the previous ones in `infra.previous`.
5. Replaces the containers. The app gets 30 seconds to save its pending changes.
6. Waits up to 90 seconds for `/health`. If the app does not answer, or crashes three times, it puts the previous image, settings and container files back.
7. Keeps the last three images, checks that the app refuses a request without a sign-in, and prints how long the switch took. If the app does not refuse, it stops with an error and leaves the new version running: close the public address first.

The public address stays open or closed, as it was.

The app then answers at `http://127.0.0.1:8480`, on this computer only and after the [Google sign-in](../../infra/production/README.md). Other devices use the public address, at home too. It stores its data on Google Drive. Swagger is at `/swagger` in every environment. It starts again with Docker Desktop, so turn on **Settings → General → Start Docker Desktop when you sign in**.

Commands to look at it, stop it and allow a new site: [infra/production/README.md](../../infra/production/README.md).

### Install folder

`E:\apps\financial` is closed to other accounts, and the app's container sees only these parts of it:

| Folder | Holds | The app may |
|---|---|---|
| `config` | `appsettings.Production.json` | Read |
| `secrets\google-drive` | `google-drive-key.json`, the key to the data files | Read |
| `secrets\google-calendar` | `client-secret.txt`, the secret of the app's Google client | Read |
| `secrets\google-calendar-connection` | `connection.json`, the tokens of the connected calendar | Read and write |
| `secrets\access` | `access.json`: who may open the app and their roles, and the switch that makes the public address read-only | Read |
| `cache` | Downloaded CVM price files. Safe to delete | Read and write |
| `logs` | Log files | Read and write |

**`secrets` has one folder for each secret, and a container sees only its own.** The app cannot see these:

| Folder | Belongs to | Holds |
|---|---|---|
| `secrets\oauth2-local`, `secrets\oauth2-public` | Each sign-in container | The return address and the Google client, the cookie secret, the allowed emails |
| `secrets\door-in` | `door-in` | The secret it adds to each request; the same one is in `access.json` |
| `secrets\tailscale` | `tailscale` | The machine's name, key and certificate |
| `secrets\alert-email` | Grafana | The address and token of the [alert emails](../../infra/alert-email/README.md#set-it-up) |

`infra` holds the compose files and the settings of the proxies and the sign-in; `infra.previous` holds the previous version's. `observability` holds the files of the [monitoring](../../infra/observability/README.md#start-stop-and-change), copied by `scripts/deploy-observability.ps1`. None of them has a secret.

`onedrive-backup` holds the scripts of the [weekly backup to OneDrive](../../infra/onedrive-backup/README.md), and `secrets\onedrive-backup` its password, which only your Windows user can read. No container sees them.

### First install

```powershell
'config', 'secrets\google-drive', 'secrets\google-calendar', 'secrets\google-calendar-connection', 'cache', 'logs' |
    ForEach-Object { New-Item -ItemType Directory -Force "E:\apps\financial\$_" }
icacls E:\apps\financial /inheritance:r /grant:r "*S-1-5-18:(OI)(CI)F" "*S-1-5-32-544:(OI)(CI)F" "${env:USERNAME}:(OI)(CI)F"
```

1. Copy the Google Drive key to `secrets\google-drive\google-drive-key.json` ([google-setup.md](../google-setup.md#google-drive)).
2. Save the secret of the Google Calendar client, and nothing else, in `secrets\google-calendar\client-secret.txt` ([google-setup.md](../google-setup.md#google-calendar)).
3. Set up the [Google sign-in](../../infra/production/README.md#set-up-the-sign-in), up to its step 2.
4. Run `./scripts/deploy.ps1`. The first run creates `scripts/deploy.local.json`: fill in the Google Calendar client id, then run it again.

## When a release changes the CashFlow data version

The API refuses to start on an older `data-cashflow.json`, and restarting never migrates it.

**Deployed install (Google Drive):**

1. Stop the app (`docker compose -p financial-production stop app`), so it can't save its copy over the migrated one.
2. Download `data-cashflow.json.gz` and keep the download as the backup.
3. Unzip a copy: `./scripts/gzip-data-file.ps1 -Path <copy>.json.gz -Expand`.
4. `dotnet run --project src/Tools/CashFlowSpreadsheetImport -- migrate --input <copy>.json --output <new>.json`
5. Zip the result: `./scripts/gzip-data-file.ps1 -Path <new>.json`. Upload it as a new version of `data-cashflow.json.gz` ([google-setup.md](../google-setup.md#edit-a-drive-file-by-hand), step 4).
6. Run `./scripts/deploy.ps1`, which also starts the app.

**Local or compose:** stop the app, copy `data/data-cashflow.json` to another file (the backup), run `migrate --input <copy> --output <new>`, replace `data/data-cashflow.json` with `<new>` and start the app.

## Import and data tools

Separate programs under `src/Tools/`, not deployed. Always work on a copy of the data.

### CashFlowSpreadsheetImport

Reads the `Despesas.xlsx` workbook and writes a CashFlow data file.

```bash
dotnet run --project src/Tools/CashFlowSpreadsheetImport -- <workbook.xlsx> --output <output.json> [--mensais-only]
```

- An existing output file is backed up beside it first. `data/data-cashflow.json` itself is refused.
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

**`import-assets --workbook <bens.xlsx> --data <copy.json> [--write]`** adds the lines and dated records of the old assets spreadsheet to a CashFlow file, once (P78). It adds asset lines and asset records only: nothing is matched or linked to accounts or brokers, and the rest of the file stays as it was. The workbook is only read.

- **Without `--write` it is a dry run**: it prints the lines per section and, for each record, its date, number of values and section totals.
- With `--write` it prints the same report, backs the file up beside it and saves it. `data/data-cashflow.json` itself is refused, and so is a file that already has asset lines or records.
- The Brazil and United Kingdom totals of every date must equal the workbook's own total rows. A difference, or a cell that can't be read, is named.

| Exit code | Meaning |
|---|---|
| 0 | Written, or a clean dry run |
| 1 | Refused, or a file could not be read or written |
| 2 | Missing or invalid arguments |

The data file is unchanged on any code other than 0.

Steps for the deployed install, whose file is on Google Drive. Add no asset line in the app before them:

1. Deploy a version with asset lines and asset records (P78 F01 and F02) with `./scripts/deploy.ps1`.
2. Stop the app (`docker compose -p financial-production stop app`), so it can't save its copy over the imported one.
3. Download `data-cashflow.json.gz` and keep the download as the backup.
4. Unzip a copy: `./scripts/gzip-data-file.ps1 -Path <copy>.json.gz -Expand`.
5. `dotnet run --project src/Tools/CashFlowSpreadsheetImport -- import-assets --workbook <bens.xlsx> --data <copy>.json`. Compare the report with the spreadsheet, then run it again with `--write`.
6. Delete `<copy>.json.gz`, because the script doesn't overwrite a file, then zip the result: `./scripts/gzip-data-file.ps1 -Path <copy>.json`. Upload it as a new version of `data-cashflow.json.gz` ([google-setup.md](../google-setup.md#edit-a-drive-file-by-hand), step 4).
7. Start the app (`docker compose -p financial-production start app`) and open **CashFlow → Assets and insurance**.

### InvestmentBalanceHoldingMigration

Converts holdings recorded with invented units into holdings tracked by balance. Each Buy becomes a Deposit with the same id, date and amount. Each price becomes a balance entry (unit value × units held on its date), with the original unit value in its note.

```bash
dotnet run --project src/Tools/InvestmentBalanceHoldingMigration -- --data <copy.json> --holding "<broker>/<portfolio>/<asset>" [--holding ...] [--write] [--quantity-at snapshot-date|retrieved-at]
```

- **Without `--write` it is a dry run**: it prints the result and writes nothing. The invested amount and the current value must match before and after within 0.01, or nothing is written.
- With `--write` it backs the file up and writes all named holdings or none. `data/data-investment.json` itself is refused.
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
