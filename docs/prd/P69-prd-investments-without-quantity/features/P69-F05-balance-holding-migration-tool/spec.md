# Spec: Balance Holding Migration Tool

**Complexity:** medium. One conversion rule in Domain, one batch use case in Application, a move of two existing file-safety helpers into `Financial.Shared.Infrastructure`, and a new console tool with its own test project. No API, web or data-shape change. It ships as three PRs: (1) the conversion use case, (2) the shared data-file safety helpers, (3) the tool. PR 1 and PR 2 are independent; PR 3 needs both.

**Builds on (built on `main`).** Where this spec names a member of another feature, it is the code on `main`; if it differs when a PR starts, follow the code and record the difference in that PR's docs commit.
- **F01** (`../P69-F01-balance-tracked-holding-option/spec.md`): `Asset.IsTrackedByBalance`, `ValuationMethod.ProviderValue`, `Asset.SetValuationMethod` and its `TrackingModeLockedMessage` lock (`HasRecords`), which this tool is the one sanctioned way around (PRD §7).
- **F02** (`../P69-F02-deposits-and-withdrawals/spec.md`, §13 binding): `Transaction.TransactionType.Deposit`, `Transaction.CreateBalanceFlow` (2-decimal amounts, future-date check), `Transactions.InvestedAmount`, `Asset.RemainingInvested`, `MoneyRounding.ToCents` (`Financial.Shared.Abstractions/Money`).
- **F03** (`../P69-F03-balance-entries/spec.md`, §13 binding): `PriceSource.ProviderValuation`, `AssetPriceSnapshot.Create`, `ValuationRules.PositionTotal` (`ValueNow` = latest entry + flows after it), `ValuationRules.MaxNoteLength`, `HoldingValuationCalculator.Calculate(asset, valuationDate)`.
- **F04** (wave 4, built in parallel): not required. The verification reads invested as `asset.RemainingInvested ?? valuation.CostOfUnitsHeld` (§8.4), which stays right whether or not F04 has already routed the remaining invested amount into `HoldingValuation`.

## 1. Technical Overview

**What:** A new console tool, `Tools/InvestmentBalanceHoldingMigration`, converts named holdings from today's workaround (each deposit a "Buy of 1 unit", each price the balance divided by the deposit count) to F01/F02/F03's model: each Buy becomes a Deposit, each price snapshot becomes a balance entry, and the holding is tracked by Balance. It runs on a copy of `data-investment.json`, is a dry run unless `--write` is passed, refuses the live file, backs the file up before writing, writes atomically (all named holdings or nothing), verifies each holding's invested amount and current value before and after with the app's own calculators, and prints a verification block per holding.

**Why:** Inco and Grão carry dozens of invented-unit records. Re-typing them as Deposits and balance entries by hand is slow and error-prone; the tool does it once, losslessly, and proves it.

**Scope:**

*Included (PRD F05 Capabilities, Experience, Error Handling)*
- Domain conversion rule `BalanceHoldingConversion.Plan` (blockers, deposits, converted entries, flagged entries) and `Asset.ConvertToBalanceTracking` (PR 1).
- Application batch use case `BalanceHoldingMigrationService.MigrateAsync` with its request and report DTOs: resolve holdings, pre-check, convert in one `ApplyAndSaveAsync`, verify, report (PR 1).
- `LiveDataFileGuard` and `MigrationBackup` moved to `Financial.Shared.Infrastructure/Persistence`, the guard taking the live file's relative path and the backup taking a `TimeProvider`; `CashFlowSpreadsheetImport` switched to them (PR 2).
- The tool: arguments, composition, a storage decorator that backs up before the first write, console formatter, exit codes, README section (PR 3).

*Consumes*
- F01: tracking mode (`ValuationMethod.ProviderValue` → Balance).
- F02: Deposit (`date`, `amount`, `fees`) via `Transaction.CreateBalanceFlow`; remaining invested.
- F03: balance entries (`date`, `value`, source `ProviderValuation`, source reference, retrieved-at) via `AssetPriceSnapshot.Create`; balance on a date via `ValuationRules.PositionTotal`.

*Provides*
- Nothing consumed by other features. Converted holdings are ordinary F01/F02/F03 holdings after the app restarts (`P69-CF-cross-feature-07`).

*Excluded*
- Guepardo and any quantity holding with a real quota (F08 recalculates those in the app).
- Converting back to quantities, and any in-app tracking-mode change (PRD §7).
- Holdings in the Historic scope (Assumption 9).
- Restarting the app, uploading to Google Drive, or swapping the file in: the investor does that (README procedure).

## 2. Before you design (docs/rules/design.md)

1. **Where it belongs:** the Investment bounded context. Whether a holding can be converted and what each Buy and price becomes are rules about the asset, so they live in Domain (`Rules/BalanceHoldingConversion.cs`, a stateless algorithm with its own test class, and `Asset.ConvertToBalanceTracking`, the only place allowed past the tracking-mode lock). Resolving the named holdings, comparing before and after figures, and writing everything at once is an Application use case (`BalanceHoldingMigrationService`). The data-file guard and backup are storage-file primitives shared by both contexts' tools, so they move to `Financial.Shared.Infrastructure`. The tool itself is only a composition root and a console presenter.
2. **Layers touched, in direction:** Domain (rule, `Asset`) → Application (service, interface, DTOs) → Infrastructure (existing `InvestmentLoader`, `InvestmentJsonRepository`, `InvestmentSerializerAdapter`, `LocalJsonStorage`, unchanged) and Shared.Infrastructure (moved helpers) → Tool (composition, CLI, output). No API or web.
3. **What keeps Domain free of Infrastructure:** the service depends only on `IInvestmentRepository` (declared in Application), `TimeProvider`, `ITelemetryTracer` and `ILogger<>`. The tool composes `InvestmentJsonRepository` over `LocalJsonStorage` (wrapped by its own `IJsonStorage` decorator for the backup). Domain receives plain values (`DateOnly today`, a `TimeZoneInfo` for the retrieved-at date) and never reads a clock or a file.
4. **SOLID:** Single responsibility: the rule only plans, `Asset` only applies a plan, the service only orchestrates and verifies, the formatter only renders, the storage decorator only backs up. Open/closed: the tool reaches storage through `IJsonStorage`, so the backup is a decorator, not a branch in `LocalJsonStorage`. Liskov: `BackingUpJsonStorage` is a drop-in `IJsonStorage` (reads pass through; the first write backs up, then delegates). Dependency inversion: the service sees the repository interface; the tool picks the implementation.

