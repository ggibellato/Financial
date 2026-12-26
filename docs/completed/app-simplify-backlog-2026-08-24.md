
# Simplify Issues Workflow

> **Closed and archived 2026-12-26.** 39 of the 40 items were resolved or accepted. The last one,
> #33, was in the WPF app, which has been removed (ADR-002), as were the WPF follow-ups noted under
> #26, #29 and #31. The text below is kept as written; its paths predate the move of the source under
> `src/`.

Below is a list of issues found by the `/simplify` skill. Issues will be addressed one at a time, each in its own branch and PR. When starting, ask “Which ISSUE should I work on now?” and I will respond with the issue text or number. When the implementation is complete and the PR is ready for review, wait for my review; after I approve, update this document by marking the issue as Resolved, adding the date and time it was resolved, adding a link to the PR, and providing a summary of how many issues remain open by Priority. To facilitate review, PRs must not modify more than 8 source code files (test files are excluded from this count). If a change would exceed this limit, split it into multiple PRs while keeping each PR focused on a single issue.

# SOLID / DRY / YAGNI / DDD Backlog — 2026-08-24

Whole-repo `/simplify` audit, not a diff review. Five parallel agents each covered one slice of the
codebase (Investment, CashFlow, Shared/Integrations/Tools, Presentation, Financial.Web), checked against
SOLID, DRY, YAGNI, DDD — quality/design only, not correctness bugs (that's `/code-review`'s job).
**Report only — nothing below has been fixed.** Decision at the time: no fixes applied this pass; revisit
and scope into branches/PRs later.

Each item is numbered for tracking, has a checkbox, and a `Priority` tag (`High` / `Medium` / `Low`).
Check an item off once it's actually fixed (not just filed into a PR).

`useAsyncResource` bypassed by most hooks is **not** listed below — already tracked and accepted in
`docs/app-known-issues-backlog.md` §5, unchanged by this pass.

---

## Investment context

Overall well-factored — rich entities, DIP respected, ISP actively practiced (`ITransactionService`/
`ITransactionQueryService` split). Exceptions:

