# Data and Persistence

## The three files

| Document | Default name | Holds | If missing |
|---|---|---|---|
| Investment | `data-investment.json` | Brokers, portfolios, assets and their records | The app does not start |
| CashFlow | `data-cashflow.json` | Accounts, transactions, categories and the rest | Starts empty |
| FX rates | `data-fx-rates.json` | Exchange rates already looked up, so a past rate is fetched only once | Starts empty |

The last column also applies to a file not found on Google Drive.

Only `data/*.example.json` is tracked in git.

### Development copies

`dotnet run` uses `data/dev/data-investment.json` and `data/dev/data-cashflow.json`, so local runs do not change the real files in `data/`. `scripts/new-worktree.ps1` copies both to a new worktree.

Without `data/dev/data-investment.json` the API stops at startup with `Data file not found at '…\data\dev\data-investment.json'`. Create it, or refresh it later, from the repo folder with the API stopped:

```powershell
Copy-Item data/data-investment.json data/dev/data-investment.json
```

This only reads the real file. The copy is not kept up to date: it stays as it was, plus what local runs saved.

## Loading

**Each file is read once, at startup, and kept in memory.** The three are read at the same time, and the app answers no request until all are loaded. If one cannot be loaded, the app does not start. After a migration or a manual edit, restart the API.

Both main documents carry a `Version`:

- **Investment** — an older file is upgraded in memory on load (`InvestmentDataMigrations`) and written with the next save.
- **CashFlow** — the API refuses to start on any other version than the current one. Upgrade an older file first with the `migrate` command ([12-deployment.md](12-deployment.md)). Restarting never migrates.

## Saving

Every change goes through the repository's `ApplyAndSaveAsync`: it applies the change, serializes the whole document and writes it, one save at a time. If either step throws, the repository goes back to the last document it handed to storage.

- `LocalJsonStorage` writes a `.tmp` file and renames it over the original, so a crash cannot leave half a file.
- `RemoteJsonStorage` downloads and uploads through `IRemoteFileClient` (Google Drive), gzipped when the name ends in `.gz`.
- `DebouncedJsonStorage` wraps the remote storage. A save returns at once; the upload starts after 10 seconds without further changes, and transient failures are retried up to 5 times.

**So with Google Drive a request succeeds before the file is uploaded.** The upload's state (`Idle`, `Pending`, `Saving`, `Failed`) is in `/sync-status` and `/health`, and `SyncStatusBanner` shows it. After a final failure the change stays in memory and is tried again on the next change or at shutdown. `ShutdownFlushHostedService` writes what is pending when the app stops, waiting up to 8 seconds.

**One process writes each file.** There is no merge or conflict detection between two processes: the last write wins.

## Choosing the storage

Each document chooses its own, with `<Section>:Repository:Provider` (`Investment`, `CashFlow`, `FxRates`):

- `LocalJson` (default) — uses `<Section>:DataJsonFile`, or the default name in the application folder. Always plain JSON.
- `GoogleDriveJson` — see [google-setup.md](../google-setup.md).

Any other value stops the app at startup. The calendar's tokens are kept in their own local file, never in the data documents.

## Working safely with data

- Never run an import or migration tool against the live file: work on a copy. `CashFlowSpreadsheetImport` and `InvestmentBalanceHoldingMigration` refuse the repository's live files.
- Ports to avoid in local tests: [12-deployment.md](12-deployment.md#ports).
