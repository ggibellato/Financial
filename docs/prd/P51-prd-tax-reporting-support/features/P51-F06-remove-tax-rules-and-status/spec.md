# Spec: Remove Tax Rules and Calculation Status

**Complexity:** medium

## 1. Technical Overview

**What:** The backend half of P51's 2026-11-13 simplification. The `TaxRule` entity, its `/tax-rules` endpoints and the
`CalculationStatus` on `TaxClassification` are removed, together with everything that only existed to serve them: the
workbook's `TaxRuleLabel` and status fields, the corporate-action tax status, and the `Investments?` parameter threaded
through `Asset` and `RealisedGainRegenerator` for rule lookup. The dashboard's "Unresolved tax classification" warning
keeps one meaning: a credit whose type maps to no tax category.

**Why:** The Web side went first (the Tax rules admin screen and the status column were removed in 2026-11). With no
rules, every capital gain and income event is permanently "Incomplete" and every merger or spin-off permanently
"Requires review", so the dashboard flags nearly every tax event and every corporate action, and the API carries fields
nothing can change. For a single user who files both declarations elsewhere, a rule was only a label.

**Scope:**
- Included: everything listed in §4, in six PRs; a version 7 data migration that drops the removed fields from
  `data-investment.json` on load; the P51 PRD note.
- Excluded: `TaxClassification` itself (jurisdiction, tax year, category and amounts stay: the Tax page and its CSV read
  them); `EventCategory.Unrecognized`; the `Jurisdiction` enum; P51-F05 (WPF, removed by ADR-002).

**Decisions taken with the user (2026-12-05):**
- The "Unresolved tax classification" warning flags only active classifications whose category is `Unrecognized`
  (a credit type with no tax category). Everything else stops being flagged.
- Corporate actions lose their tax status: no status on the Corporate actions tab, no "awaiting tax review" dashboard
  section.

## 2. Architecture Impact

Removal only, inside the Investment bounded context, Domain → Application → Infrastructure → API → Web. No new
dependency or project. The `Investments` aggregate loses its `TaxRules` collection; `TaxClassificationCalculator` no
longer needs the aggregate, which is what lets PR 5 remove the `Investments?` threading.

## 3. Technical Decisions

| Decision | Choice | Alternative | Why |
|---|---|---|---|
| Stored fields | A version 7 step in `InvestmentDataMigrations` removes `TaxRules` from the root and `TaxRuleId`/`CalculationStatus` from each `TaxClassifications` item | Rely on System.Text.Json ignoring unknown properties until the next save drops them | The explicit step is testable and matches how version 6 removed `RealizedGainLossSharesOnly`. Migrations run on load, so no tool run or backup is needed; the next save writes the slimmer file |
| Migration timing | The step lands with the PR that removes the field from the entity (PR 2: `TaxRules`, `TaxRuleId`; PR 4: `CalculationStatus`), bumping `CurrentVersion` to 7 then 8 | One step at the end | Each PR leaves `main` deployable and the file in step with the code |
| `CalculationStatus` enum | Deleted in PR 4, once neither `TaxClassification` nor the corporate-action DTOs use it | Keep it for a future data-quality feature | P51-F02 kept `Estimated` "for a future feature"; that value is already gone and nothing is planned |
| Unresolved warning | `EventCategory == Unrecognized` on active classifications | Remove the warning | User decision: an unrecognised credit type is the one case that still needs a look |
| `Investments?` parameter | Removed in its own PR 5; classification then always runs | Leave it as a "classify or not" switch | Without rules the parameter only gates whether a credit or corporate action gets classified, which no caller means to decide. Its own PR because it changes behaviour for callers that passed `null` (see §7) |
| PR order | API surface first, then Domain, then corporate actions (and the deep link they used), then the status, then the parameter | One PR | `docs/rules/design.md` limits a PR to 8 non-test code files; deletions of whole files count as one mechanical change |

## 4. Component Overview

**PR 1 — Tax rules API surface** (branch `refactor/p51-f06-remove-tax-rules-api`)
- Delete `Financial.Api/Controllers/TaxRulesController.cs`, `Application/Services/TaxRuleService.cs`,
  `Application/Interfaces/ITaxRuleService.cs`, `Application/DTOs/TaxRuleDTO.cs`, `TaxRuleCreateDTO.cs`,
  `TaxRuleUpdateDTO.cs`; drop the DI registration.
- `TaxWorkbookEntryDTO.TaxRuleLabel` and its lookup in `TaxWorkbookService` removed.
- Tests: delete `TaxRuleServiceTests`, `TaxRulesAcceptanceTests`; adjust workbook tests that seed rules or read the
  label. Snapshot and `openapi.ts` regenerated; web fixtures drop `taxRuleLabel`.
- This spec and plan.

**PR 2 — Tax rule domain**
- Delete `Domain/Entities/TaxRule.cs`; `Investments` loses `TaxRules` and its create/update/delete/find methods, the
  overlap check and the delete guard.
- `TaxClassification.TaxRuleId` and the factory parameters removed; `TaxClassificationCalculator` stops looking up
  rules and no longer takes the aggregate (statuses unchanged in practice: realised gains and recognised credits
  `Incomplete`, unrecognised credits and corporate actions `RequiresReview`). `CalculateUnclassifiedRealisedGain` and
  `Asset.ClassifyRealisedGain` merge into `CalculateForRealisedGain`, since both now give the same result.
- `InvestmentTypeInfoResolver` unregisters `TaxRule`; migration version 7.
- Tests: delete `TaxRuleTests`; adjust `InvestmentsTests`, `TaxClassificationTests`, `TaxClassificationCalculatorTests`,
  serializer and migration tests, and the tests that pass `taxRuleId` (one change repeated).

