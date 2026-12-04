# Faster CashFlow saves to Google Drive (compressed upload)

Status: done 2026-12-03 (options 2 and 3). Noted 2026-11-29, from Jaeger traces of the live install.

## Outcome

Decisions taken on 2026-12-03 for the open questions below:

- **Scope:** every Drive file (Investment, CashFlow and FX rates). They share `RemoteJsonStorage`, which now gzips (`CompressionLevel.Optimal`) when the configured Drive path ends in `.gz` and stores plain JSON otherwise. `LocalJson` files stay plain.
- **Change-over:** a new name. `appsettings.Production.json` points at `data-*.json.gz`; the three files are gzipped and uploaded by hand once before that deploy (`scripts/gzip-data-file.ps1`, steps in `README.md`). There is no format detection.
- **Simple upload:** in scope. `GoogleDriveClient.UploadFileContent` sends one `PATCH …/upload/drive/v3/files/{id}?uploadType=media`. A rejected upload is now a `GoogleApiException` with its status, so a 429 is retried and a 5xx becomes a `TransientStorageException`, as downloads already did.
- **Measuring:** compare `RemoteStorage.Upload` in Jaeger before and after; it should now hold one Drive request instead of the `PATCH` + `PUT` pair.

## Problem

- Every CashFlow save uploads the whole `data-cashflow.json` to Google Drive, about 4.97 MB.
- A save to Drive takes about 4.5–5.8 s, and almost all of it is sending the file.
- The user does not wait for it. `DebouncedJsonStorage` holds the save for 10 s (`JsonStorageFactory.DebounceWindow`, `Financial.Shared.Infrastructure/Persistence/JsonStorageFactory.cs`) and uploads in the background. A pay-in request returned `201` in 152 ms. What the slow upload does affect:
  - how long until a change is safe on Drive (the window where a crash or restart loses it),
  - how long the sync status shows a pending save,
  - the startup download, which reads the same file.

## What one save looks like

Trace of a pay-in on a savings account (`POST /api/v1/financial/accounts/{accountId}/payments`), 2026-11-29:

| Offset | Duration | Span |
|---|---|---|
| 0 ms | 152 ms | `POST …/payments` → 201 |
| 25 ms | 126 ms | `CashFlow.ExternalPaymentService.AddPayment` (in memory) |
| 10,168 ms | 5,808 ms | `JsonStorage.Save` → `RemoteStorage.Upload` |
| 10,228 ms | 77 ms | `POST oauth2.googleapis.com/token` |
| 10,305 ms | 947 ms | `PATCH www.googleapis.com/upload/drive/v3/files/{id}` |
| 11,281 ms | 4,680 ms | `PUT www.googleapis.com/upload/drive/v3/files/{id}` |

The three Google calls all come from one SDK call, `service.Files.Update(...).Upload()` in `Integrations/GoogleDrive/GoogleDriveClient.cs` (`UploadFileContent`):

- **`POST …/token`**: swaps the refresh token for an access token (valid about 1 h). It only runs when the token has expired. Needed.
- **`PATCH …?uploadType=resumable`**: opens a resumable upload session. It sends no file content, just "replace file X with N bytes of JSON", and Drive returns a session URL. The Google .NET SDK's `Upload()` always uses the resumable protocol.
- **`PUT {session URL}`**: sends the whole file. This is where the time goes.

There is no file-lookup call because the Drive file id is cached after the first lookup (`_fileIdCache`, `ResolveFileId`).

## Timings across saves

Every `RemoteStorage.Upload` in Jaeger, 2026-11-27 to 2026-11-29 (13 saves):

| Save | Token POST | PATCH | PUT | Total upload |
|---|---|---|---|---|
| 11-27 13:31 | 64 ms | 602 ms | 3,980 ms | 4,748 ms |
| 11-28 07:31 | 62 ms | 613 ms | 4,481 ms | 5,238 ms |
| 11-28 07:33 | – | 575 ms | 4,232 ms | 4,847 ms |
| 11-28 07:35 | – | 617 ms | 4,399 ms | 5,021 ms |
| 11-28 07:40 | – | 578 ms | 4,373 ms | 4,960 ms |
| 11-28 07:40 | – | 568 ms | 4,348 ms | 4,928 ms |
| 11-28 07:41 | – | 548 ms | 3,890 ms | 4,453 ms |
| 11-28 07:42 | – | 633 ms | 3,901 ms | 4,540 ms |
| 11-28 09:56 | 79 ms | 634 ms | 4,284 ms | 5,022 ms |
| 11-28 09:56 | – | 561 ms | 4,346 ms | 4,928 ms |
| 11-28 09:57 | – | 554 ms | 4,033 ms | 4,598 ms |
| 11-28 10:05 | – | 691 ms | 4,701 ms | 5,404 ms |
| 11-29 11:48 | 77 ms | 947 ms | 4,680 ms | 5,797 ms |

