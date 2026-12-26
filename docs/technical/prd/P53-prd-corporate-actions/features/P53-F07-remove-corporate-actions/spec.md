# Spec: Remove Corporate Actions

**Complexity:** medium

## 1. Technical Overview

**What:** P53 is withdrawn. Splits, reverse splits, mergers and spin-offs stop being recorded, replayed or shown: the
Corporate actions tab, the `/corporate-actions` endpoints, the `CorporateActions` field on asset details, the
corporate-action tax classification and the `CorporateAction` entity with its replay are removed.

**Why:** In use since P53 shipped, the live `data-investment.json` (2026-12-06) has `"CorporateActions": []` on all 161
assets, no classification sourced from one and no split-like transaction. The feature threads an extra input through
every quantity, lot, realised-gain, coverage and valuation calculation for an event the user has never recorded.

**Scope:**
- Included: everything in §4, in five PRs; a data migration that drops the stored `CorporateActions` arrays and any
  classification sourced from a corporate action; the P53 PRD withdrawal note; README, `context.md` and `docs/ui` mentions.
- Excluded: the P53 feature folders F01–F06 stay as the record of what was built; mutation reports and other generated
  reports are not edited by hand.

**Decision taken with the user (2026-12-06):** remove the feature, since no holding has ever had a corporate action.

## 2. Architecture Impact

Removal only, inside the Investment bounded context, Web → API → Application → Domain → Infrastructure. No new
dependency or project. Removing from the outside in keeps every caller compiling: the web stops calling the endpoints,
the endpoints go, then the Domain loses the entity nothing reaches any more.

## 3. Technical Decisions

| Decision | Choice | Alternative | Why |
|---|---|---|---|
| Stored data | A migration step removes `CorporateActions` from each asset and every `TaxClassifications` item whose `SourceType` is `CorporateAction` | Rely on System.Text.Json ignoring unknown properties until the next save | Matches versions 7 and 8 (P51-F06): explicit and testable. The classification step is needed because the enum value disappears and an unknown enum string fails deserialization |
| Replay rules | `OpenLotTracker`, `SaleCoverageRule`, `RealisedGainCalculator`, `RealisedGainRegenerator`, `ValuationRules` and `Transactions` go back to replaying transactions only | Keep the corporate-action parameter with an always-empty list | The parameter exists only for the removed entity |
| `EventCategory.CorporateAction`, `SourceType.CorporateAction` | Deleted with the classification path | Keep for history | No classification uses them in the live file |
| PR order | Web, API surface, asset-details field, tax classification, then write path, entity, replay and persistence | One PR | `docs/rules/design.md` limits a PR to 8 non-test code files; whole-file deletions count as one mechanical change |
| Write path with the replay | `Asset.RecordCorporateAction`, `ReviseSplit` and `RetractCorporateAction` go in PR 5, not PR 4 | Remove them with the tax classification | Every replay test records a corporate action to set up its scenario; removing recording first would delete tests for replay behaviour that is still live until PR 5 |

## 4. Component Overview

**PR 1 — Web** (branch `refactor/p53-f07-remove-corporate-actions-web`)
- Delete `CorporateActionsTab.tsx`, `CorporateActionForm.tsx`, `hooks/useCorporateActions.ts`,
  `utils/corporateActionTypeLabel.ts` and their tests; remove the tab from `DetailPanel.tsx`.
- Delete `TargetAssetPicker` (with its CSS and `targetAssetPickerValue.ts`) and `hooks/useAssetSearchOptions.ts` with
  their tests: the merger and spin-off form was their only user.
- Remove the seven corporate-action methods from `financialApiClient.ts` and its tests; drop the two components from
  `stryker.components.config.json`.
- `docs/ui/forms-data-and-visualisations.md` stops listing the tab; the P53 PRD gets a withdrawal note. This spec and plan.

**PR 2 — API surface**
- Delete `CorporateActionsController`, `CorporateActionService`, `ICorporateActionService`,
  `ICorporateActionQueryService`, the ten request/result DTOs and `CorporateActionSummaryItemDTO`; drop the DI
  registration.
- Delete the endpoint, acceptance and service tests. Regenerate the snapshot and `openapi.ts`; drop the aliases from
  `types.ts`.

**PR 3 — Asset details field**
- Remove `AssetDetailsDTO.CorporateActions`, `CorporateActionDTO`, `NavigationMapper.MapCorporateAction` and its use in
  `NavigationService`, with their tests. Regenerate the contract; web fixtures drop `corporateActions: []`.

**PR 4 — Tax classification**
- Recording a merger target or spin-off new holding no longer creates a classification, and retracting one no longer
  supersedes it: `Asset.RecordCorporateAction` loses its broker-currency parameter, and
  `CorporateAction.IsReceivingRole`, `TaxClassification.CreateForCorporateAction`,
  `TaxClassificationCalculator.CalculateForCorporateAction`, `EventCategory.CorporateAction` and
  `SourceType.CorporateAction` are removed, with the web event-category label.
- Migration version 9 removes classifications sourced from a corporate action.

**PR 5 — Write path, entity, replay and persistence**
- Remove `Asset.RecordCorporateAction`, `ReviseSplit` and `RetractCorporateAction` with their guards.
- Delete `CorporateAction` and `CorporateActionReplay`; remove `Asset.CorporateActions` and the corporate-action input
  from `Transactions`, `OpenLotTracker`, `SaleCoverageRule`, `RealisedGainCalculator`, `RealisedGainRegenerator`,
  `ValuationRules` and `BalanceHoldingConversion`; unregister the type from `InvestmentTypeInfoResolver`.
- Migration version 10 removes `CorporateActions` from each asset. README and `context.md`.

## 5. Tests

- Tests that exist only for the removed behaviour are deleted with it.
- Tests that pass an empty corporate-action list, or assert one is refused for a Balance holding, drop that part.
- Each migration step gets an `InvestmentSerializerAdapterTests` case: a version 8 (or 9) document with the removed data
  loads, and the next save omits it.
- Every PR runs `dotnet test` and, when it touches the web, `npm run lint`, `npm test` and `npm run build`.