**Existing tools studied.** `Tools/CashFlowSpreadsheetImport` (`MigrateCommand` and `MigrateArguments`: testable `Run(args, startDirectory, …, output, error)` with a one-line `Program.cs`, exit codes 0/1/2, live-file refusal, backup before writing) is the shape this tool follows. `Tools/InvestmentDataQualityReport/Program.cs` is the reference for composing the Investment repository outside the API (`InvestmentLoader.LoadSync` + `InvestmentJsonRepository` + `NoOpTelemetryTracer` + `NullLogger`). `InvestmentCurrencyBackfill` and `InvestmentTransactionIncomeVocabularyMigration` no longer exist on `main` (only stale `obj/` folders remain), so nothing is reused from them.

## 3. Architecture Impact

```mermaid
graph TD
    P["Program.cs (one line)"] --> CMD["BalanceHoldingMigrationCommand.Run"]
    CMD --> ARGS["MigrationArguments.TryParse"]
    CMD --> GUARD["LiveDataFileGuard (Shared.Infrastructure, moved)"]
    CMD --> STORE["BackingUpJsonStorage"]
    STORE --> BK["MigrationBackup.Create (Shared.Infrastructure, moved)"]
    STORE --> LJS["LocalJsonStorage (stage-then-move)"]
    CMD --> LOAD["InvestmentLoader.LoadSync + InvestmentJsonRepository"]
    CMD --> SVC["BalanceHoldingMigrationService.MigrateAsync"]
    SVC --> REPO["IInvestmentRepository.GetAsset / ApplyAndSaveAsync"]
    SVC --> PLAN["BalanceHoldingConversion.Plan"]
    SVC --> CONV["Asset.ConvertToBalanceTracking"]
    CONV --> PLAN
    SVC --> VAL["HoldingValuationCalculator.Calculate"]
    CMD --> FMT["MigrationReportFormatter"]
    CF["CashFlowSpreadsheetImport (Program, MigrateCommand)"] --> GUARD
    CF --> BK
```

## 4. Technical Decisions