- **PATCH** usually takes 550–690 ms, even for saves seconds apart with a cached token. It carries almost no data, so this is Drive's own work: it checks access, reads the file's metadata and creates the session. The 947 ms on 11-29 is an outlier. A new secure connection after a night idle may explain part of it, but other first saves of a session also refreshed the token and still took 602–634 ms, so it is most likely network or Drive variance.
- **PUT** takes 3.9–4.7 s every time. It grows with the file size.

## File size and compression, measured

`data/data-cashflow.json` on 2026-11-29:

| Format | Size |
|---|---|
| As stored (already minified, `WriteIndented` is off) | 4.97 MB |
| gzip (command line) | 0.63 MB |

.NET `GZipStream` on the same file, on the dev PC (one cold run, then the average of 5 warm runs):

| `CompressionLevel` | Size | Compress (cold / warm) | Decompress |
|---|---|---|---|
| `Fastest` | 0.87 MB | 13 / 8 ms | 22 ms |
| **`Optimal`** (default) | **0.56 MB** | **28 / 25 ms** | **3 ms** |
| `SmallestSize` | 0.59 MB | 48 / 49 ms | 3 ms |

- `Optimal` is the right level. It gave the smallest output, and `SmallestSize` was bigger and twice as slow on this data.
- Compressing costs about 25 ms per save, and unzipping at startup about 3 ms. The Docker container may be a little slower than the dev PC, still tens of ms.
- The upload would send about 11% of today's bytes.

## Options considered

### 1. Upload only what changed — not possible with one file

Drive has no partial-content update: every update replaces the whole file. Sending only changes would mean splitting the data into several Drive files (for example one per collection, or one per year of transactions) and uploading only the ones that changed. That would change the storage layer, the startup load, the import and migration tools and the parity check. It is only worth considering if the file keeps growing a lot after compression is in.

### 2. Store the file gzipped on Drive — recommended

- Drive keeps exactly the bytes it is sent and does not unzip uploads, so the file must be stored compressed (for example `data-cashflow.json.gz`), and the app unzips it when it loads.
- Expected effect: the PUT goes from about 4–4.7 s to under 1 s. This is estimated from the size, not measured. The startup download gets faster the same way.
- Consequences to cover in the PRD:
  - The file can no longer be opened directly in Drive. You download it and unzip it first.
  - Everything that reads or writes the Drive copy must handle the compressed format: import and migration tools under `Tools/`, the parity check, and any backup or restore steps in `README.md`.
  - A one-time conversion of the existing Drive file, plus a decision on how the switch happens. Options: a new file name, or detecting gzip by its leading bytes `1F 8B` so both formats load during the change-over.
  - Whether `LocalJson` (`data/`, `data/dev/`) stays plain JSON. Leaning yes, because those files are read and edited by hand.
  - Investment (`data-investment.json`) uses the same storage primitives. Decide whether it changes too or only CashFlow does.

### 3. Single-request simple upload — optional add-on

- Use Drive's simple upload (`uploadType=media`) instead of the resumable one, which removes the PATCH (about 0.6 s per save).
- The cost: an upload cut off halfway cannot resume and starts over. The save path already retries through `GoogleRetryPolicy`.
- Google suggests resumable uploads above 5 MB. After compression the file is about 0.6 MB, so simple upload fits.

With options 2 and 3 together, a background save to Drive should take about 1 s instead of about 5–6 s (estimated).

## Open questions for the PRD

- CashFlow only, or Investment too?
- File naming and change-over: a new `.gz` name, or the same name with format detection?
- Is simple upload (option 3) in scope, or only compression?
- How to measure the result: compare `RemoteStorage.Upload` and its `PUT` span in Jaeger before and after.

## Related

- Observability gap found at the same time: the traces do not record request bodies, and the `AddPayment` span's `entity.id` holds the account id with `entity.type = ExternalPayment`, while the new payment's id is not recorded anywhere. A separate improvement, not part of this one.
