# Known Issues Backlog

> **Closed and archived 2026-12-26.** Nothing here is open work. Every open or deferred item was
> checked against `main` that day:
> - Two items remain and are in `docs/pending/backlog-leftovers.md`: the manual Bitcoin price check
>   (P07) and a test for the TASA4 XIRR-with-credits figure (P34).
> - §5's reserve-bucket ~100% rule is met by Pots (P60 F09); its cross-process item and every WPF item
>   went with the WPF front end (ADR-002); `useAsyncResource` now serves 17 hooks and `useCrudResource` 9.
> - The text below is kept as written. Its paths predate the move of the source under `src/` and of
>   the PRDs under `docs/technical/prd/`, and this file was not in git before this date.

Originally compiled from the SDD discovery pass (see `docs/discovery-*.md` and `docs/baseline/`).

**Re-verified 2026-08-21 against commit `e3533739`.** Every item below was checked against source, not
inferred from the earlier discovery notes. Your inline `(...)` comments are preserved verbatim as
*"Your note"* lines, with the verified answer underneath. Open items carry file:line citations.

Outcome of the re-verification: **9 items closed**, **1 `(DONE)` mark reversed** (item 27, since fixed
in #515), **2 items narrowed**, **1 item reopened and enlarged** (item 5 — see §2.1), the rest stand as
written.

**Worked since:** #515 closed item 27, #516 closed item 31, #517 closed items 32 and 16, #518 closed
item 1, #524 closed item 2, #525 wired up coverage collection (was §4.8), and #526 closed item 28, and #531 + #537 closed item 23, and #540 closed the example-data defect. #549 closed §4's Presentation-layer boundary gap. #551 closed §4.4, the frontend types.ts contract-drift gap. #550 closed the flaky `IsTransactionsLoading` test (was §2.5). #552 closed §4.6, TypeScript strict mode. #553 closed §2.2, the WPF batch price-check abort. #556 closed §4.2 (not pursued) by generating `types.ts` from the OpenAPI contract instead of building the API-owned DTO/mapper layer. #559 closed §2.3, the WPF DataGrid `BasedOn` gaps and the "As of" parity gap. #561 closed §2.4, scoped to Active only.
#532, #533, #534 and #536 closed three of §4.6's four parts and correctly re-scoped the fourth.
#541 pinned the public API shape with an OpenAPI snapshot, closing the silent-wire-break risk behind
§4.2 without building the contract layer itself.
**#523 resolved §3 in full** — 196 of 225 unticked acceptance criteria verified and ticked across eight
PRDs, and it surfaced three new confirmed defects (§2.2-§2.4) that no amount of documentation work
would have found. A fourth candidate it raised — inconsistent bad-input handling on
`SummaryController` — was investigated on 2026-08-21 and **closed as not a defect**; see §1.

**Full re-verification pass, 2026-08-22.** Every remaining open item in §2, §3's decisions and §4 was
re-checked against current source (not against this file's prior text). All but one stood unchanged;
see each item for what was re-confirmed. §2.3's file:line citations were stale (pointing at the
pre-#537 monolithic `NavigationView.xaml`) and are now corrected to `PortfolioSummaryView.xaml`, where
the underlying defect — confirmed still present — actually lives today.

**Closed out 2026-08-23.** §2 and §4 both emptied out — the `GoogleFinancialSupport` layering
inversion (§4) and the two CI flakes it surfaced (§2.2, §2.3) all closed via #567–#573; the one
remaining defect (§2.1, the reserve-bucket ~100% rule) was postponed by decision rather than fixed,
and moved to §5 with its full scope preserved. Nothing in this file is open work; see Triage.

---

## 1. Resolved since the discovery pass

Kept rather than deleted, so a future discovery pass can see these were investigated and closed.

- **1. `DividendDataSourceAdapter` carries an unnecessary `exchange` parameter** — *fixed in #518.*
  `GetDividends` now takes only the ticker, across the interface, the adapter, the service call and both
  test doubles. `DividendLookupRequestDTO` keeps its `Exchange` — `GetDividendSummary` uses it for the
  price snapshot and echoes it in the response; only the data-source parameter was dead.
  *Left open deliberately:* `DividendService.cs:115` still requires `Exchange` to be non-blank, which
  `GetDividendHistory` no longer uses. Relaxing it is an API-contract change, and it is inert today —
  `DividendsController.cs:96` substitutes the configured default before the service sees a blank one, so
  the guard can only fire for a direct caller such as the WPF app. Not tracked as an open item — raise
  it only if you want the history path to stop asking for a value it ignores.

- **2. Card statement mark-paid/unmark-paid silently no-ops** — *fixed in #524.*
  > Your note: *"not only this but also, it should have an USER visual information that an error happen in the back end for everything, this in WPF and WEB"*

  Both branches now return a warning saying nothing changed, and **both front ends render it** — Web as
  `role="status"`, WPF as a line above the existing red error in `CardsGridView.xaml`. Warning and error
  are separate slots: a no-op is not a failure, and red teaches the user to ignore red.

  **Two things this file previously asserted were wrong, and the fix depended on both.**
  - *"The feedback channel is built — the fix is one warning string per branch, not new plumbing."*
    It was not. `CardStatementDTO.Warning` was populated server-side but read by nothing: Web discarded
    the response (`.then(() => dispatch(RETRY))`) and WPF never looked at it. Two more strings into a
    field no consumer reads would have changed nothing on screen.
  - *"WPF CashFlow ViewModels may have no error-surfacing path"* — inferred from `MessageBox` appearing
    only under `ViewModels/Investment/`. Backwards. WPF CashFlow binds an error property and already
    rendered `CardStatementError`; it was **Web** that had none — `useMonthly` had maintained a
    `listActionError` dispatched from four catch blocks that no component ever consumed, so a failed
    mark-paid, unmark, delete-expense or delete-income was swallowed in silence. That is now rendered too,
    and it was the more serious of the two defects.

- **3. Reserve bucket writes have no backup step** — *superseded, not unbuilt.*
  > Your note: *"I believe this was removed, later as now the store at Google drive is quick enough and if an error happen there is retry and finaly the user should be notified and need do again the changes"*

  Correct. `Financial.Shared.Infrastructure/Persistence/LocalJsonStorage.cs:39-52` now stages to
  `<file>.tmp` and `File.Move(..., overwrite: true)` — an atomic rename, so the half-written-file failure
  a backup guarded against can no longer occur. Retry exists (`Resilience/TransientRetryPolicy.cs`), and
  failure reaches the user via `Sync/SyncStatus.cs` → `SyncStatusBanner` (Web) / `SyncStatusIndicator` (WPF).
  *Follow-up done in #523:* the AC at
  `docs/technical/prd/P28-prd-reserve-bucket-entity/prd-reserve-bucket-entity.md:315` is now annotated as superseded
  rather than left unticked.

- **4. `data-cashflow.example.json` is missing its `ReserveBuckets` seed data** — *not an issue.*
  > Your note: *"this is a example file and is not necessary, it is supposed to be empty"*

  Accepted — closing it. `data/data-cashflow.example.json:11` is `"ReserveBuckets": []` by design: the tracked
  file is a shape template, not a working dataset, and every other collection in it is empty too. The
  consequence is worth stating once so it doesn't get re-raised: a fresh copy cannot post an income split
  until buckets are seeded, because `ReserveService.PostIncomeSplitAsync` throws
  `"No reserve bucket is currently active."` on an empty list. That is setup, not a defect —
  and §2.1 would give it a real UI.

- **6. WPF Credits Analysis (P03) missing entirely** — *the original finding was a bad grep.*
  > Your note: *"I looked this at the Asset Summary and both match for me WEB and WPF match, check it again"*

  Correct — WPF has it. All five columns are in `Financial.App/Components/NavigationView.xaml`
  (`:742` Credits, `:759` Month, `:764` %, `:769` Est. Annual — and again at `:1029-1056` for the historic
  grid); the footer at `:811` / `:1099` binds `AssetDetails.FooterEstimatedAnnualCreditsDisplay`
  (`ViewModels/Investment/AssetDetailsViewModel.cs:297,467-469`); the row fields are on
  `ViewModels/Investment/PortfolioAssetSummaryRowViewModel.cs:39-73`. The discovery pass searched for the
  DTO field names and missed the `Display*`-prefixed WPF properties inside `Components/`.
  P03's 13 F03 checkboxes were verified individually and ticked in #523; the PRD is now 42/42 — see §3.

- **7. Wife's-income tithe-first reserve split** — *by design.*
  > Your note: *"That is correct, because as I'm doing manual entry for now, I use the value after remove the tithe"*

  Correct. `ReserveService.PostIncomeSplitAsync` splits `request.Amount` verbatim across active buckets by
  `SplitPercentage`; there is no tithe deduction anywhere in the path, and none is wanted while entry is manual.

- **13. GoogleDrive-backed storage test coverage unknown** — *covered.*
  `Tests/Financial.Shared.Infrastructure.Tests/Persistence/GoogleDriveJsonStorageTests.cs` and
  `DebouncedJsonStorageTests.cs` both exist. (One caveat on the latter — resolved, see §1 item 31.)

- **17. Near-zero Application-layer logging** — *shipped; your note is now stale.*
  > Your note: *"Urgent need to add logs, and also islote logs from the app, like the observability."*

  Both halves are done. 25 services across the two contexts inject `ILogger` (all 17 in
  `Financial.CashFlow.Application/Services/`, 8 in `Financial.Investment.Application/Services/`), and both
  Application `.csproj`s reference `Microsoft.Extensions.Logging.Abstractions` 10.0.9. Isolated observability
  landed too: `ITelemetryTracer` in `Financial.Shared.Abstractions`, the vendor SDK confined to
  `Integrations/Observability`, enforced by `Tests/Financial.Architecture.Tests/ObservabilityIsolationRuleTests.cs`,
  with `Tests/Financial.Observability.Tests` and `docker-compose.observability.yml`.

- **22. Two independent XIRR implementations** — resolved earlier: `xirr.ts` deleted, the portfolio grid
  solves each row through `POST /xirr/calculate` (P34 F03).

- **27. Test package-version drift** — *fixed in #515.*
  > Your note: *"(DONE)"* — was **not** done at the time of the review; it is now.

  `Financial.Investment.Infrastructure.Tests` was the last project on the older xunit generation.
  Now on xunit 2.9.3 / runner 3.1.4 / coverlet 6.0.4, with the redundant `xunit.extensibility.core`
  dropped and the package block made identical to `Financial.CashFlow.Infrastructure.Tests`.
  Same 267 passed / 5 skipped before and after, so the bump changed no behaviour.

- **31. `DebouncedJsonStorageTests` timing-sensitive tests** — *fixed in #516.*
  Root cause was upstream of the tests: `DebouncedJsonStorage` accepted a `TimeProvider` but used it
  only for the `LastSuccessfulSaveUtc` stamp, so the debounce itself ran on the wall clock and the
  tests had no way to control the one thing they asserted on. The wait now runs on the injected
  provider (inert in production — `JsonStorageFactory` passes none, so it is `TimeProvider.System`)
  and both tests step a controllable clock. Both rewrites were mutation-checked against a broken
  implementation; suite run 5x with no flake.

- **32. P34 acceptance criteria left unmet, and 16. exception-handling asymmetry** — *both fixed in #517.*
  - (a) A failed price save left the entry in memory, where the next successful save would have written
    out a price the failed one never recorded. `Asset.RestorePrice` is now the undo half of `SetPrice`
    and `PriceService` reverts on failure, matching the compensating-write shape CashFlow already used.
  - (b) An unsupported asset class returned 500; it is now 422 via `UnsupportedAssetClassException`,
    Investment's first custom exception. Needed **no front-end change** — both UIs already render the
    price error they are handed, so the status code was the whole gap. This also retires item 16: the
    remaining asymmetry was that Investment had no custom exception type and nothing mapped its one
    Investment-specific condition. Both are now true.
  - (c) A negative derived fee is still floored — correctly, it would corrupt Realized Gain/Loss — but the
    import now reports the row through the operator log `GenerateAsync` already threaded down. Needed **no
    logging dependency** in Domain or in `Integrations/GoogleFinancialSupport`.

  Review feedback on the way through moved the derivation into `Domain/Rules/TransactionFeeCalculator`
  (`RecoverFee`), deleted `Transaction.CreateFromTotal`, and moved the fee floor into the constructor so
  `Create` and `CreateWithId` enforce it too — they did not before.

- **`SummaryController` answers bad input inconsistently** — *investigated 2026-08-21; not a defect.*
  Raised as §4.10 out of the #523 verification pass, on the reading that
  `/summary/broker/{brokerName}` and `/summary/portfolio/{...}` return 200 with an all-zero DTO for a
  whitespace name while `/summary/.../assets` and `/summary/broker/{...}/breakdown` return 400. Probed
  against the running API before writing any fix: **all four already return 400**, with an identical
  `ProblemDetails` body naming the offending parameter. So does `/transactions/broker/{brokerName}`.
  There is no asymmetry, and the `[ProducesResponseType(400)]` attributes on the two summary endpoints
  were accurate all along.

  The 400 comes from the framework, not from any controller code: `Financial.Api.csproj:5` sets
  `<Nullable>enable</Nullable>`, so `[ApiController]` gives every non-nullable route parameter an
  implicit `[Required]`; `RequiredAttribute` trims strings, so `" "` fails it; and with no
  `SuppressModelStateInvalidFilter` anywhere, the automatic 400 filter runs before the action does.

  Where the original reading went wrong: the 200-with-zeros behaviour is real, but it belongs to
  `ISummaryService`, not to the HTTP endpoint — and that distinction matters, because `Financial.App`
  calls the service directly rather than over HTTP
  (`ViewModels/Investment/MainNavigationViewModelBase.cs:291,307`). Two layers, conflated.

  *Left deliberately unchanged, with the reasoning recorded so it is not re-raised:* six explicit
  `IsNullOrWhiteSpace` guards are unreachable dead code — `SummaryController` ×2 (on the assets and
  breakdown endpoints), `TransactionsController` ×2, `DividendsController` ×2 — all on non-nullable
  route parameters. Mutation-checked: with the guards removed the existing
  `Returns400ForWhitespace…` tests still pass, because they exercise the framework rather than the
  guard. They are cheap insurance against a parameter later turning nullable, and deleting them would
  couple correctness to an implicit framework default that is invisible at the call site — so they
  stay. Note `AssetPricesController.cs:50` is **not** in that list: its `ticker` is
  `[FromQuery] string?`, nullable, so no implicit `Required` applies and that guard is load-bearing.

- **`coverlet.runsettings` appears unreferenced by CI** — *resolved in #525.*
  > Your note: *"why I need this file, and why should be on the CI?"*

  Answered by wiring it up rather than deleting it, after you picked that over the alternative. The file
  really was inert: `build.yml` never passed `--settings`, and it is **not** registered as a Visual Studio
  solution-wide runsettings file either (nothing in the `.vs` caches references it, and
  `coverlet.runsettings` is not the `.runsettings` name VS auto-detects), so it was not quietly serving
  local IDE runs. All 12 test projects already referenced `coverlet.collector`, so collection was one
  flag away.

  The test step now passes `--settings coverlet.runsettings`. That alone turns collection on, because the
  file declares the `XPlat code coverage` collector itself — so there is **no** `--collect "XPlat Code
  Coverage"` argument, and therefore no space-containing argument to get wrong on the PowerShell-hosted
  Windows runner. It also makes the runsettings file the single source of truth for what is excluded.
  A second step merges the 12 Cobertura reports with ReportGenerator (installed to a local `--tool-path`
  and invoked by path, so it does not depend on `PATH` refreshing mid-session) and appends the summary to
  the run's step summary. No threshold is enforced; a drop never fails the build.

  Verified on the runner, not just locally: 12 coverage files collected, report written, all four checks
  green, `build-and-test` 2m30s → 2m47s. Baseline at the time of merge: **15 assemblies, 81.1% line
  coverage**, with zero `obj/**` entries surviving the exclusion.

  `CLAUDE.md` stated the `obj/**` exclusion as settled fact when it applied to nothing; it now describes
  what CI does and how to reproduce it locally. `docs/baseline/11-testing.md:28` and
  `docs/discovery-architecture.md:133,205` still record this as UNKNOWN and were **deliberately left
  alone** — they are point-in-time snapshots and were accurate when written.

- **28. Diagnostic/health-check gaps** — *fixed in #526.*
  > Your note: *"need improve"*

  `/health` now reports each context's storage provider, sync state, last error and last successful
  save, read from the `ISyncStatusProvider` the repositories already track. It stays **200 whenever the
  process is serving**: CI polls it in a boot loop and a container healthcheck would too, so failing it
  on a dependency would invite an orchestrator to restart the container over an outage a restart cannot
  fix — and startup re-reads from the same failing storage, so the restart is the worst available move.

  **The backlog's premise was wrong on the probe.** It asked for a check of "JSON-file readability or
  Google Drive reachability". The document is read once at startup and held in memory, so a fresh read
  proves nothing about whether *writes* are landing, and a Drive round-trip would put a network call on
  every probe. The signal that matters already existed in `SyncStatus`.

  **`/config/repository` was deleted, not fixed.** Reviewing the redacted version, you judged it a
  security problem: its only guard was `ASPNETCORE_ENVIRONMENT`, a runtime setting that can be wrong and
  which `docker-compose.yml` sets to `Development`, so starting the app that way published the real
  data-file path on a port with no authentication. Removing it is the only protection that does not
  depend on a setting being right. Verified gone in both environments.

  *Correction on the record:* an earlier commit on that branch also switched `docker-compose.yml` to
  `Production`, on my assumption that it was the deployment. It is the local compose; the change was
  reverted and the reasoning that leaned on it withdrawn.

  *Left undecided:* with the **LocalJson** provider — what `docker-compose.yml` uses — `sync` reads
  `Idle` and the timestamps stay null permanently, because only `DebouncedJsonStorage` implements
  `ISyncStatusProvider` (`JsonStorageFactory.CreateLocal` returns a bare `LocalJsonStorage`). So on a
  local-provider install only `provider` carries information; the sync fields activate on Google Drive.
  Options if it matters: drop the sync fields, or make `LocalJsonStorage` report real status — local
  writes can genuinely fail on permissions or a full disk.

- **Web frontend inconsistencies (was §4.6)** — *three of four resolved across #532, #533, #534 and #536.*
  > Your note: *"investigate this deep, and if is the case need to change"*

  All four were real. Three are fixed; the fourth was mis-scoped and now stands corrected at §4.6.
  Two of the original descriptions were also wrong on the numbers, found while fixing them: the
  `window.confirm` bullet said 6 hooks and it was **7** (`useTransactions.ts:405` was missed), and the
  co-location bullet described the inline set as hooks + api when it also included `utils/` ×4 and
  `App.test.tsx` — 29 files, not 24.

  - **Duplicate route list — fixed in #532.** The route list moved to `navigation/routes.tsx` as
    `PAGE_ROUTES` so a test can import it (`main.tsx` cannot be imported — it calls `createRoot().render()`
    at module load), and `navigation/__tests__/routes.test.ts` asserts it agrees with `NAV_TREE` in both
    directions. Deriving the routes from `NAV_TREE` was the other option and was **not** taken: a route
    still needs its component, so deriving needs a route-to-component registry and moves the duplication
    rather than removing it.
  - **`window.confirm` in data hooks — fixed in #533 and #536.** All nine call sites across seven hooks
    now live in the page or component that owns the hook, matching the four places that already did it
    that way. `grep window.confirm src/hooks/*.ts` returns nothing.
    #536 was separated deliberately: `useReserva`'s was not a pre-check but an asynchronous
    continuation — the server answers 409, the user is asked, the request replays with `confirmed: true`.
    It became a `ConfirmProceed` callback passed to `submitWithdrawal`, so the requirement is visible in
    the type. The user sees the same native prompt with the same wording either way.
  - **Test co-location — fixed in #534.** All 29 inline tests moved into `__tests__` folders, the smaller
    set and the one disagreeing with the majority. Pure renames plus one line per import; same test count
    before and after.

  *Process note:* in all three, the cancel-path coverage was **relocated rather than deleted**. Removing a
  hook's `confirm` would have silently taken its "does nothing when cancelled" tests with it, so those
  moved to the pages and components where the behaviour now lives, and three test files stopped stubbing a
  browser global entirely — which was the point of the item.

- **23. WPF folder-structure inconsistencies** — *fixed in #531 and #537.*
  > Your note: *"Update Investments to follow CashFlow structure"*

  Investment now sits the way CashFlow already did. #531 moved the four dialogs — `CreditDialog`,
  `PriceDialog`, `TransactionDialog`, `MoveAssetDialog` — from the project root into
  `Views/Investment` under the `Views.Investment` namespace, as pure renames. #537 split
  `NavigationView.xaml` from **1,950 lines to 209**, one view per tab: `PortfolioSummaryView` (975),
  `CreditsView` (357), `TransactionsView` (313), `PriceHistoryView` (145). The project root is now
  just `App.xaml` and `MainWindow.xaml`.

  *How the split was made safe*, since `Financial.Presentation.Tests` covers view models and not XAML:
  whitespace-normalising the original tab region against the four new files gave **1,696 identical
  lines on both sides, in the same order** — re-indented and nothing else. Checked beforehand that none
  of the 17 `RelativeSource` bindings use `AncestorType=UserControl`, so none re-point at a new
  ancestor. The build caught the one thing markup cannot carry, two plot `SizeChanged` handlers, which
  moved to the views that raise them. The app was then published and launched against a temp copy of
  the example data: `MainWindow.xaml.cs:44-45` builds both `NavigationView` instances eagerly, so
  startup parses and instantiates all four new views.

  *Not done, and not in the item:* the dialogs stay `Window`s. CashFlow has no dialogs because its
  forms are hosted inline as UserControls — a UX difference rather than a structural one, and
  converting them is a feature, not a folder move.

  *Also still true:* `ViewModels/CashFlow/` mixes view models, row/DTO models and static `*Validation`
  classes in one flat folder, and `MainNavigationViewModelBase` remains Investment-only. Neither is
  what your note asked for — both are CashFlow-side or naming concerns — so they were left alone.

- **`data/data-investment.example.json` could not be loaded** — *fixed in #540.* (Raised 2026-08-21
  during this pass, not from the original discovery.)

  `"Country": ""` on the Bitcoin asset, against a `CountryCode` with no empty member, so
  deserialization threw and the host never started. README lines 14-15 tell a new install to copy that
  file, so following the documented first-run path produced a crash.

  **The one character mattered less than why nothing caught it.** Every test seeds from
  `TestData/data.test.json` and CI seeds its own fixture, so no test in the suite had ever read the
  example files - they could rot indefinitely and stay green, and this one did. It surfaced only
  because a published build was hand-booted while verifying #526.

  Both examples are now linked into their context's Infrastructure test project and loaded through the
  real serializer, so the same rot cannot happen silently again. The Investment one also asserts it
  still holds a worked example rather than an empty shell, since an empty document deserializes fine
  and proves nothing. CashFlow's example was checked at the same time and was already valid; it stays
  an empty shell by design.

- **29. `/api/v1/` versioning is cosmetic** — *fixed.*
  > Your note: *"(DONE)"* — **confirmed correct.**

  `Financial.Api/Program.cs:29-48` uses real `Asp.Versioning`: `AddApiVersioning`, `DefaultApiVersion(1,0)`,
  `ReportApiVersions`, `UrlSegmentApiVersionReader`, `SubstituteApiVersionInUrl`.

- **30. Unsynchronised save during parallel price fetches** — *fixed by #510–#514.*
  `InvestmentJsonRepository.ApplyAndSaveAsync` (`:48-73`) holds `_writeGate` (`SemaphoreSlim(1,1)`) across
  mutate → serialize → write, releasing in a `finally`. Combined with `LocalJsonStorage`'s atomic staged
  write, both halves of the original finding are gone.

- **`Financial.Architecture.Tests` doesn't enforce Presentation-layer boundaries** — *fixed in #549.*
  > Your note: *"??? API and APP can access any layer? is this an issue?"*

  Added `PresentationDependencyRuleTests`, pinning `Financial.Api` and `Financial.App` each to an
  explicit allowlist of the `Financial.*` assemblies they may reference — the same reflection-based
  pattern the other five rule files already use. `Financial.Architecture.Tests` now targets
  `net10.0-windows`/`UseWPF` (matching `Financial.Presentation.Tests`) so it can `Assembly.Load` both
  composition roots; it already ran in both the `backend` and `wpf` CI jobs before this change, so
  nothing shifted there.

  **Scoped as an allowlist, not a "no Domain access" rule, because the stricter version isn't true
  today.** Both composition roots already reference Domain directly and legitimately in several
  places: `AssetPricesController.cs:55` parses `GlobalAssetClass` straight from a query string,
  `DomainExceptionMappingMiddleware.cs:3` maps `Financial.Investment.Domain.Exceptions` to HTTP, and
  `Financial.App`'s `ExpenseFormValidation.cs:1` reaches `Expense.MinRoundUpAmount`/`MaxRoundUpAmount`
  for form validation, and the WPF ViewModels use Investment enums pervasively for filtering/display.
  A blanket "Presentation must never reference Domain" rule would have failed on all of these
  immediately, contradicting this item's own "no current violation was found." The allowlist instead
  catches the thing actually missing: an unreviewed *new* project reference slipping into either
  composition root unnoticed.

- **4. Frontend API types are hand-written with no codegen** — *fixed in #551.*
  > Your note: *"I believe this has been mentioned before, but a way to automate or protect the drift it is important"*

  `Financial.Web/src/api/contractDrift.ts` + `src/api/__tests__/contractDrift.test.ts` now fail `npm test`
  (already wired into the `web` CI job, and `detect-changes.sh` already routes both
  `Tests/Financial.Api.Tests/*` — the OpenAPI snapshot — and `Financial.*.Application/DTOs/*` changes to
  that job) whenever `types.ts` and the committed OpenAPI snapshot disagree on a type's fields. It matches
  each OpenAPI schema to its `types.ts` counterpart by name, tolerating the DTO-suffix and word-order
  differences already present in this codebase (schema `ExpenseCreateDTO` vs `CreateExpenseDto`), and
  reports any field only one side declares.

  **Not full codegen** — no dependency added, `types.ts` stays hand-written. #541's `OpenApiContractTests`
  already pins the backend's shape; this closes the gap next to it — the silent case where the snapshot is
  correctly regenerated but the matching `types.ts` edit is forgotten, which previously passed CI and broke
  only at runtime.

  Running it against the real snapshot surfaced two pre-existing gaps: `BankDTO.openingBalance` /
  `openingBalanceDate` and `DividendSummaryDTO.history` were never mirrored into `types.ts`. Fixed both
  (neither is consumed by any page today — `DividendCheckPage` fetches history through a separate endpoint —
  so this was a type-accuracy fix, not new UI) so the check starts from a clean baseline.

  §4.2 (API-owned DTO/contract layer, full codegen) stays open — that was the longer-term fix this item
  used to be paired with; this closes only the cheaper protective step called out under it.

- **2. No API-owned DTO/contract layer** — *closed as not pursued; #556 closed the risk behind it instead.*
  > Your note: *"This needs to be implemented and have tests to support this"*

  The literal thing this item asked for — controllers returning API-owned contract types through
  hand-written mappers instead of Application DTOs directly — was never built. It was measured before
  this decision, not guessed at: 30 controllers return 38 distinct DTO types directly, and there are 83
  DTO type declarations in total across both bounded contexts. An API-owned mirror means all 83 plus
  mappers plus tests — hundreds of files and a permanently doubled DTO surface. That is still a PRD
  against CLAUDE.md's *right-sized, not over-engineered* invariant for a single-user app, not a task.

  What changed is that the two risks this item existed to guard against are now both closed by other
  means. #541 closed the silent-drift risk (a reshape now fails `OpenApiContractTests`, naming it).
  #556 closed the one that kept this item open after #551 — `Financial.Web/src/api/types.ts` is now
  generated from the OpenAPI contract (`src/api/generated/openapi.ts`, via `openapi-typescript`) rather
  than hand-maintained, so `contractDrift.test.ts`'s job (catching a forgotten manual edit) no longer
  exists to do — it was deleted, replaced by a freshness check on the generated file. Between the two,
  a DTO reshape can no longer break `Financial.Web` unnoticed, and keeping `types.ts` in sync no longer
  depends on a human remembering to.

  Application DTOs still cross the wire directly — that part of the original finding is accurate and
  permanent absent the full layer. Decided (2026-08-22) not to build it: the layer's remaining benefit
  over what's already shipped is decoupling Application's internal shape from the public contract, which
  matters for independent API versioning or multiple external consumers, neither of which applies here —
  this API has exactly one consumer (this repo's own two front ends), and everything closed above already
  answers "will a change silently break `Financial.Web`."

- **`LoadBrokerTransactions_SetsIsTransactionsLoadingTrue_Synchronously` flakes in CI** — *fixed in #550.*

  `LoadBrokerTransactions` fires its work via `Task.Run`, and the shared `StubTransactionQueryService`
  returns instantly, so whether `IsTransactionsLoading` was still `true` when the test's un-awaited
  assertion ran was a genuine race between the calling thread and the thread-pool worker. Fixed the
  same way the sibling `LoadBrokerBreakdown_SetsIsBreakdownLoadingTrue_Synchronously` test already
  handled this: a `BlockingTransactionQueryService` stub blocks on a bounded `SemaphoreSlim` so the
  background work reliably outlasts the synchronous assertion. Re-run 5x in isolation after the fix —
  stable, ~40ms each. Grepped for the sibling pattern per this item's own note: the view model's other
  two loading flags (`IsBreakdownLoading`, and the per-row `IsLoadingPrice` used by
  `NeverResolvingPriceService`) already used this blocking-stub pattern; this was the one remaining
  instance.

- **6. No TypeScript `strict` mode** — *fixed in #552.*
  > Your note: *"why I need this?"*

  Added `"strict": true` to `tsconfig.app.json` and `tsconfig.node.json`. This item had been estimated
  as "a one-off migration with real churn across ~25 hooks" — it wasn't. `tsc -b`, `vitest run` (1006
  tests, 72 files) and `eslint` all passed clean with no source changes anywhere; the codebase's
  existing typing discipline already satisfied everything `strict` turns on (`strictNullChecks`,
  `noImplicitAny`, `strictFunctionTypes`, `strictPropertyInitialization`, etc.). Verified from a clean
  `.tmp` build-info cache, not an incremental one, so nothing was skipped.

- **2. The WPF batch price check aborts the whole run on the first asset that fails** — *fixed in #553.*
  `try`/`catch` wrapped the entire fetch loop in `AssetPriceFetchViewModel.FetchAsync`; moved it inside
  the loop, matching `CurrentValuesPage.tsx` (the web equivalent), which already handled this correctly.
  `Results` now holds a new `AssetPriceFetchResult` (Ticker/Name/Price/Error) instead of the raw
  `AssetPriceDTO` — the DTO has no field for a per-asset error, and adding one would be an API-contract
  change for what's a WPF-only display concern. `AssetPriceView.xaml` gained a "Status" column, shown
  in red when a row failed. The outer `try`/`catch` around the whole method is unchanged — it still
  catches genuinely unexpected setup failures (e.g. building the asset list itself), separate from a
  single asset's fetch failing.

  Mutation-checked: reverted the per-asset `try`/`catch` and confirmed the two new tests
  (`FetchAsync_OneAssetFails_StillFetchesEveryRemainingAsset`,
  `FetchAsync_OneAssetFails_AddsAnErrorRowInsteadOfAbortingTheRun`) fail without the fix, before
  restoring it.

- **3. Four WPF DataGrid column styles silently drop the shared style because they omit `BasedOn`** —
  *fixed in #559.*

  Added `BasedOn="{StaticResource {x:Type DataGridCell}}"` / `{x:Type DataGridColumnHeader}"` to the
  Credits column's `CellStyle`/`HeaderStyle` in both `Views/Investment/PortfolioSummaryView.xaml` grids
  (active and historic), so the group-separator border now layers on top of the shared implicit style
  instead of replacing it.

  Both smaller instances noted alongside it fixed in the same PR:
  - `DividendCheckView.xaml.cs`'s auto-generated-column styles are now built via
    `new Style(typeof(TextBlock), <shared style>)` — the code-behind equivalent of markup's `BasedOn` —
    against `NumericColumnTextStyle`/`PlainColumnTextStyle`, picking up the shared padding and only
    adding what each column genuinely needs on top (`FontWeight`/`Foreground` for the numeric one).
  - `AssetPriceView.xaml`'s Ticker/Name columns now reference `BasedOn="{StaticResource PlainColumnTextStyle}"`
    instead of inlining `VerticalAlignment=Center`, matching how the same file's Price column already
    correctly derives from `NumericColumnTextStyle`.
  - `TodayInfoTracker.FormatAsOf`'s no-date fallback changed from `string.Empty` to an em dash, matching
    the web's `formatAsOf` (`AssetSummaryTab.tsx`). Mutation-checked: reverted the fallback and confirmed
    the new test fails on the exact string, before restoring it.

- **4. Broker and portfolio totals no longer exclude assets with `Quantity == 0`** — *fixed in #561.*
  > Your call (2026-08-22): restore the filter — a closed position should describe live capital, not
  > inflate it.

  `SummaryService.Aggregate` now takes `InvestmentScope` explicitly and applies
  `.Where(a => a.Quantity != 0)` only when `scope == InvestmentScope.Active`. The filter is **not**
  unconditional: every asset under Historic scope has `Quantity == 0` by definition — that's what makes
  a position historic — so applying it there would have zeroed out every Historic broker/portfolio
  total. Mirrors the scope-conditional pattern `BrokerBreakdownService.GetBrokerBreakdown` already used
  (`CalculateNetInvested` vs `CalculateGrossBought` by scope).

  The two tests that pinned the old "sum everything, scope purity comes from the repository" behaviour
  (`GetBrokerSummary_IncludesEveryAssetInScope_ScopePurityComesFromRepository`, portfolio twin) were
  renamed and updated to assert the Active-scope exclusion; two new tests assert the opposite for
  Historic scope. Mutation-checked: made the filter unconditional and confirmed both new Historic tests
  fail with totals collapsing to zero, before restoring the scope-conditional fix.

  Restores P04 F01's acceptance criterion, left unticked during the #523 verification pass as
  superseded by the Active/Historic scope model; the PRD's verification note now documents the
  Active-only scope explicitly, since the original criterion predates that model.

- **`GoogleFinancialSupport` layering inversion** — *closed 2026-08-23 across five PRs.*
  > Your note: *"Possible here will be use the new project, the Financial.Shared.Abstractions"*

  The original finding was that an `Integrations/` project claimed the namespace
  `Financial.Investment.Infrastructure.Integrations.GoogleFinancialSupport` and referenced Investment
  Domain **+** Application **+** Infrastructure while being wired into both composition roots.

  It closed in stages, and the sequence matters because each step exposed the next:
  - **P35** (#554–#566) moved the shared contracts it implements into `Financial.Shared.Abstractions`,
    declared that dependency explicitly (F09), and made the isolation mechanical (F10). P35 deliberately
    left the inversion itself alone — F09's spec records rejecting the wider audit as out of scope.
  - **#567** removed a phantom `Financial.Investment.Application` reference — no source file used it,
    proven by the absence of any emitted metadata reference rather than by a green build (project
    references are transitive, so the build proves nothing on its own).
  - **#568** renamed both `Integrations/` projects to `Financial.Integrations.*` and gave each its own
    test project, taking their tests out of `Financial.Investment.Infrastructure.Tests`.
  - **#569** de-Googled the shared storage layer: `CreateGoogleDrive` → `CreateRemote`,
    `GoogleDriveJsonStorage`/`GoogleDriveStorageFactory` → `RemoteJsonStorage`/`RemoteStorageFactory`.
    `Financial.Shared.*` now contains no occurrence of the word Google.
  - **#570** split the project into `Integrations/{GoogleCore,GoogleDrive,GoogleSheets}` — none of which
    emits a reference to any Investment assembly — and moved the spreadsheet importer out to
    `Tools/InvestmentSpreadsheetImport`.

  **The concrete payoff, beyond tidiness.** `Financial.Api` and `Financial.App` had been shipping
  `Google.Apis.Sheets.v4.dll` despite never reading a spreadsheet, because the importer lived in
  `Financial.Investment.Infrastructure`, which both reference. They now carry Drive and auth only. A
  second cloud file provider is now a `OneDriveFileClientFactory : IRemoteFileClientFactory` in its own
  `Integrations/` project, one enum value, one switch arm, and one registration line per composition
  root — with nothing changing in the shared layer.

  **Three traps caught during the work, worth remembering:**
  1. `AssetClassifications.json` is an `EmbeddedResource` whose manifest name derives from `RootNamespace`,
     and `AssetClassificationLookup` hardcodes that string. It broke on all three relocations and was
     mutation-checked each time.
  2. `Financial.Integrations.Google.Core` would have created a `Financial.Integrations.Google` namespace
     segment shadowing the Google SDK's own `Google` namespace — hence `GoogleCore`/`GoogleDrive`/
     `GoogleSheets` with no extra dot, and `SpreadsheetImport` rather than `Integrations/GoogleSheets`
     on the Investment side.
  3. `Financial.Investment.Infrastructure.csproj` carried a dead `<Compile Remove="Integrations\**\*.cs" />`
     from the P11 restructure (`ca9700d3`) that would have silently excluded the moved files.

  Deliberately **not** done, and still the right call: the provider enums keep their `GoogleDriveJson`
  value (adding a provider is one enum value and one switch arm in two factories — a registry would be
  over-engineering for a single-user install), and the Application config property names
  (`GoogleDriveCredentialsPath`/`GoogleDriveFilePath`) stay, since they bind to `appsettings` keys and
  renaming them is a config-breaking change to schedule separately. **That config rename is the only
  remaining Google leak outside the `Integrations/` and `Tools/` projects.**

---

- **`MoveAssetDialog.test.tsx` flaked in CI** — *fixed in #572.*
  It failed once on #570 with `destinationPortfolioName` `"ISA"` where `"SIPP"` was expected, then passed
  on re-run. Root cause was in the test, not the dialog: `MoveAssetDialog` paints its destination
  `<select>` on the first frame — empty and disabled — and fills it only when `getNavigationTree`
  resolves, so `waitFor(getByRole('combobox'))` resolved immediately and proved nothing. Firing a change
  to an option that had not rendered is a silent no-op in jsdom, leaving the derived default
  `destinations[0]`.

  All 14 sites waited that way; the two that already waited on the *options* were the only ones that
  could never flake, so the safe pattern was in the file already and just applied inconsistently. They
  now share one `waitForDestinations()` helper carrying the explanation, so the next test copies the
  safe version.

  Verified the fix bites rather than trusting a green run: delaying `getNavigationTree` by 20 ms makes
  the old wait fail deterministically on the exact test that flaked, and the helper pass.

- **`openapiFreshness.test.ts` failed on every Windows checkout** — *fixed in #573.*
  Not drift, and no branch's doing: git stores `openapi.ts` with LF and checks it out as CRLF wherever
  `core.autocrlf` is on (the Windows default), while `openapi-typescript` always writes LF, so the
  byte comparison saw a diff made entirely of `\r`. CI runs on Ubuntu, checks out LF, and passed — which
  is why it went unnoticed.

  Both sides are now normalised to LF before comparing. Line endings in a generated, committed artifact
  carry no signal: the blob in git is LF regardless of platform, so what the working tree holds is a
  local checkout artifact, not repository content, and never something `npm run generate-api-types`
  would fix. The `.gitattributes` `eol=lf` alternative was rejected — it fixes the working tree rather
  than the comparison, adds nothing once the test compares content, and does nothing for an existing
  clone until the file is re-checked-out.

  Mutation-checked so the normalisation could not quietly neuter the test: renaming a schema in the
  committed `openapi.ts` still fails it with the "run `npm run generate-api-types`" guidance.

  **A full local `npm test` on Windows now passes — 72 files, 1000 tests**, where it had always reported
  one failure unrelated to the work in hand. That mattered beyond the one red test: a permanently-red
  suite trains you to skim past failures, which is the condition that let the `MoveAssetDialog` flake
  reach CI unnoticed.

## 2. Open — confirmed defects

**Empty.** The one item that stood here — the server-side ~100% split-percentage rule — is postponed,
not fixed; see §5. Nothing else in this section was ever reopened after the 2026-08-22 re-verification
pass.

## 3. Resolved — documentation hygiene

**Done in #523 (merged 2026-08-21).** All 225 unticked criteria across the eight PRDs below were
verified one by one against the code and tests they claim — you chose per-AC verification over
bulk-ticking. **196 were ticked.** Each PRD gained a dated *Verification note* at the end of its
Section 9 citing the evidence for every tick and the reason for every non-tick, so a future discovery
pass sees the working rather than the bare checkbox.

| PRD | Before | After | Left unticked |
|---|---|---|---|
| P03 Portfolio Credits Analysis | 29 / 42 | **42 / 42** | — |
| P04 Broker-level view improvements | 0 / 73 | **71 / 73** | 2 superseded |
| P05 WPF DataGrid visual consistency | 0 / 11 | **4 / 11** | 4 deviations (now §2.3), 3 visual-only |
| P06 Web DataGrid visual consistency | 0 / 10 | **10 / 10** | — |
| P07 Cryptocurrency asset type | 0 / 29 | **24 / 29** | 4 need a live run, 1 never built |
| P08 Asset snapshot fetch strategy | 0 / 21 | **16 / 21** | 5 superseded |
| P09 BR Bond price fetching | 7 / 20 | **19 / 20** | 1 superseded |
| P34 Investment return / price accuracy | 0 / 55 | **53 / 55** | 1 unpinned figure, 1 defect (now §2.2) |

**Superseded ACs — marked in place, with the replacing mechanism cited.** These no longer read as
missing work:

- **P08 ×5** — the fetcher interface moved to Infrastructure (P09); `StandardAssetPriceFetcher.Supports`
  became the allow-list `{ Unknown, Equity, RealEstate, Fund, ETF }`; the standard fetcher now routes
  through `FallbackFinanceService` (Google → Yahoo); Bond got its own fetcher (P09); and the
  unsupported-class fallback became `UnsupportedAssetClassException` (#517).
- **P09 ×1** — the same allow-list narrowing, so Cash/Pension/Other/PrivateCredit dispatch to no
  fetcher by design.
- **P21 ×3** — the top-level tab strip was replaced by P23's sidebar. `Financial.App/Navigation/NavTree.cs:30-35`
  still declares the same six CashFlow destinations in the same order, as sidebar children.
- **P28 ×1** — the pre-write backup, superseded by the atomic staged write (`LocalJsonStorage.cs:39-52`),
  see §1. P28's *split-percentage* wording is **not** superseded — see §2.1.

**Two corrections to what this file previously said:**

- **The old P21 entry was wrong about 2 of its 5 ACs.** It listed all five as stale tab-strip wording.
  Only three are (above). Of the other two: `prd-wpf-cashflow-parity.md:360` (Monthly view Summary /
  Expense / Income sub-tabs plus a Month+Year selector) is genuinely satisfied and is now **ticked**;
  `:407` (Controle Mãe totals re-filtering on the From date) was **deliberately reversed** — totals are
  all-time on purpose, "confirmed with the user to match the web reference's" behaviour
  (`ControleMaeViewModel.cs:16,147`), pinned by
  `ControleMaeViewModelTests.SettingFromDate_RefetchesEntriesButNotTotals`. It needs rewording, not a tick.
- **P05 was not the clean bulk-tick this file assumed.** "Shared WPF style resource" was true but not
  sufficient — see §2.3.

**Decisions still open.** Not documentation work; each needs your call on intent, and each is one line
of PRD editing once decided:

1. **P07 — the blank-ticker criterion was never built.** There is no blank-ticker guard anywhere in the
   import path (`GoogleSheetsAssetReader.GetAssetDataAsync:35-53` swallows the failure and returns an
   empty ticker; `Asset.Create` assigns it unvalidated), and
   `AssetTests.Create_BlankTicker_StillCreatesAssetWithEmptyTicker` now pins the opposite behaviour.
   Either implement the guard or retire the criterion against that test.
2. **P04 — the `Quantity == 0` exclusion lapsed.** See §2.4.
3. **P04 — the broker transactions endpoint no longer includes closed portfolios by default**, though
   the PRD is explicit that it should ("raw historical transaction history, not a live-capital total").
   The scope model overrode it (`GetTransactionsByBroker_DefaultScope_ExcludesHistoricAssetTransactions`);
   closed-portfolio transactions are reachable via `?scope=historic`. The endpoint is consistent with
   the rest of the API — the criterion should be rewritten against scope rather than ticked.

*Re-verified 2026-08-22 — both 1 and 3 still true, unchanged; 2 tracked at §2.4.* No blank-ticker guard
exists anywhere in the import path, and `GetTransactionsByBroker_DefaultScope_ExcludesHistoricAssetTransactions`
still asserts the default-scope exclusion by name.

**Needs a manual pass, not code.** Eight criteria assert things the repository cannot settle: five are
runtime results against the real spreadsheet, the live Google Finance page or the real data file (P07
×4, P34 ×1 — TASA4's -30.94% XIRR-with-credits figure), and three are P05 visual regressions against a
pre-change build with no XAML or style test able to decide them. Each is listed under its PRD's
verification note with what a manual check would need to look at. The P34 one is closable in code:
adding a credits fixture alongside `DeeplyNegativePositionCashFlows` in `XirrCalculatorTests` would
pin the figure permanently, the way `-32.21%` already is.

---

## 4. Open — structural debt

**Empty.** Every item that was here has been closed or explicitly accepted:

- `GoogleFinancialSupport` layering inversion — closed 2026-08-23, see §1.
- No API-owned DTO/contract layer — closed 2026-08-22 as *not pursued*; #541 and #556 together close the
  drift and toil risk it existed to guard against, and a literal mapper layer stays over-engineered for a
  single-user API with one consumer.
- Presentation-layer architecture boundary — closed in #549.
- `useAsyncResource` bypassed by most hooks — accepted as a limitation rather than fixed, see §5.
- TypeScript strict mode — closed in #552, which turned out to need zero source changes.


---

## 5. Accepted limitations

Real, understood, no owner, no plan. Moved out of the backlog so they stop reading as work.

- **Full-document rewrite on every persistence save**, regardless of mutation size — no incremental/patch
  writes anywhere.
  > Your note: *"I don't have solution for this yet, but yes it will be great if can just udpate without need full rewrite"*

- **No cross-process write coordination between `Financial.Api` and `Financial.App`.** Both are independent
  composition roots that can write to the same JSON file / Google Drive target. `InvestmentJsonRepository._writeGate`
  is a `SemaphoreSlim` — in-process only, so it does nothing across processes.
  > Your note: *"Know issue, no plans to solve this yet, still a limitation on the app"*

- **`useAsyncResource` serves only read-only fetches, and only two hooks use it** — accepted, closed
  2026-08-22 (was §4.5).

  `useAsyncResource` returns an immutable `{ data, isLoading, error, retry }` and re-fetches when its
  deps change; there is no way to update `data` after a mutation. Its two consumers,
  `useAggregatedSummary` and `useBrokerBreakdown`, are pure reads and fit it well. The other ~22 hooks
  are CRUD hooks carrying fetch state **plus** filter/mode/form UI state **plus** create/update/delete
  in one reducer (`useCredits` 448 lines, `useMonthly` 352, `useReserva` 594) — a different shape, not
  an abstraction they are sidestepping. Migrating them would mean building a shared fetch-state-with-
  optimistic-updates abstraction and touching the hooks behind every screen in the app: real design
  work with its own PRD, not a drive-by, and not undertaken here.
  > Decision (2026-08-22): leave as-is rather than open a PRD for the migration.

- **The ~100% split-percentage rule stays a server-side warning, and reserve buckets stay read-only** —
  *postponed 2026-08-23, was §2.1.*
  > Your decision: *"the reserve bucket ~100% will be postponed to be done when the development for CRUD
  > for all entities happen"*

  Different from the three items above: this one has a plan, just not a date. It is not "no owner, no
  plan" — it is *"the same owner, once reserve-bucket CRUD lands as part of a broader CRUD-for-all-
  entities effort."* Verified still true as last written (2026-08-22): `ReserveBucket` has no mutators,
  `ICashFlowRepository`/`IReserveBucketService` expose only `GetReserveBuckets()`,
  `ReserveBucketsController` is a single documented-read-only `GET`, and the web client has only
  `getReserveBuckets`. The full scope — Domain mutators, Application add/update with the ~100% check on
  the resulting active set, API endpoints, both UIs displaying the server's warning, and deleting the
  client-side duplicate in `useReserva.ts:309` — is preserved in full at commit `ef3a9313`'s version of
  this file, so it does not need re-deriving when the CRUD work starts.

---

## Triage

**Fully triaged. §2 and §4 are both empty; nothing in this file is open work.**

- **§2 Confirmed defects — 0 items.** The last one standing, §2.1 (server-side ~100% split-percentage
  rule), was postponed 2026-08-23 to ride on a future CRUD-for-all-entities effort — see §5. It is a
  deliberate deferral, not a finding that turned out wrong, so it does not belong in §1.

  Closed from this section over the life of the file: the WPF batch price-check abort — the only item
  that ever lost data — in #553, the `BasedOn` gaps in #559, the `Quantity == 0` exclusion in #561
  scoped to Active only, the flaky loading-flag test in #550, the `MoveAssetDialog` flake in #572, and
  the `openapiFreshness` line-ending failure in #573.

- **§3 is closed.** What remains under it is three PRD-wording decisions and nine criteria that need a
  manual pass — no engineering. Note that P28's *split-percentage* wording is **not** among the
  superseded ones; §5's postponed item keeps it live for whenever the CRUD work starts.

- **§4 is empty.** The last item, the `GoogleFinancialSupport` layering inversion, closed 2026-08-23 —
  see §1 for the full sequence and for the one Google leak deliberately left standing (the Application
  config property names, which bind to `appsettings` keys).

- **§5 has four items**, all postponed or accepted by decision, not by default: two "no plan yet"
  limitations, one hooks-abstraction gap explicitly left alone, and the reserve-bucket CRUD deferral.
  None needs action; each carries the reasoning for the next person who reads this file and wonders why
  it was not just fixed.

Two process notes worth keeping. First: every item in the former §2.2–§2.4 (all now closed) came out of verifying acceptance criteria
against source, and none would have been found by bulk-ticking; two of them (§2.3, §2.4) contradict what
this file previously asserted was already shipped. Second, pulling the other way: the `SummaryController`
item that same pass raised turned out to be wrong on the facts, and was only caught because the fix began
by probing the running API instead of trusting the write-up. An item in this file is a lead, not a finding,
until it has been re-checked against something that executes.

**Full re-verification pass, 2026-08-22.** Every item under §2, §3's "Decisions still open" and §4 was
re-checked against current source (skipping §1 and §5, since "resolved"/"accepted" don't need re-proving).
One had actually been fixed since the last pass and moved to §1 (§2.5, #550). Everything else stood
exactly as written, with one exception: §2.3's file:line citations had gone stale because `NavigationView.xaml`
was split into separate views by #531/#537 (§1, item 23) sometime after §2.3 was first written — the
defect itself was unaffected by that refactor, just its address. Citations are corrected in place; no
further items moved.