- [x] **1. `Transaction`/`Credit` don't validate their own fields.** `Priority: High`
  **Resolved 2026-08-25** — [PR #585](https://github.com/ggibellato/Financial/pull/585)
  `Financial.Investment.Domain/Entities/Transaction.cs:40-48` and `Credit.cs:16-22` floor only `Fees`;
  `Quantity`, `UnitPrice`, `Credit.Value` accept negative/zero, unlike `AssetPriceSnapshot.Create` one
  file over. A bad value silently corrupts `AveragePrice`, `RealizedCapitalGain` and every XIRR series
  built from it. Fix: same `Validate*`-then-throw pattern as `AssetPriceSnapshot`.

- [x] **2. Two services skip the mandatory observability shape.** `Priority: Medium`
  **Resolved 2026-08-25** — [PR #600](https://github.com/ggibellato/Financial/pull/600). Documented
  the carve-out rather than instrumenting: both wrap `Domain/Rules` calculators (`ProfitCalculator`/
  `XirrCalculator`) that are pure, deterministic, and explicitly engineered to never throw for any
  input, called per-row in a hot rendering path (`PortfolioAssetSummaryRowViewModel`) where
  span/logger overhead would add cost with a permanently-dead `catch` block to show for it.
  `ProfitCalculationService.cs` and `XirrCalculationService.cs` have no `ITelemetryTracer`/`ILogger`,
  unlike the other ~23 services in the two contexts (`docs/rules/implementation.md` §"Public service
  methods must make failure observable"). Fix: wire in the standard span/log pattern, or document the
  carve-out explicitly if intentional.

- [x] **3. `NavigationMapper.CalculateTotals` is Domain logic living in Application.** `Priority: Medium`
  **Resolved 2026-08-25** — [PR #601](https://github.com/ggibellato/Financial/pull/601). Moved
  verbatim to `Financial.Investment.Domain/Rules/AssetTotalsCalculator.cs`, all 4 call sites
  updated, new dedicated test class added.
  `Financial.Investment.Application/Services/NavigationMapper.cs:139-153`, called from 4+ sites,
  re-derives bought/sold/credits totals independently of `Transactions`' own incremental tracking. Fix:
  promote to `Domain/Rules` with its own test class, per the extraction bar `XirrCalculator`/
  `ProfitCalculator` already meet.

- [x] **4. Net-invested/gross-bought scope selection duplicated.** `Priority: Medium`
  `PortfolioAssetSummaryService.cs:44-46,65-67` and `BrokerBreakdownService.cs:45-47,66-73` both
  hand-implement the identical `Historic ? GrossBought : NetInvested` branch. Fix: one shared selector
  keyed by `InvestmentScope`.
  **Resolved 2026-08-25** — [PR #602](https://github.com/ggibellato/Financial/pull/602)

- [x] **5. `TreeNodeDTO.Metadata` is a stringly-typed dictionary duplicating already-typed DTOs.** `Priority: Low`
  `NavigationMapper.cs:9-75` builds a `Dictionary<string, object>` with hand-typed keys (`"BrokerName"`,
  `"PositionType"`, …), consumed via runtime cast in
  `Financial.App/ViewModels/Investment/TreeNodeViewModel.cs:49,92-94` — duplicating
  `BrokerNodeDTO`/`PortfolioNodeDTO`/`AssetNodeDTO`, which already exist. Fix: reuse the typed DTOs
  directly, or at minimum named constants for the keys.
  **Resolved 2026-08-25** — [PR #603](https://github.com/ggibellato/Financial/pull/603) (named
  constants for the keys, chosen over a full typed-DTO replacement — see PR description)

- [x] **6. `PriceService` mixes manual price CRUD with a live-price read-through cache.** `Priority: Low`
  Fallback + compensating rollback, ~300 lines / 13 methods, `Financial.Investment.Application/Services/PriceService.cs`.
  Code is well-commented and the rollback logic carries real institutional knowledge that a split must
  preserve — low urgency.
  **Resolved 2026-08-25** — [PR #604](https://github.com/ggibellato/Financial/pull/604) (split into
  `IAssetPriceHistoryService` and `IAssetPriceLookupService`, rollback logic moved verbatim)

## CashFlow context

- [x] **7. `Expense`/`RecurringBill` don't enforce their own invariants.** `Priority: High`
  **Resolved 2026-08-25** — [PR #596](https://github.com/ggibellato/Financial/pull/596)
  `Financial.CashFlow.Domain/Entities/Expense.cs:46-102` validates payment shape only —
  description-required/value-non-zero checks live solely in `ExpenseService.ValidateFields`
  (`Financial.CashFlow.Application/Services/ExpenseService.cs:212-266`). Same gap on `RecurringBill.cs:20-39`
  (`MinDueDay`/`MaxDueDay` and description-required live in `MensaisService.cs:13-14,35-43`). Confirmed
  bypassable: `Tools/CashFlowSpreadsheetImport/SheetImporters/MonthlyExpenseSheetImporter.cs`,
  `.../MensaisSheetImporter.cs` and `EntityReferenceMigrator.cs` call `.Create()` directly, skipping the
  service. Every other entity in this context enforces its own invariant in `Create`
  (`Bank.cs:17`, `Category.cs:17`, `IncomeSource.cs:17`, `CreditCard.cs:16`, `InvestmentAccount.cs:26`,
  `ReserveBucket.cs:16`) — these two are the outliers. Fix: move the checks onto the entities, following
  the `MinRoundUpAmount`/`MaxRoundUpAmount` pattern already in `Expense.cs:8-9,187-190`.

- [x] **8. Round-up eligibility rule split across two layers.** `Priority: Medium`
  `Expense.SetRoundUpAmount` (`Expense.cs:168-194`) enforces the amount range; "payment-source bank must
  have `RoundUpEnabled`" is enforced separately in `ExpenseService.ValidateRoundUpEligibility`
  (`ExpenseService.cs:268-279`), called before `Expense.Create`. Fix: fold into `SetRoundUpAmount` using
  the entity's own `PaymentSourceBank` reference; delete the service-side check.
  **Resolved 2026-08-25** — [PR #605](https://github.com/ggibellato/Financial/pull/605)

- [x] **9. `AnnualSummaryService` is a 625-line god class.** `Priority: Medium`
  `Financial.CashFlow.Application/Services/AnnualSummaryService.cs` mixes category-totals reporting,
  investment annual-diff computation, income-group summarization and historic multi-year averaging —
  four independent reasons to change. Fix: split into
  `CategorySummaryService`/`InvestmentAnnualResultService`/`IncomeSummaryService`/`HistoricAverageService`.
  **Resolved 2026-08-25** — [PR #606](https://github.com/ggibellato/Financial/pull/606)

- [x] **10. Compensating-rollback dance copy-pasted 4x.** `Priority: Medium`
  `ReserveService.cs:53-80,137-154` and `CardStatementService.cs:105-134,167-194` all repeat the
  identical `try { apply-and-save } catch { rollback-and-save; throw }` shape. Fix: extract one
  Application-layer helper, e.g. `ApplyWithCompensationAsync(apply, rollback)`.
  **Resolved 2026-08-25** — [PR #607](https://github.com/ggibellato/Financial/pull/607) (actual
  count was 6x — `IncomeService.cs`'s two occurrences were missed by the original count)

- [x] **11. Silent exception swallow with no logger.** `Priority: Medium`
  `Financial.CashFlow.Infrastructure/Services/FrankfurterExchangeRateProvider.cs:19-34` catches broadly
  and returns `null` with no `ILogger` field at all — violates `docs/rules/implementation.md`'s
  "swallowing? log the exception type" rule. Fix: inject `ILogger<FrankfurterExchangeRateProvider>`, log
  `ex.GetType().Name`.
  **Resolved 2026-08-26** — [PR #616](https://github.com/ggibellato/Financial/pull/616)

- [x] **12. `TithePercentage` business rule sits in Application, not Domain.** `Priority: Low`
  `Financial.CashFlow.Application/Services/TitheService.cs:10,33` — a stateless calculation with no I/O,
  the same shape `Domain/Rules/AnnualResultCalculator.cs` already covers for a structurally identical
  case. Fix: move constant + computation into a `Domain/Rules/TitheCalculator`.
  **Resolved 2026-08-25** — [PR #581](https://github.com/ggibellato/Financial/pull/581) (landed as a
  byproduct of P36-F02, not a dedicated PR for this issue). `Financial.CashFlow.Domain/Rules/TitheRule.cs`
  already has `Percentage`/`CalculateTithe`/`NetOfTithe` with its own tests; `TitheService` and
  `IncomeService` both consume it — no duplication left.

## Shared / Integrations / Tools

`Financial.Shared.Abstractions`/`Financial.Shared.Infrastructure` are clean (`IJsonStorage`/`ISyncStatusProvider`/
`ITelemetryTracer` seams, deliberate `DebouncedJsonStorage` state machine, `NoOpTelemetryTracer` null
object). Problems concentrate in `Integrations/WebPageParser` and the CashFlow migration tools:

- [x] **13. `Integrations/WebPageParser` references `Financial.Investment.Domain` — a genuine architecture violation.** `Priority: High`
  **Resolved 2026-08-25** — [PR #586](https://github.com/ggibellato/Financial/pull/586) (asset-quote path),
  [PR #587](https://github.com/ggibellato/Financial/pull/587) (dividend path, dropped `ProjectReference`,
  added `Financial.Architecture.Tests` regression guard). Split into two PRs to stay under the 8-file cap.
  `Integrations/WebPageParser/WebPageParser.csproj:16` has a direct `ProjectReference` to Investment
  Domain; `GoogleFinance.cs`, `StatusInvest.cs`, `DadosMercadoDividend.cs` return/consume
  `AssetValueSnapshot`/`DividendValue`/`DividendType` directly. CLAUDE.md is explicit: `Integrations/`
  projects carry no bounded-context types. Same shape as the `GoogleFinancialSupport` layering inversion
  closed 2026-08-23 (`docs/app-known-issues-backlog.md` §1) — this is its sibling, not yet found. Fix:
  have `WebPageParser` return plain primitives/its own DTO; move the mapping into
  `Financial.Investment.Infrastructure/Services/GoogleFinanceService.cs`, `StatusInvestFinanceService.cs`,
  `AssetSnapshotSourceAdapter.cs`, `DividendDataSourceAdapter.cs`, which already sit at the right layer
  for it. Drop the `ProjectReference`.

- [x] **14. Duplicate exponential-backoff retry policy.** `Priority: Medium`
  `Integrations/GoogleCore/GoogleRetryPolicy.cs:9-54` and
  `Financial.Shared.Infrastructure/Resilience/TransientRetryPolicy.cs:7-41` independently implement the
  same backoff math. Fix: one shared retry primitive parameterized by a retry predicate;
  `GoogleRetryPolicy` supplies its Google-specific predicate.
  **Resolved 2026-08-26** — [PR #617](https://github.com/ggibellato/Financial/pull/617). Extracted
  `Financial.Shared.Abstractions/Resilience/RetryPolicy.cs`; both callers became thin wrappers
  supplying their own `isRetryable` predicate, keeping their distinct exhaustion behavior (wrap vs.
  propagate) and exact existing public API.

- [x] **15. Divergent OTLP exporter config for traces/metrics vs. logs.** `Priority: Medium`
  `Integrations/Observability/ObservabilityServiceCollectionExtensions.cs:78-89` (`ConfigureOtlpExporter`,
  `internal`) is the one documented place that knows the Langfuse protocol switch and Basic-Auth header
  construction; `SerilogObservabilityExtensions.cs:20-24` can't reach it (it's `internal`) and
  re-implements a smaller version that never applies the Langfuse branch — already drifted. Fix: share
  one method (promote visibility or extract a small resolver) for both call sites.
  **Resolved 2026-08-26** — [PR #618](https://github.com/ggibellato/Financial/pull/618). This was a
  live bug, not just duplication: with `Backend: Langfuse`, logs went out over plain gRPC with no auth
  header while traces/metrics correctly used HTTP+Basic-Auth. Extracted `OtlpExporterSettingsResolver`
  (the two exporter option types are incompatible, so a single shared method signature wasn't
  possible); added tests proving both paths now agree, closing the coverage gap that let this drift.

- [x] **16. Four `*ReferenceMigrator` classes duplicate a ~40-line load/context-build block.** `Priority: Low`
  `Tools/CashFlowSpreadsheetImport/Migrations/{EntityReferences,ReserveBucketReferences,CreditCardReferences,CategoryReferences}/*ReferenceMigrator.cs` —
  each repeats deserialize-collections + build-`ReferenceResolutionContext` + rehydrate near-verbatim.
  Fix: extract the load/context-build sequence into `RawJsonMigrationHelpers`.
  **Resolved 2026-08-26** — [PR #619](https://github.com/ggibellato/Financial/pull/619). Added
  `BuildContext`/`AddBaseCollections`/`SaveAndReturn` to `RawJsonMigrationHelpers`; the
  "deserialize collections" step itself stays per-migrator (bootstrap-vs-plain genuinely differs, e.g.
  `ReserveBucketReferenceMigrator` never loads CreditCards). Net effect is a modest −13 lines
  codebase-wide (54 lines removed from the 4 migrators, 42 added to the helpers file, which already
  existed at 54 lines) — the real win is one shared place for the mechanical wiring, not line count;
  see PR discussion for the full breakdown.

- [x] **17. `RewriteCardField`/`RewriteCategoryField` duplicate single-field JSON rename logic.** `Priority: Low`
  `CreditCardReferenceMigrator.cs:208-239`, `CategoryReferenceMigrator.cs:149-169`. Fix: one
  `RawJsonMigrationHelpers.RewriteField(...)` helper.
  **Resolved 2026-08-26** — [PR #620](https://github.com/ggibellato/Financial/pull/620)

- [x] **18. Six `*MigrationSummary` classes duplicate the same counter + `Render()` shape.** `Priority: Low`
  `Tools/CashFlowSpreadsheetImport/Migrations/{Banks,Categories,CreditCards,IncomeSources,ReserveBuckets,InvestmentAccounts}/*MigrationSummary.cs`.
  Fix: shared base with `SeededCount`/`AlreadyPresentCount`/`RenderHeader` + a generic
  `RenderUnresolved<T>` helper.
  **Resolved 2026-08-26** — [PR #621](https://github.com/ggibellato/Financial/pull/621)

- [x] **19. Reflection-based `SetId` bypasses Domain entity encapsulation.** `Priority: Low`
  `Tools/CashFlowSpreadsheetImport/Migrations/RawJsonMigrationHelpers.cs:52-53`. Migration-only code
  path — fine as-is unless a new migrator needs the same trick, which is the signal to add a proper
  `Reconstitute` factory instead.
  **Accepted as-is 2026-08-26** — no code change. The audit's own text already concluded this needs no
  fix now; revisit only if a new migrator needs the same trick.

- [x] **20. Meaningless parameter name in `GoogleSheetValueParser.ToDecimal`.** `Priority: Low`
  `Integrations/GoogleSheets/GoogleSheetValueParser.cs:7` — `ToDecimal(object toDecimal)`. Fix: rename
  to `rawCellValue`.
  **Resolved 2026-08-26** — [PR #622](https://github.com/ggibellato/Financial/pull/622)

- [x] **21. `Tools/CashFlowSpreadsheetImport/Program.cs` is a 350-line top-level script.** `Priority: Low`
  Expected breadth for a migration CLI composition root — only worth splitting if it grows further.
  **Accepted as-is 2026-08-26** — no code change. The audit's own text already concluded this needs no
  fix now; revisit only if the file grows further.

## Presentation — Financial.Api

Mostly clean — thin controllers, correct constructor guards, no business logic leaking in. Small items:

- [x] **22. `DividendsController` catches bare `Exception` instead of using the shared middleware.** `Priority: Medium`
  **Resolved 2026-08-25** — [PR #597](https://github.com/ggibellato/Financial/pull/597). The
  controller's `catch (Exception ex)` stays (a genuine trust-boundary — the underlying web-scraper
  data source can throw anything, with no reliable way to distinguish an unknown ticker from a
  transient failure — and `DividendService.cs` is bypassed by the stub-based endpoint tests, so
  the translation can't move there), but it now throws a typed `DividendNotFoundException` instead
  of hand-building the `Problem(...)` result; the middleware maps it to 404 like every other
  controller's exceptions.
  `Financial.Api/Controllers/DividendsController.cs:45-55,76-85,88-101` — every other controller relies
  solely on `DomainExceptionMappingMiddleware`. Fix: throw a typed `DividendNotFoundException`, map it in
  the middleware, delete the controller's try/catch.

- [x] **23. Duplicated sync-status resolution.** `Priority: Low`
  **Resolved 2026-08-25** — [PR #598](https://github.com/ggibellato/Financial/pull/598)
  `DiagnosticsController.cs:70-75` and `SyncStatusController.cs:38-41` implement the identical
  `is ISyncStatusProvider ? GetStatus() : Idle` fallback, byte-for-byte. Fix: one shared
  helper/extension method.

- [x] **24. Dead null-checks on non-nullable DTOs.** `Priority: Low`
  **Resolved 2026-08-25** — [PR #599](https://github.com/ggibellato/Financial/pull/599). Made the
  10 outlier `[FromBody]` parameters nullable (matching the ~20 other action methods that already
  did) instead of dropping the checks — converges on one established convention rather than
  leaving `CardStatementsController.MarkStatementPaid`'s non-nullable/no-check pattern as a second
  flavor. OpenAPI snapshot and frontend generated types regenerated to match.
  `CreditsController.cs:32-35,49-52,66-69`, `TransactionsController.cs:32-35`, `AssetsController.cs`,
  `AssetPricesController.cs` — `[ApiController]`'s implicit model-state validation already 400s these
  bodies before the action runs, since the parameters are declared non-nullable. Fix: match the sibling
  controllers that correctly declare the parameter nullable where the check is load-bearing, or drop the
  dead checks.

## Presentation — Financial.App (WPF)

Highest-value items here are the god ViewModels and one DIP crossing:

- [x] **25. `MonthlyViewModel` (1522 lines) and `AssetDetailsViewModel` (1545 lines) are god classes.** `Priority: High`
  **Resolved 2026-08-25** — Part A (`MonthlyViewModel`):
  [PR #588](https://github.com/ggibellato/Financial/pull/588) (Income),
  [PR #589](https://github.com/ggibellato/Financial/pull/589) (Expense),
  [PR #590](https://github.com/ggibellato/Financial/pull/590) (Cards),
  [PR #591](https://github.com/ggibellato/Financial/pull/591) (Bank Operations/Transfer/Adjustment).
  Part B (`AssetDetailsViewModel`):
  [PR #592](https://github.com/ggibellato/Financial/pull/592) (`PriceActionsTests.cs` backfill),
  [PR #593](https://github.com/ggibellato/Financial/pull/593) (PriceHistory),
  [PR #594](https://github.com/ggibellato/Financial/pull/594) (Credits),
  [PR #595](https://github.com/ggibellato/Financial/pull/595) (Transactions).
  Each owns full CRUD/state for several independent workflows behind one class. Fix: split into
  per-workflow child ViewModels composed by a slim coordinator — `AssetDetailsViewModel` already has a
  partial precedent in its `TransactionActions`/`CreditActions`/`PriceActions` split.

- [x] **26. `MainNavigationViewModelBase.cs` (668 lines) calls `MessageBox.Show` and constructs dialogs directly.** `Priority: Medium`
  `new MoveAssetDialog(...).ShowDialog()`, crossing the MVVM boundary the rest of the app's ViewModels
  keep clean. Fix: extract move/delete orchestration into a coordinator; inject an
  `IDialogService`/`IConfirmationService`.
  **Resolved 2026-08-27** — [PR #623](https://github.com/ggibellato/Financial/pull/623). Injected
  `IDialogService` (kept the 4 existing virtual test seams rather than extracting a coordinator — see
  PR description). Same pattern also exists, un-seamed, in `CreditsTabViewModel`,
  `PriceHistoryTabViewModel`, `TransactionsTabViewModel`, and `AssetDetailsViewModel.cs:456` — candidate
  follow-up, not covered by this fix.

- [x] **27. `ReservaViewModel.cs` (595 lines) bundles three independent workflows.** `Priority: Medium`
  Balance display, Income Split wizard and Withdrawal flow (with recursive overdraft confirmation) in
  one class. Fix: extract `IncomeSplitViewModel`/`WithdrawalViewModel` as child ViewModels.
  **Resolved 2026-08-27** — [PR #624](https://github.com/ggibellato/Financial/pull/624). It was actually
  four bundled workflows (an unmentioned Edit/Delete Movement region too); extracted only the two the
  backlog named, mirroring `MonthlyViewModel`'s existing child-ViewModel pattern. Balance display and
  Edit/Delete Movement stayed on `ReservaViewModel`.

- [x] **28. Stale-refresh guard duplicated 6x.** `Priority: Medium`
  `AnnualSummaryViewModel.cs`, `ControleMaeViewModel.cs`, `InvestmentSnapshotsViewModel.cs`,
  `MensaisViewModel.cs`, `MonthlyViewModel.cs`, `ReservaViewModel.cs` each hand-roll a
  request-id-guarded async refresh; `ViewModelBase.ExecuteSaveAsync` already extracts the equivalent for
  saves. Fix: add a matching `ExecuteRefreshAsync` to `ViewModelBase`.
  **Resolved 2026-08-27** — [PR #625](https://github.com/ggibellato/Financial/pull/625). Also closed a
  pre-existing gap: the stale-request-discard path had zero test coverage anywhere in the repo before
  this fix, across all 6 call sites.

- [x] **29. Decimal-input handler boilerplate copy-pasted ~15x.** `Priority: Low`
  Across `Views/CashFlow/*FormView.xaml.cs` and `Views/Investment/*Dialog.xaml.cs`/`*FormView.xaml.cs`
  (~45 identical lines each, delegating to `DecimalInputHelper`). Fix: a WPF attached behavior,
  mirroring `Behaviors/TreeViewDragDropBehavior.cs`.
  **Resolved 2026-08-27** — [PR #626](https://github.com/ggibellato/Financial/pull/626). Converted 15
  files (14 plain + `ExpenseFormView`'s signed variant). Left `EditReserveMovementFormView`/
  `EditEntryFormView`/`CreateEntryFormView` out of scope — they deliberately allow free-form negative
  input, never part of this duplicated pattern.

- [x] **30. Chart-builder duplication.** `Priority: Low`
  `CreditsChartBuilder.cs`/`TransactionsChartBuilder.cs`/`PriceHistoryChartBuilder.cs` repeat the same
  axis/label logic (including a duplicated `MinLabelWidth = 52` constant). Fix: shared
  `OxyPlotChartBuilderHelpers`.
  **Resolved 2026-08-27** — [PR #627](https://github.com/ggibellato/Financial/pull/627). Only
  Credits+Transactions actually shared the label-density logic; `PriceHistoryChartBuilder` shared just
  the value-axis construction (it uses a `DateTimeAxis`, no label thinning at all).

- [x] **31. Six near-identical "selectable option" ViewModels.** `Priority: Low`
  `CreditsFilterOptionViewModel`, `TransactionsFilterOptionViewModel`, `PriceHistoryFilterOptionViewModel`,
  `ChartTypeModeOptionViewModel`, `CreditsTypeModeOptionViewModel`, `CreditsChartTypeOptionViewModel` all
  repeat `Label` + typed `Value` + `IsSelected`. Fix: one generic `SelectableOptionViewModel<T>`.
  **Resolved 2026-08-27** — [PR #628](https://github.com/ggibellato/Financial/pull/628). A 7th
  near-identical class, `AssetClassFilterOptionViewModel`, was found but is genuinely different (no
  `IsSelected` — selection lives on a ComboBox `SelectedItem`) and stayed out of scope.

- [x] **32. Dialog close/unsubscribe boilerplate duplicated.** `Priority: Low`
  `CreditDialog.xaml.cs`, `MoveAssetDialog.xaml.cs`, `PriceDialog.xaml.cs`, `TransactionDialog.xaml.cs`
  each repeat the same `OnCloseRequested` (unsubscribe, set `DialogResult`, `Close()`). Fix: shared base
  `Window` or a small `DialogCloser.Attach(Window, viewModel)` helper.
  **Resolved 2026-08-27** — [PR #629](https://github.com/ggibellato/Financial/pull/629). Delegate-based
  `DialogCloser.Attach`, not a shared base `Window` — no shared interface or XAML changes needed.

- [ ] **33. Confirmation-dialog lambda retyped 4x in `App.xaml.cs`.** `Priority: Low`
  `App.xaml.cs:~79,85,90,95` — identical `MessageBox.Show(msg, "Confirm", YesNo, Question) == Yes`
  lambda for four ViewModel registrations. Fix: hoist to one local delegate; longer-term, an
  `IConfirmationDialogService`.

## Financial.Web

- [x] **34. Four form components duplicate the same Fluent `useStyles` block verbatim.** `Priority: Low`
  `TransferForm.tsx:21-48`, `BalanceAdjustmentForm.tsx:24-51`, `ExpenseForm.tsx:~41-74`,
  `IncomeForm.tsx:~25-46`. Fix: extract to a shared `formPanelStyles.ts` or a `<FormPanel>` component.
  **Resolved 2026-08-26** — [PR #608](https://github.com/ggibellato/Financial/pull/608)

- [x] **35. Near-identical "simple totals grid" components.** `Priority: Low`
  `BanksGrid.tsx`, `IncomingGrid.tsx`, `CategoryTotalsGrid.tsx`, and the non-management-column branch of
  `CardsGrid.tsx` all repeat the same section/table/total structure. Fix: one generic
  `<TotalsGrid columns={...} rows={...} />`.
  **Resolved 2026-08-26** — [PR #609](https://github.com/ggibellato/Financial/pull/609)
  (`CardsGrid.tsx` deliberately excluded — its branches carry row controls/banners the other three
  don't have, so it isn't actually a clean match; see PR description)

- [x] **36. `MonthlyPage.tsx` is a 470-line god component with field-mapping dictionaries as a symptom.** `Priority: Medium`
  The 4 dictionaries (`CREATE_FIELD_BY_FORM_FIELD` etc., `MonthlyPage.tsx:34-74`) exist only because
  `useExpenseForm`/`useIncomeForm` use separate create/edit field-name spaces, unlike every other form
  hook in the codebase. Fix: align those two hooks' field types with the rest of the codebase's
  single-field-set convention first (removes the dictionaries and the ternaries built around them), then
  split `MonthlyPage` by tab into per-workflow components.
  **Resolved 2026-08-26** — [PR #614](https://github.com/ggibellato/Financial/pull/614). Scoped to the
  field-naming unification only. Investigation found the "god component"/tab-split half of this issue
  is stale post-#34/#35 (which already extracted the real per-tab markup): what's left inline in
  `MonthlyPage.tsx` is only ~100 lines (form wiring, a cross-tab form-cancel coordinator, confirm
  handlers), and a `DetailPanel`-style 1:1 tab split doesn't fit cleanly since Monthly's tabs share one
  `useMonthly` fetch's reference data and cross-tab totals — unlike `DetailPanel`'s independent
  per-node tabs. Forcing a split now would relocate, not eliminate, that ~100 lines. Decided with the
  user to close this out on the field-naming fix alone rather than force a tab split with no real
  payoff; see PR description for the full reasoning.

- [x] **37. `ReservaPage.tsx` hand-rolls 3 raw-HTML form panels instead of the Fluent pattern.** `Priority: Medium`
  Diverges from `Field`/`Input`/`Select` used everywhere else (per ADR-004) — "Post Monthly Income
  Split" (`:123-167`), "Record a Withdrawal" (`:195-253`), "Edit Movement" (`:255-312`). Fix: extract a
  shared field-row component, convert to Fluent.
  **Resolved 2026-08-26** — [PR #610](https://github.com/ggibellato/Financial/pull/610). Extracted
  `IncomeSplitForm`/`WithdrawalForm`/`EditMovementForm` following the `TransferForm`/
  `BalanceAdjustmentForm` convention. Two pre-existing gaps deliberately left as documented exceptions
  (not fixed here): field order (Date should lead each panel, per
  `docs/ui/standard-compliance-audit-2026-08-23.md`) and per-field validation (still a single-string
  `MessageBar` error, no `saveErrorField` mapper) — both are hook-touching or behavior-changing beyond
  this issue's markup-system scope; see PR description.

- [x] **38. Every data hook re-instantiates its own API client.** `Priority: Low`
  ~15 files repeat `const apiClient = useMemo(() => createFinancialApiClient(), [])`, though the client
  is stateless closures over `API_BASE_URL` and nothing requires a fresh instance per component. Fix:
  module-level singleton or an `ApiClientContext`/`useApiClient()` hook, following the existing
  `context/SelectedNodeContext.tsx` pattern.
  **Resolved 2026-08-26** — [PR #611](https://github.com/ggibellato/Financial/pull/611) (actual count
  was 25 call sites, not ~15). Module-level singleton chosen over a Context — see PR description.

- [x] **39. Duplicate trash-can SVG markup.** `Priority: Low`
  `CreditsTab.tsx:81-84` and `ReservaPage.tsx:392-395` hand-write the identical icon path data. Fix: use
  `@fluentui/react-icons`, already a dependency.
  **Resolved 2026-08-26** — [PR #612](https://github.com/ggibellato/Financial/pull/612) (actual count
  was 8 files, not 2 — see PR description). Replaced with `DeleteRegular`, matching the existing
  `ExpensesSection.tsx` precedent.

- [x] **40. `DetailPanel.tsx` mixes portfolio-deletion business logic into a rendering component.** `Priority: Low`
  `DetailPanel.tsx:63-73` — API call, error state, navigation side effects inline in a component whose
  other job is tab switching/layout. Fix: extract a `usePortfolioDeletion` hook.
  **Resolved 2026-08-26** — [PR #613](https://github.com/ggibellato/Financial/pull/613)

---

## Priority if picking a first pass

`High`: 1, 7, 13, 25 — data-integrity/DDD gaps (1, 7), a real architecture-invariant violation (13), and
the two largest god ViewModels (25). Everything tagged `Medium` is real but lower-stakes; `Low` items are
safe to batch or defer indefinitely.

## Status

Resolved: 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32, 34, 35, 36, 37, 38, 39, 40. Remaining open — `High`: 0, `Medium`: 0, `Low`: 1 (39 of 40 total).
