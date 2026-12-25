# Data & Persistence

See legend in [README.md](README.md).

## No database

**CONFIRMED — there is no database.** The app persists to three JSON documents:

| Document | Default file name | Holds |
|---|---|---|
| Investment | `data-investment.json` | Brokers, portfolios, assets and their records |
| CashFlow | `data-cashflow.json` | Accounts, transactions, categories and the other CashFlow records |
| FX rates | `data-fx-rates.json` | Exchange rates already looked up, so a past rate is fetched only once |

Only the `data/*.example.json` templates are tracked in git; real data files are ignored. In Development, Investment reads `data/data-investment.json` and CashFlow reads `data/dev/data-cashflow.json`, so local runs do not change `data/data-cashflow.json`.

If the file is missing, CashFlow and the FX rate cache start empty. Investment fails to load.

## Load-once-at-startup model

**CONFIRMED** (`CLAUDE.md`). Each document is deserialized into memory once, at process startup, and kept for the life of the process. Reads are in-memory queries. **Consequence:** after a migration or a manual edit of a data file, restart the API; querying it again is not enough.

## Data file versions

**CONFIRMED** — both main documents carry a `Version`, handled differently:

- **Investment** — older files are upgraded in memory on load (`InvestmentDataMigrations`). The result reaches the file with the next save.
- **CashFlow** — the API refuses to start on a file whose version is not the current one. An older file must be upgraded first with the `migrate` command of `Tools/CashFlowSpreadsheetImport`. Restarting never migrates anything.

## Write behavior — full-document rewrite

**CONFIRMED** — every change goes through the repository's `ApplyAndSaveAsync`. It applies the change, serializes the whole document and writes it, one save at a time. If the change or the write throws, the repository reloads the last document it handed to storage, so a failed change does not stay in memory.

- `LocalJsonStorage` writes a `.tmp` file beside the target and renames it over the original, so a crash cannot leave a half-written file.
- `RemoteJsonStorage` downloads and uploads through an `IRemoteFileClient` (Google Drive). A path ending in `.gz` is stored gzipped. Each save replaces the whole file.
- `DebouncedJsonStorage` wraps the remote storage. A save returns at once, and the upload starts after 10 seconds without further changes. Transient failures are retried up to 5 times.

**Consequence:** with Google Drive, a request succeeds before the file is uploaded. The upload's state (`Idle`, `Pending`, `Saving`, `Failed`) is tracked by `ISyncStatusProvider`, returned by `/sync-status` and `/health`, and shown by `SyncStatusBanner` in the web app. After a final failure the change stays in memory and is tried again on the next change or at shutdown. `ShutdownFlushHostedService` writes any pending change when the app stops, waiting up to 8 seconds.

**CONFIRMED — single process, single writer.** Saves are serialized inside one process. Nothing coordinates two processes that use the same file, and there is no merge or conflict detection: the last write wins.

## Storage provider selection

**CONFIRMED** — each document selects its storage independently:

| Setting | Values | Default |
|---|---|---|
| `Investment:Repository:Provider` | `LocalJson`, `GoogleDriveJson` | `LocalJson` |
| `CashFlow:Repository:Provider` | `LocalJson`, `GoogleDriveJson` | `LocalJson` |
| `FxRates:Repository:Provider` | `LocalJson`, `GoogleDriveJson` | `LocalJson` |

Any other value stops the app at startup (`RepositoryProviderResolver`).

- `LocalJson` uses `<Section>:DataJsonFile`, or the default file name in the application folder when it is not set.
- `GoogleDriveJson` needs `<Section>:GoogleDrive:CredentialsPath` (service-account credentials file) and `<Section>:GoogleDrive:FilePath`.

The calendar connection's tokens are kept in a separate local file (`CashFlow:GoogleCalendar:CredentialsPath`), never in the data documents.

## Operational guidance carried forward from prior incidents

- **Never run import/migration tools against the live data file** — work on a copy. `CashFlowSpreadsheetImport` and `InvestmentBalanceHoldingMigration` refuse the repo's live files.
- Restarting a container/process never substitutes for running a CashFlow migration.
- When smoke-testing locally, check `netstat` first — the live install uses port 8080 and the compose test container 8081.