| Decision | Chosen Approach | Alternative Considered | Trade-off |
|---|---|---|---|
| Where the conversion rule lives | `Financial.Investment.Domain/Rules/BalanceHoldingConversion.cs`: `Plan(Asset asset, MigratedQuantityBasis? basis, DateOnly today, TimeZoneInfo zone)` → `BalanceHoldingConversionPlan` | Conversion inside the tool's `Program.cs` | PRD and `CLAUDE.md`: business rules stay in Domain; a stateless algorithm with its own test class qualifies for `Rules/` (`implementation.md` §Domain rules) |
| How the lock is bypassed | `Asset.ConvertToBalanceTracking(basis, today, zone)` re-plans, refuses a blocked or already-balance holding, builds every Deposit and entry first, then replaces transactions, price snapshots and the valuation method | Call `SetValuationMethod` after removing records one by one | The lock exists so the app never switches a holding with records (PRD §7); one Domain method that does the whole conversion keeps that true for every other caller, and building first means a rejected row changes nothing (as F08's `RecalculateBuyQuotas`) |
| Where verification runs | Application, on the converted asset, inside the same `ApplyAndSaveAsync` as the write; figures from `HoldingValuationCalculator.Calculate(asset, today)` (current value) and `asset.RemainingInvested ?? valuation.CostOfUnitsHeld` (invested) | Recompute the after figures from the plan | The PRD asks for the app's own figures; computing them from the plan would duplicate F02/F03 arithmetic |
| Dry run | Same path as `--write`: convert and verify inside `ApplyAndSaveAsync`, then abort with a service-internal exception so the repository's documented rollback discards the conversion; nothing reaches storage | Skip the repository and convert a copy; or a storage that discards writes | One code path makes the dry run a faithful rehearsal, and the guarantee that a dry run writes nothing sits in the service, not in how the tool was composed. Cost: an internal exception used as the abort signal (caught in the service, never escapes) |
| Report vs exceptions | `MigrateAsync` returns a `BalanceHoldingMigrationReportDTO` with a per-holding status and a run outcome; only unexpected failures (storage, I/O) propagate as exceptions | Throw on the first not-found or blocked holding | A batch report with expected per-holding outcomes is the use case's output (as `DataQualityReportDTO`), and the PRD needs every holding's block printed even when one fails |
| Snapshot entered after a later deposit (the PRD §6 / §9 conflict) | Flag it, list both values, and refuse `--write` until `--quantity-at snapshot-date` or `--quantity-at retrieved-at` is passed (§9 reading; Assumption 1, **Conflict**) | Always use the snapshot-date quantity (§6 reading) | With the snapshot-date quantity, the latest such entry also fails the current-value verification (§8.3), so §6 alone cannot complete; the investor knows how they divided, the tool cannot |
| Value under `retrieved-at` | unit value × units held on the retrieved-at date, minus the converted Deposits dated after the snapshot date and on or before the retrieved-at date, rounded to cents; the entry keeps its date | unit value × retrieved-at units, unadjusted | A balance entry is the balance at the end of its date (F03); without the deduction the deposits in between would be counted twice in every later value |
| Where the guard and backup live | Moved to `Financial.Shared.Infrastructure/Persistence/`; `LiveDataFileGuard.IsLiveDataFile(path, startDirectory, liveDataRelativePath)` with `CashFlowDataFile` and `InvestmentDataFile` constants; `MigrationBackup.Create(dataPath, TimeProvider clock)` | Reference the CashFlow tool's project from the Investment tool; or copy the two classes | A project reference from an Investment tool to a CashFlow tool crosses bounded contexts (`CLAUDE.md` invariant 3); a copy duplicates. In `Financial.*` code the backup must read time through a `TimeProvider` (`ProductionClockReadsTests`) |
| When the backup is taken | `BackingUpJsonStorage` (tool) calls `MigrationBackup.Create` on the first `WriteAsync`, then delegates to `LocalJsonStorage` | Back up when `--write` is parsed | A refused or failed-verification run leaves no stray backup, and a write never happens without one |
| Atomic write | One `ApplyAndSaveAsync` for every named holding over `LocalJsonStorage` (stage to `<file>.tmp`, then move) | One save per holding | PRD: every named holding or nothing; an exception in the delegate or the write restores the in-memory document and the original file is never truncated |
| Holding identifier | Repeatable `--holding "<broker>/<portfolio>/<asset>"`, split on the first two `/` | Three separate flags per holding | The PRD prints holdings in that form; asset names may contain `/`, broker and portfolio names do not (Assumption 8) |
| Exit codes | 0 written, clean dry run, or nothing to convert; 1 any not-found, blocked, unresolved-flag or verification failure, live file, missing or unreadable file, write failure; 2 invalid arguments | Only 0 and 1 | PRD sets 0/1 for outcomes; 2 for usage errors matches both `CashFlowSpreadsheetImport` commands |
| Coverage | `[Financial.Investment.BalanceHoldingMigration]*` added to the `coverlet.runsettings` exclusion with the other tools; its logic (rule, service) is measured in the Domain and Application assemblies | Measure the tool assembly | Same category as `Financial.Investment.DataQualityReport`: a thin printer and entry point, still tested |
| Service registration | Not registered in `AddFinancialApplication`; the tool constructs it | Register it | The API never migrates; a registration nobody resolves is dead wiring |

## 5. Component Overview

### PR 1: conversion use case (Domain + Application)

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.Investment.Domain/Rules/BalanceHoldingConversion.cs` | New | Conversion rule | `enum MigratedQuantityBasis { SnapshotDate, RetrievedAt }`; records `BalanceHoldingConversionPlan` (`Blockers`, `Deposits`, `Entries`, `HasUnresolvedFlags`), `ConversionBlockers` (counts: sells, other non-Buy transactions, Buys with tax withheld, credits, corporate actions, realised gains; `Any`; `Describe()` → §8.1 text), `ConvertedBalanceEntry` (date, retrieved-at, original unit price, units on date, units on retrieved-at date, value at snapshot date, value at retrieved-at or null, chosen value, `IsFlagged`, source reference); `Plan(...)` per §8.2 |
| `Financial.Investment.Domain/Entities/Asset.cs` | Modified | Apply | `AlreadyTrackedByBalanceMessage`, `UnresolvedQuantityBasisMessage` constants; `ConvertToBalanceTracking(MigratedQuantityBasis? basis, DateOnly today, TimeZoneInfo zone)` per §8.3 |
| `Financial.Investment.Application/DTOs/BalanceHoldingMigrationDTOs.cs` | New | Request and report | `HoldingReference(Broker, Portfolio, Asset)` with `Display` (`broker/portfolio/asset`); `BalanceHoldingMigrationRequest(Holdings, Write, QuantityBasis?)`; `BalanceHoldingMigrationReportDTO(Holdings, Outcome, NotWrittenReason?, ConvertedCount, FailedCount, FlaggedCount)`; `HoldingMigrationResultDTO` (reference, status, blocker text, Buy and Deposit counts and sums, invested and current value before and after, entries); `MigratedEntryDTO`; enums `HoldingMigrationStatus { ReadyToConvert, Converted, AlreadyMigrated, NotFound, Blocked, VerificationFailed }`, `MigrationOutcome { Written, DryRun, NotWritten }`, `MigrationNotWrittenReason { HoldingsCannotBeMigrated, QuantityBasisRequired, VerificationFailed, NothingToConvert }` |
| `Financial.Investment.Application/Interfaces/IBalanceHoldingMigrationService.cs` | New | Contract | `Task<BalanceHoldingMigrationReportDTO> MigrateAsync(BalanceHoldingMigrationRequest request)` |
| `Financial.Investment.Application/Services/BalanceHoldingMigrationService.cs` | New | Use case | §8.4; span `Investment.BalanceHoldingMigrationService.MigrateHoldings`; dependencies `IInvestmentRepository`, `TimeProvider`, `ITelemetryTracer`, `ILogger<>`; a private sealed `MigrationAbortedException` as the rollback signal |

5 non-test code files. `Tests/Financial.Api.Tests/ExceptionMappingTests.cs` adds `MigrationAbortedException` to `HandledInTheServiceLayer` (it never leaves the service). Docs commit: add the AC ids to PRD §9 (Assumption 15).

### PR 2: shared data-file safety helpers

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.Shared.Infrastructure/Persistence/LiveDataFileGuard.cs` | New (moved) | Guard | Same repository-root search (`Financial.slnx`) and `IsSamePath`; `IsLiveDataFile(string path, string startDirectory, string liveDataRelativePath)`; `public const string CashFlowDataFile = "data/data-cashflow.json"`, `InvestmentDataFile = "data/data-investment.json"` |
| `Financial.Shared.Infrastructure/Persistence/MigrationBackup.cs` | New (moved) | Backup | `Create(string dataPath, TimeProvider clock)`: timestamp from `clock.GetLocalNow()`, same `<name>.backup-migration-<yyyyMMdd-HHmmss>[-n]<ext>` sibling, never overwrites |
| `Tools/CashFlowSpreadsheetImport/CommandLine/LiveDataFileGuard.cs` | Deleted | — | Replaced by the shared one |
| `Tools/CashFlowSpreadsheetImport/Migrations/MigrationBackup.cs` | Deleted | — | Replaced by the shared one |
| `Tools/CashFlowSpreadsheetImport/CommandLine/MigrateCommand.cs` | Modified | Caller | Passes `LiveDataFileGuard.CashFlowDataFile`; `Run` gains a `TimeProvider clock` used for the backup |
| `Tools/CashFlowSpreadsheetImport/Program.cs` | Modified | Caller | Passes the CashFlow constant and `TimeProvider.System` |

4 non-test code files (plus 2 deletions). Tests move: `Tests/Financial.CashFlowSpreadsheetImport.Tests/CommandLine/LiveDataFileGuardTests.cs` and `Migrations/MigrationBackupTests.cs` → `Tests/Financial.Shared.Infrastructure.Tests/Persistence/` (backup tests pin the clock with `TestClock.At`); `MigrateCommandTests` passes a clock. No behaviour change for `CashFlowSpreadsheetImport`; `README.md` unchanged. The moved helpers now count toward the coverage gate (Shared.Infrastructure is measured) and their tests come with them.

### PR 3: the tool

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Tools/InvestmentBalanceHoldingMigration/InvestmentBalanceHoldingMigration.csproj` | New | Project | `Exe`, `net10.0`, `RootNamespace`/`AssemblyName` `Financial.Investment.BalanceHoldingMigration`; references Investment Application, Domain, Infrastructure, `Financial.Shared.Abstractions`, `Financial.Shared.Infrastructure` (as `InvestmentDataQualityReport.csproj`) |
| `Tools/InvestmentBalanceHoldingMigration/Program.cs` | New | Entry | `return await BalanceHoldingMigrationCommand.RunAsync(args, AppContext.BaseDirectory, Console.Out, Console.Error, TimeProvider.System);` |
| `Tools/InvestmentBalanceHoldingMigration/CommandLine/MigrationArguments.cs` | New | Arguments | §8.5 grammar; `TryParse(args, out arguments, out refusal)`; `UsageLine` |
| `Tools/InvestmentBalanceHoldingMigration/CommandLine/BalanceHoldingMigrationCommand.cs` | New | Composition and flow | §8.6: parse → live guard → file exists → load → service → format → exit code; catches load and write failures (§10) |
| `Tools/InvestmentBalanceHoldingMigration/BackingUpJsonStorage.cs` | New | Storage decorator | `IJsonStorage` over `LocalJsonStorage`; first `WriteAsync` calls `MigrationBackup.Create(path, clock)` and records `BackupPath`; later writes do not back up again |
| `Tools/InvestmentBalanceHoldingMigration/Reporting/MigrationReportFormatter.cs` | New | Presenter | §9: one block per holding, then the outcome line, then the restart reminder after a write |

6 non-test code files, plus `Financial.slnx` (tool and test project), `coverlet.runsettings` (exclusion and its comment), `README.md` (new section, §9.3). New test project `Tests/Financial.InvestmentBalanceHoldingMigration.Tests` (csproj as `Financial.InvestmentDataQualityReport.Tests`, referencing the tool and `Financial.TestUtilities`). Docs commit: tick the F05 PRD boxes (Assumption 15).

## 6. API Contracts

None. No endpoint, DTO on the wire or OpenAPI change. The command-line contract is in §8.5 and §9.

## 7. Data Model

`data-investment.json`: no shape change, no `InvestmentDataMigrations` step, no version bump, `data/*.example.json` unchanged. Per converted holding:

| Before | After |
|---|---|
| `ValuationMethod` (anything but `ProviderValue`/`Manual`) | `"ProviderValue"` |
| `Transactions[]`: Buy, `Quantity` q, `UnitPrice` p, `Fees` f, `Withheld` 0 | Deposit, same `Id` and `Date` (time kept), `Quantity` 0, `UnitPrice` 0, `Amount` = `ToCents(q × p)`, `Fees` = 0 when f < 0.01 else `ToCents(f)`, `Withheld` 0, `BalanceBefore` null, same `Currency` and `FxRateSnapshot` |
| `PriceSnapshots[]`: `Date` d, `Price` N (per unit), any `Source`, `RetrievedAt` r, `Currency` c | `Date` d, `Price` = converted value (§8.2), `Source` `"ProviderValuation"`, `ValuationMethod` `"ProviderValue"`, `SourceReference` `migrated: unit value N × Q units` (§8.2), `RetrievedAt` r, `Currency` c |
| `RealisedGains`, `TaxClassifications`, `Credits`, `CorporateActions` | Empty before (pre-check), empty after |

The whole document is re-serialized by `InvestmentSerializerAdapter`, exactly as any app save does, including what `InvestmentLoader.LoadSync`'s realised-gain and tax-classification backfills add at load (Assumption 10). A dry run never writes, so the file stays byte-for-byte unchanged.

## 8. Rules in detail

### 8.1 Pre-check (Domain, `BalanceHoldingConversion.Plan`)

- Blockers, counted: Sell transactions; other non-Buy transactions (Fee, Redemption, transfers, capital calls, Deposit, Withdrawal); Buys with `Withheld` > 0 (a Deposit cannot carry IR withheld; Assumption 6); credits; corporate actions; realised-gain records.
- `ConversionBlockers.Describe()` joins the non-zero counts with ", " in that order, singular or plural: "2 sells", "1 other transaction", "1 purchase with tax withheld", "3 credits", "1 corporate action", "2 realised gains". The service prints "Can't migrate '<asset>': it has <Describe()>."
- A Buy whose `ToCents(q × p)` is 0.00 is a blocker described as "a purchase worth less than 0.01 on DD/MM/YYYY".
- A holding with no transactions and no snapshots is convertible (it only switches mode).

### 8.2 Conversion plan (Domain)

- **Deposits:** one per Buy, as §7, built with `Transaction.CreateBalanceFlow(buy.Id, buy.Date, Deposit, amount, fees, 0m, null, buy.Currency, buy.FxRateSnapshot, today)`, in the Buys' stored order.
- **Units on a date** D = `asset.QuantityHeldOn(D)` (for a Buy-only holding: the quantity bought on or before D).
- **Retrieved-at date** R = the snapshot's `RetrievedAt` converted to `zone` (the host's local zone, from `TimeProvider.LocalTimeZone`), as a date.
- **Value at snapshot date** = `ToCents(N × units(d))`.
- **Flagged** when R > d and units(R) ≠ units(d). Then **value at retrieved-at** = `ToCents(N × units(R) − Σ converted Deposit amounts dated after d and on or before R)`; floored at 0.
- **Chosen value:** unflagged → value at snapshot date. Flagged → per `basis`: `SnapshotDate` → value at snapshot date; `RetrievedAt` → value at retrieved-at; null → value at snapshot date for the dry-run table and verification, and `HasUnresolvedFlags` is true.
- **Source reference:** `migrated: unit value {N} × {Q} units` with N and Q in invariant culture, trailing zeros trimmed, Q the units used; under `RetrievedAt` for a flagged entry, ` − {D}` is appended (D the deducted deposits, 2 decimals). If the text would exceed `ValuationRules.MaxNoteLength` (100), N is rounded to the most decimals that fit (at least 8; Assumption 5).
- A snapshot dated before the first Buy converts to 0.00 (units 0) and is kept (Assumption 4).

### 8.3 Apply (Domain, `Asset.ConvertToBalanceTracking`)

Order: already tracked by Balance → `InvestmentRuleViolationException(AlreadyTrackedByBalanceMessage)`; plan; blockers → `InvestmentRuleViolationException(Describe())`; `HasUnresolvedFlags` → `InvestmentRuleViolationException(UnresolvedQuantityBasisMessage)`; build every Deposit and every `AssetPriceSnapshot.Create(d, value, ProviderValue, ProviderValuation, c, reference, r, today)` (any `ArgumentException` propagates before anything changed); then replace `Transactions` with a new collection of the Deposits, replace the price snapshots, set `ValuationMethod = ProviderValue`. Returns the plan applied.

### 8.4 Use case (Application, `BalanceHoldingMigrationService.MigrateAsync`)

1. `today = GetLocalToday()`, `zone = LocalTimeZone`. Holdings de-duplicated by `Display`, kept in the order given.
2. Per holding, outside the write: `GetAsset` (Active scope) → none: `NotFound`. `IsTrackedByBalance` → `AlreadyMigrated`. Plan with the request's basis → blockers: `Blocked` with the §8.1 text. Otherwise record the before figures (§ verification below), Buy count and Σ q × p, Deposit count and Σ amounts, and the plan's entries.
3. Outcome before writing: any `NotFound` or `Blocked` → `NotWritten(HoldingsCannotBeMigrated)`; else any flagged entry with no basis → `NotWritten(QuantityBasisRequired)` (also on a dry run, so a clean dry run means a `--write` with the same arguments would write); else nothing left to convert → `NotWritten(NothingToConvert)`. None of these calls `ApplyAndSaveAsync`.
4. Otherwise one `ApplyAndSaveAsync`: re-resolve each holding, `ConvertToBalanceTracking`, record the after figures, mark any holding whose figures differ by more than 0.01 `VerificationFailed`; if any failed, or the request is a dry run, throw `MigrationAbortedException` (the repository restores the in-memory document; storage is not touched); else return true (one write).
5. `MigrationAbortedException` is caught in the service: verification failure → `NotWritten(VerificationFailed)` and `Warning` "{Operation} not written {ErrorType}" (type only); dry run → `DryRun` and `Information`. Convertible holdings are `ReadyToConvert` until the write succeeds, then `Converted`.
6. Any other exception: `span.MarkFailed(ex); throw;` (no log, per `implementation.md`).

**Verification figures** (before on the original asset, after on the converted one, both at `today`): current value = `HoldingValuationCalculator.Calculate(asset, today).MarketValue` (null = not available); invested = `asset.RemainingInvested ?? valuation.CostOfUnitsHeld`. A holding passes when both pairs are within 0.01 (both null counts as equal; one null fails).

**What the current-value check catches.** Before, the value is total units × the latest unit price; after, it is the latest entry plus Deposits dated after it. They agree when no Buy is dated after the latest snapshot's date. A Buy after the latest price (the investor deposited and has not entered a price since) fails the check with both figures shown; the investor records a current price in the app, takes a fresh copy and reruns (Assumption 3). A flagged latest snapshot agrees only under `retrieved-at` when the investor divided by the later count.

### 8.5 Arguments (tool)

`InvestmentBalanceHoldingMigration --data <path> --holding <broker>/<portfolio>/<asset> [--holding …] [--write] [--quantity-at snapshot-date|retrieved-at]`

- `--data` once, required; made absolute against the current directory before use (`LocalJsonStorage` would otherwise resolve a relative path against the tool's base directory).
- `--holding` at least once; each value has two `/` separators with non-blank broker and portfolio and a non-blank remainder as the asset name.
- `--write` and `--quantity-at` at most once; `--quantity-at` only `snapshot-date` or `retrieved-at`.
- Anything else (unknown flag, missing value, repeated single flag) → `UsageLine` on stderr, exit 2.

### 8.6 Command flow (tool)

1. Parse (§8.5).
2. `LiveDataFileGuard.IsLiveDataFile(data, startDirectory, InvestmentDataFile)` → stderr "Refusing to migrate the live data file. Pass a copy.", exit 1.
3. File missing → "Data file not found at '<path>'.", exit 1.
4. `storage = new BackingUpJsonStorage(new LocalJsonStorage(path), path, clock)`; `InvestmentLoader.LoadSync(storage, serializer, clock)`; `JsonException`, `IOException` or `UnauthorizedAccessException` → "Couldn't read <path>: <reason>.", exit 1.
5. Repository, service (`NoOpTelemetryTracer.Instance`, `NullLogger`), `MigrateAsync`.
6. `IOException` or `UnauthorizedAccessException` from the write → "Couldn't write <path>: <reason>." and, when `BackupPath` is set, "Backup kept at <backup>.", exit 1.
7. Print the report (§9). Exit 0 for `Written`, `DryRun` or `NotWritten(NothingToConvert)`; 1 for every other `NotWritten`.

## 9. Console output

### 9.1 Holding block

One block per holding, in the order given, separated by a blank line. Money with 2 decimals in invariant culture with thousands separators; dates `dd/MM/yyyy`; unit values and units as stored.

```
XPI/Previdência/Grão ARCA  ready to convert
  Buys → Deposits            25 → 25
  Amount bought → deposited  50,000.00 → 50,000.00
  Invested                   50,000.00 → 50,000.00   ok
  Current value              52,310.50 → 52,310.50   ok
  Balance entries
    30/09/2026   2,094.10 × 24 units   = 50,258.40
    31/10/2026   2,092.42 × 25 units   = 52,310.50
```

A flagged entry adds its second value on the same line, for example `31/10/2026   2,092.42 × 25 units   = 52,310.50   entered 05/11/2026 with 26 units: 54,402.92 − 2,000.00 = 52,402.92`.

- Status words: "ready to convert" (dry run), "converted", "already migrated, skipped", "failed verification".
- Not found: `Holding '<broker>/<portfolio>/<asset>' not found.` (PRD text) and nothing else for that block.
- Blocked: `Can't migrate '<asset>': it has <…>.` (PRD text) and the counts line.
- A failed figure shows "differs by X" instead of "ok". On a run stopped before converting, the after columns read "—".
- A flagged entry shows both values; under a chosen basis the one used is marked "(used)".

### 9.2 Outcome lines

| Outcome | Text | Exit |
|---|---|---|
| Written | "Backed up <path> to <backup>." then "Converted N holdings." ("1 holding"), then "Restart the app so it loads the converted holdings: the data file is read once at startup." | 0 |
| Dry run | "No changes written: dry run. Run again with --write to convert N holdings." | 0 |
| Nothing to convert | "No changes written: every holding is already migrated." | 0 |
| Holdings can't be migrated | "No changes written: N holdings can't be migrated." | 1 |
| Quantity basis required | "No changes written: N balance entries were entered after a later deposit. Check them, then pass --quantity-at snapshot-date or --quantity-at retrieved-at." | 1 |
| Verification failed | "No changes written: N holdings failed verification." | 1 |

### 9.3 README

A `### InvestmentBalanceHoldingMigration` section under "Import tooling": usage line, what is converted, the exit-code table, the flagged-entry options, and the procedure: stop the app; copy `data/data-investment.json` (LocalJson) or download it from Google Drive (GoogleDrive provider) and keep that copy as the backup; dry run on the copy; fix and rerun until clean; `--write`; swap the file in (or upload it); restart the app. States that the tool refuses the live file and that restarting the app never runs it.

## 10. Error Handling

| Case | Behaviour |
|---|---|
| Holding not found | `Holding '<b>/<p>/<a>' not found.`; run not written; exit 1 |
| Non-Buy transaction, credit, corporate action, realised gain, Buy with tax withheld | `Can't migrate '<asset>': it has <…>.`; not written; exit 1 |
| Already tracked by Balance | "already migrated, skipped"; not a failure; others still convert |
| Flagged entries, no `--quantity-at` | Both values listed; not written; exit 1 (dry run too) |
| Before/after differs by more than 0.01 | Block shows both figures and "differs by"; repository rollback; not written; exit 1 |
| Live data file | "Refusing to migrate the live data file. Pass a copy."; exit 1; nothing read |
| Data file missing or unreadable | "Data file not found at '<path>'." / "Couldn't read <path>: <reason>."; exit 1 |
| Write fails (locked, permissions, disk) | `LocalJsonStorage` deletes its staged file and the original stays whole; the repository restores the in-memory document; "Couldn't write <path>: <reason>." and "Backup kept at <backup>."; exit 1 |
| Backup fails | Thrown by `MigrationBackup.Create` inside the first write, before any staging: reported as a write failure, file unchanged |
| Invalid arguments | Usage on stderr; exit 2 |

## 11. Testing Strategy

AC ids: the F05 checkboxes become `P69-F05-balance-holding-migration-tool-01` … `-11` in PRD order, and the cross-feature bullet "Holdings converted by the F05 tool…" becomes `P69-CF-cross-feature-07` (PR 1's docs commit). Integration tests use temp files only (`Path.GetTempPath()` / `Directory.CreateTempSubdirectory()`), never `data/*.json`; clock `TestClock.At(...)` (London zone). Every class declares its `Category` trait.

**Test files**

| Test File | Test Type | Target |
|---|---|---|
| `Tests/Financial.Investment.Domain.Tests/Rules/BalanceHoldingConversionTests.cs` (PR 1, new) | Unit | Blockers and text, deposits, entry values, flags, bases, references |
| `Tests/Financial.Investment.Domain.Tests/Domain/AssetBalanceConversionTests.cs` (PR 1, new) | Unit | Apply order, all-or-nothing, mode switch past the lock |
| `Tests/Financial.Investment.Infrastructure.Tests/Services/BalanceHoldingMigrationServiceTests.cs` (PR 1, new) | Integration (AC) | Real `InvestmentJsonRepository` on a temp file (`PersistedInvestmentFile`, `RecordingJsonStorage` for write counts and failures), `RecordingTelemetryTracer`, `RecordingLogger`; reload from disk |
| `Tests/Financial.Shared.Infrastructure.Tests/Persistence/LiveDataFileGuardTests.cs` (PR 2, moved) | Integration | Both live paths, case and dot segments, a copy with the same name, no repository root |
| `Tests/Financial.Shared.Infrastructure.Tests/Persistence/MigrationBackupTests.cs` (PR 2, moved) | Integration | Timestamp from the pinned clock, suffix on collision, missing file |
| `Tests/Financial.CashFlowSpreadsheetImport.Tests/CommandLine/MigrateCommandTests.cs` (PR 2, modified) | Integration | Passes a clock; behaviour unchanged |
| `Tests/Financial.InvestmentBalanceHoldingMigration.Tests/CommandLine/MigrationArgumentsTests.cs` (PR 3, new) | Unit | Grammar |
| `Tests/Financial.InvestmentBalanceHoldingMigration.Tests/Reporting/MigrationReportFormatterTests.cs` (PR 3, new) | Unit | Every status and outcome line |
| `Tests/Financial.InvestmentBalanceHoldingMigration.Tests/BackingUpJsonStorageTests.cs` (PR 3, new) | Integration | Backup on first write only, none on read |
| `Tests/Financial.InvestmentBalanceHoldingMigration.Tests/CommandLine/BalanceHoldingMigrationCommandTests.cs` (PR 3, new) | Integration (AC) | End to end over a temp folder with a fake repository root (`Financial.slnx`, `data/`), captured `StringWriter`s, exit codes |
| `Tests/Financial.Api.Tests/ExceptionMappingTests.cs` (PR 1, modified) | Integration | `MigrationAbortedException` listed as handled in the service layer |

**Key functions**

| Test Function | Description | Assertions |
|---|---|---|
| `Plan_BuysOnly_IsConvertible` / `Plan_Blockers_AreCountedAndDescribed` (Theory: Sell, Fee, Deposit, credit, split, realised gain, Buy with withheld) | §8.1 | `Any`, literal `Describe()` ("2 sells, 1 credit") |
| `Plan_Deposit_KeepsIdDateAndRoundsAmountAndFees` | 3 × 333.335, fees 0.004 and 1.235 | Amount 1000.01, fees 0 / 1.24, same id and `DateTime` |
| `Plan_Entry_IsUnitValueTimesUnitsOnItsDate` | Buys on 01/09 and 01/10, snapshot 15/09 at 1,050.00 | 1050.00 × 1 = 1,050.00; reference `migrated: unit value 1050 × 1 units` |
| `Plan_SnapshotBeforeFirstBuy_IsZero` | §8.2 | 0.00 |
| `Plan_RetrievedAfterADeposit_IsFlaggedWithBothValues` | Snapshot 31/10, retrieved 05/11 (London), Deposit 03/11 of 1,000.00; 10 → 11 units; unit 1,004.545454 | Date value 10,045.45; retrieved value 11,050.00 − 1,000.00 = 10,050.00; flagged |
| `Plan_RetrievedSameDayOrNoUnitChange_IsNotFlagged` | §8.2 | Not flagged |
| `Plan_Basis_ChoosesTheValue` (Theory) / `Plan_NoBasisWithFlags_HasUnresolvedFlags` | §8.2 | Chosen value, reference suffix ` − 1000.00` |
| `Plan_LongUnitValue_ReferenceFitsTheNoteLimit` | N with 28 digits | Length ≤ 100, N rounded |
| `ConvertToBalanceTracking_ReplacesBuysAndPricesAndSwitchesMode` | §8.3 | Literal Deposits, entries with `ProviderValuation`, kept `RetrievedAt`, `IsTrackedByBalance`, `RemainingInvested` |
| `ConvertToBalanceTracking_Blocked_ThrowsAndChangesNothing` / `…_AlreadyBalance_Throws` / `…_UnresolvedFlags_Throws` / `…_InvalidRow_ChangesNothing` | §8.3 | Message literals; transactions, snapshots and method unchanged |
| `MigrateAsync_DryRun_ReportsAndWritesNothing` | `RecordingJsonStorage` | Write count 0; asset re-read from the repository unchanged; outcome `DryRun` |
| `MigrateAsync_VerificationFails_NotWrittenAndRolledBack` | Buy after the latest price | `VerificationFailed`, "differs" figures, write count 0, `Warning` with type only |
| `MigrateAsync_StorageFails_PropagatesAndChangesNothing` | `failWrites: true` | Exception type, `ShouldHaveFailedSpan<IOException>("Investment.BalanceHoldingMigrationService.MigrateHoldings")`, file unchanged |
| `MigrateAsync_DuplicateHolding_IsConvertedOnce` | Assumption 8 | One block |
| `TryParse_…` (Theory) | §8.5 | Parsed values or refusal |
| `Format_…` per status and outcome | §9 | Literal lines |
| `Write_FirstCall_BacksUpThenWrites` / `…_SecondCall_DoesNotBackUpAgain` / `Read_NeverBacksUp` | Decorator | Sibling file content equals the original; one backup |

**Acceptance (PRD Section 9, F05)**

| AC | Test (PR) |
|---|---|
| -01 One Deposit per Buy, same id, date, amount | `MigrateAsync_Write_ConvertsEveryBuyToADeposit` (1): two holdings shaped like Inco and Grão, reloaded from disk |
| -02 Entry = unit price × units on its date within 0.01, keeps date and retrieved-at | `MigrateAsync_Write_ConvertsEveryPriceToABalanceEntry` (1) |
| -03 Original unit value in the source reference | `MigrateAsync_Write_KeepsTheUnitValueInTheSourceReference` (1) |
| -04 Flagged with both values; write refused until an option is passed | `Run_FlaggedEntryWithoutQuantityAt_ListsBothValuesAndRefusesToWrite` (3, exit 1, file unchanged) + `Run_FlaggedEntryWithQuantityAt_Writes` (Theory over both options) (3) |
| -05 Invested and current value match within 0.01 and are shown | `MigrateAsync_Write_InvestedAndCurrentValueMatch` (1) + `Run_DryRun_ShowsInvestedAndCurrentValueBeforeAndAfter` (3) |
| -06 Dry run leaves the file byte-for-byte unchanged | `Run_WithoutWrite_LeavesTheFileByteForByteUnchanged` (3): SHA-256 before and after, no backup, no `.tmp` |
| -07 Sell, credit, CA or realised gain stops the run, exit 1, nothing written | `Run_HoldingThatCannotBeMigrated_ExitsOneAndWritesNothing` (Theory: Sell, credit, split, realised gain) (3) |
| -08 Already Balance → "already migrated", skipped | `Run_AlreadyMigratedHolding_IsSkippedAndOthersConvert` (3) |
| -09 Live file refused; backup before any write | `Run_LiveDataFile_IsRefused` (3) + `Run_Write_BacksUpBeforeWriting` (3): backup content equals the original |
| -10 Write failure leaves the original unchanged | `Run_WriteFails_LeavesTheOriginalFileUnchanged` (3): data file read-only, exit 1, original bytes, backup kept |
| -11 Restart reminder after a write | `Run_Write_PrintsTheRestartReminder` (3) |

**Cross-feature:** `P69-CF-cross-feature-07` → `MigrateAsync_Write_ReloadedHoldingIsTrackedByBalanceWithDepositsAndEntries` (1): after the write, `PersistedInvestmentFile.ReloadAsset` (the same `InvestmentLoader.LoadSync` path the API runs at startup) returns a holding with `IsTrackedByBalance`, only Deposit transactions with the converted amounts, entries with source `ProviderValuation`, `RemainingInvested` = Σ Deposits + fees, and `HoldingValuationCalculator` current value = latest entry + later Deposits.

**Not added:** no Playwright spec and no API test (no wire change). The tool is never run against real data in tests.

**Manual check (before PR 3 merges):** dry run on a temp copy of the investor's file for Inco and Grão; the PR body states only counts and pass/fail, never live values (memory: no live-data details in PRs).

## 12. Assumptions and Decisions (Batch Mode, auto-accepted)

Each point is one the PRD did not settle, resolved by the Auto-Accept row "Technical decisions with a clear recommendation" unless noted. Items marked **Conflict** differed from the PRD's wording; the user accepted every recommendation on 2026-12-01 and the PRD was aligned to them.

1. **Conflict (PRD §6 vs §9 AC -04):** §6 converts a flagged snapshot with the snapshot-date quantity and lists both values; §9 says the run refuses to write until one of two quantity options is passed. **Recommendation: the §9 reading.** A flagged entry blocks `--write` (and makes the dry run exit 1) until `--quantity-at snapshot-date` or `--quantity-at retrieved-at` is passed; both values are always listed. Reason: only the investor knows whether they divided by the count on the snapshot date or on the day they entered it, and under §6 alone a flagged latest entry would usually fail the current-value check anyway (§8.4). The option applies to every flagged entry of the run; for different choices per holding, run the tool once per holding on the same copy.
2. **Conflict (PRD success metric 5 "every converted entry equals unit price × units held on its date"):** true for unflagged entries and under `snapshot-date`; under `retrieved-at` a flagged entry is unit price × retrieved-at units less the Deposits in between (§4), so the entry still means the balance at the end of its date. The source reference shows the deduction.
3. **Current-value check is strict, as the PRD says.** A Buy dated after the latest price makes before (stale unit price × units) and after (latest entry + Deposit amounts) differ, and the run fails. The investor records a current price first. Not relaxed, because a pass there would hide a wrong number.
4. **A price dated before the first Buy converts to 0.00** and is kept (the PRD converts every snapshot); the block lists it with 0 units.
5. **Unit value in the reference** is written as stored; only if the reference would exceed the 100-character note limit (F03) is it rounded to fit, keeping at least 8 decimals, so the entry stays editable in Balance history.
6. **A Buy with tax withheld blocks the holding:** a Deposit has no IR withheld (F02), and folding it into fees would change the figures silently. None is expected for Inco or Grão.
7. **Fees below 0.01 become 0** exactly as the PRD says (not `ToCents`, which would round 0.005–0.0099 up); larger fees use `ToCents`.
8. **Identifiers:** `broker/portfolio/asset`, split on the first two `/`; matching is exact and case-sensitive like the API's; a holding named twice is converted once.
9. **Active scope only:** a Historic (archived) holding is reported as not found.
10. **Whole-document write:** the tool loads through `InvestmentLoader.LoadSync`, so the load-time backfills apply and are saved with the conversion, as the app's next save would do anyway.
11. **Exit code 2** for invalid arguments (PRD defines only 0 and 1), matching `CashFlowSpreadsheetImport`; the live-file refusal is 1, like `migrate`.
12. **Retrieved-at date** uses the host's local zone (`TimeProvider.LocalTimeZone`), like every "today" in the app; a snapshot with a default or earlier `RetrievedAt` is never flagged.
13. **Every price source is converted** to `ProviderValuation`, not only `Manual` ones (PRD: "each price snapshot").
14. **Moved helpers:** `LiveDataFileGuard` and `MigrationBackup` move to `Financial.Shared.Infrastructure/Persistence` (PRD only asked for a path parameter) so the Investment tool does not reference a CashFlow tool; `MigrationBackup` gains a `TimeProvider` because Shared.Infrastructure is scanned by `ProductionClockReadsTests`.
15. **AC ids and ticks:** `P69-F05-balance-holding-migration-tool-01` … `-11` and `P69-CF-cross-feature-07`, added in PR 1's docs commit; the boxes ticked in PR 3's own docs commit (memory: ticks ride in the last PR).
16. **Slicing:** PR 1 is the conversion use case, a compatibility boundary proven by Domain and temp-file Integration tests (its caller arrives in PR 3, as F08 PR 3's Domain building block did); PR 2 is a behaviour-preserving move; PR 3 is the working tool. Putting PR 2 into PR 3 would be 10 non-test code files.
17. **No code comments or XML docs** in new code; the tool has no OpenAPI surface, so no `///` is needed anywhere.
18. **Wave 4 overlap:** F04 (built in parallel) may change `HoldingValuationCalculator` and touch `Asset.cs`. F05 only adds a method and two constants to `Asset.cs` and reads the calculator; whichever merges second rebases. If F04 makes `HoldingValuation.CostOfUnitsHeld` the remaining invested for balance holdings, the `??` in §8.4 still yields the same figure.
19. **No `context.md` change;** README documents the tool (§9.3).

## 13. Build record (binding; supersedes earlier sections it contradicts)

1. **Built in PR 1** (conversion use case). Differences from §4, §5 and §8:
    - The source-reference rounding (Assumption 5) is not built: a `decimal` unit value and unit count are each at most 29 significant digits, so `migrated: unit value N × Q units` plus the deduction suffix stays at or under the 100-character note limit in any realistic case, and the rounding loop would be unreachable code. A test pins a 28-decimal unit value written in full.
    - A snapshot whose `RetrievedAt` is the default (saved before retrieved-at existed) takes its own date as the retrieved date, so it is never flagged and converting it can't overflow in a zone behind UTC (Assumption 12).
    - Verification reads invested from `HoldingValuation.CostOfUnitsHeld`: F04 merged first, so it is already the remaining invested amount for a balance holding and the `??` of §8.4 is not needed.
    - The report's per-holding counts (`BuyCount`, `AmountBought`, `DepositCount`, `AmountDeposited`) and `MigrationFigures(Invested, CurrentValue)` before and after are on `HoldingMigrationResultDTO`; `ConvertedCount`, `FailedCount` and `FlaggedCount` are derived on the report.
    - `ExceptionMappingTests` exempts the service's private `MigrationAbortedException` by reflection (`GetNestedType`), since the scanner also sees private nested types.
    - Built tests: §11's Domain and service tests, including AC -01, -02, -03, -05 (service part) and CF-07; -04, -06 to -11 follow with the tool in PR 3.

2. **Built in PR 2** (shared data-file helpers), as §5 describes. `LiveDataFileGuard` and `MigrationBackup` moved to `Financial.Shared.Infrastructure/Persistence` with history (`git mv`); the guard takes the live file's relative path (`CashFlowDataFile`, `InvestmentDataFile`) and the backup a `TimeProvider`, its timestamp formatted in invariant culture. `MigrateCommand.Run` gains a `TimeProvider clock`; `Program.cs` passes `TimeProvider.System`. The guard and backup tests moved to `Tests/Financial.Shared.Infrastructure.Tests/Persistence`, the backup tests pin the clock and assert the exact file names, and one test covers the Investment path. No behaviour change for `CashFlowSpreadsheetImport`.

3. **Built in PR 3** (the tool). Differences from §5, §8.6 and §9:
    - `MigrationReportFormatter.Format(report, basis, dataPath, backupPath)` takes the run's `--quantity-at` choice so a flagged entry marks the value used; the per-figure "ok" or "differs by X" verdict comes from `BalanceHoldingMigrationService.Agrees`, the same 0.01 rule the service applies, and the outcome counts use the report's `FailedCount`.
    - `Program.cs` sets the console output to UTF-8, so the "→", "×" and "—" of §9 print correctly in a Windows terminal.
    - A blocked holding prints its "Can't migrate" line and `Buys → Deposits  N → —`; an already-migrated holding prints only its status line.
    - The write-failure test (AC -10) holds the data file open for reading, which makes the staged file's move fail on Windows, the platform of the backend CI job.
    - Manual check done before the PR: a dry run on a temporary copy of the live data file for Grão ARCA and Inco was clean (exit 0, both holdings within 0.01 before and after, no flagged entries, file hash unchanged, no backup).