**PR 3 — Corporate actions without a tax status**
- `CorporateActionDTO.CalculationStatus` and `CorporateActionSummaryItemDTO.CalculationStatus` removed, with their
  mapping in `CorporateActionService` and `NavigationMapper`.
- `DataQualityReportService` drops the corporate-actions-awaiting-review query; `CorporateActionAwaitingTaxReviewFinding`
  and `DataQualityReportDTO.CorporateActionsAwaitingTaxReview` removed.
- Web: the Corporate actions tab loses its status column; `StatusBadge` (used only there) is deleted; the dashboard
  warnings panel loses its corporate-action section. Snapshot and `openapi.ts` regenerated.

**PR 3b — Corporate-action deep link** (found while building PR 3)
- The dashboard's corporate-action rows were the only caller of the "open the holding at this corporate action" link.
  With them gone, `useHoldingNavigation`'s `corporateActionId` argument, the `pendingCorporateActionId` router state
  (`holdingNavigation.readPendingCorporateActionId`, `InvestmentTree`, `SelectedNode`) and `DetailPanel`'s jump to the
  Corporate actions tab with a focused row have no caller. They are removed with their tests. Web only; the
  `focusRecordId` highlight inside `CorporateActionsTab` goes only if nothing else sets it.

**PR 4 — Calculation status**
- `TaxClassification.CalculationStatus` and the factory parameters removed; `TaxClassificationCalculator` sets none.
- `TaxWorkbookEntryDTO.CalculationStatus`, `TaxWorkbookDTO.CalculationStatus` and the status ranking in
  `TaxWorkbookService` removed.
- `DataQualityReportService`: unresolved = active classifications with `EventCategory.Unrecognized`.
- Delete `Domain/Entities/CalculationStatus.cs`; migration version 8.
- Web: fixtures drop `calculationStatus`; the warnings panel needs no change (same finding shape).
- P51 PRD simplification note updated: the backend removal is done.

**PR 5 — No `Investments` threading**
- `Asset.RecordTransaction`/`ReviseTransaction`/`RetractTransaction`, the corporate-action methods,
  `AddCredit`/`UpdateCredit` and `RealisedGainRegenerator` lose the `Investments? investments` parameter; classification
  always runs.
- `TaxClassificationBackfill` and the Application callers (`TransactionService`, `CreditService`,
  `CorporateActionService`, `BrokerService`) stop passing the aggregate. One change repeated across callers and tests.

**Database:** JSON document only, see §6.

## 5. API Contracts

All removals; no field is added or renamed.

| PR | Removed |
|---|---|
| 1 | `GET/POST /tax-rules`, `PUT/DELETE /tax-rules/{id}`; `TaxWorkbookEntryDTO.taxRuleLabel` |
| 3 | `CorporateActionDTO.calculationStatus`, `CorporateActionSummaryItemDTO.calculationStatus`, `DataQualityReportDTO.corporateActionsAwaitingTaxReview` |
| 4 | `TaxWorkbookEntryDTO.calculationStatus`, `TaxWorkbookDTO.calculationStatus`; the `CalculationStatus` schema |

`DataQualityReportDTO.unresolvedTaxClassifications` keeps its shape in PR 4; only what qualifies changes. A follow-up after PR 5 drops `UnresolvedTaxClassificationFinding.eventCategory`, which is always `Unrecognized` once PR 4 lands.

## 6. Data Model

`data-investment.json`, via `InvestmentDataMigrations`:
- **Version 7 (PR 2):** remove the root `TaxRules` array; remove `TaxRuleId` from every `TaxClassifications` item under
  both broker groups.
- **Version 8 (PR 4):** remove `CalculationStatus` from every `TaxClassifications` item.

Both steps only delete keys, so they are idempotent and lose nothing the app still reads. The steps run on load; the
live file changes at the next save after deployment. No live file is touched while building or testing: migration tests
run on in-memory JSON, and any manual check uses a temp copy.

## 7. Testing Strategy

- **Migrations (Unit):** a version 6 document with `TaxRules` and classifications carrying `TaxRuleId` loads with neither
  (PR 2); a version 7 document's classifications lose `CalculationStatus` (PR 4); a document already at the current
  version is unchanged.
- **Serializer round-trip:** the existing `InvestmentSerializerAdapterTests` round-trip keeps passing without the
  removed fields.
- **Data quality (Unit + Acceptance):** an `Unrecognized` classification is flagged; a recognised credit or a
  realised gain is not (PR 4); no corporate-action section (PR 3).
- **Workbook:** existing `TaxWorkbookServiceTests` and `TaxYearWorkbookAcceptanceTests` keep their totals and grouping
  assertions; status and label assertions are removed with the fields.
- **PR 5 behaviour change:** a credit or corporate action recorded through the Domain without the aggregate now gets a
  classification. Tests that relied on "no classification without the aggregate" are updated; an Application-level test
  proves a credit added through `CreditService` is classified once (no duplicate from the backfill).
- **Contract:** `OpenApiContractTests` snapshot and the web `openapiFreshness` test, regenerated in PRs 1, 3 and 4.
- **Web:** `CorporateActionsTab` and `DataQualityWarningsPanel` tests drop the removed column and section (PR 3); UI
  review checklist and `ui-reviewer` on PR 3.
- **E2E:** none added; no journey changes beyond removed read-only fields.

**Acceptance (checked in the last PR's body):**
- `/tax-rules` returns 404 and no tax-rule type remains in the API or domain.
- No `TaxRuleId`, `TaxRules` or `CalculationStatus` remains in a saved `data-investment.json`.
- The dashboard flags only unrecognised-category tax events and has no corporate-action tax section.
- The Corporate actions tab shows no tax status.
- The Tax page and CSV show the same figures as before.
