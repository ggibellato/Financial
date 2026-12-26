# Technical Spec: P77-F03 Ignore Investment Income Through a Month

Complexity: simple.

## 1. Technical Overview

**What:** A stored month, "Ignore investment income through", replaces the `CashFlow:Tithe:InvestmentIncomeFrom` configuration setting. Credits dated in or before that month don't count in the tithe; empty, every credit counts. The user edits it on a new Settings → Tithe page with help text.

**Why:** Configuration was missed by the Docker install (the environment files aren't published) and is confusing next to app data. Legacy users with dividend records from before the feature existed need a way to leave them out without deleting them.

**Decisions taken with the user (2026-12-19):** the value is the last month to ignore (12/2026 counts from 01/2027); empty means every month counts; edited on Settings → Tithe; help text says it is a legacy setting for dividend records from before the feature existed; no configuration setting remains.

## 2. Architecture Impact

CashFlow owns the value as part of its data, beside `TitheCarryForwardEffectiveFrom`. `TitheService` reads it through `ICashFlowRepository` on each request instead of `TitheOptions`. No Investment change.

## 3. Technical Decisions

| Decision | Chosen Approach | Alternative Considered | Trade-off |
|----------|----------------|----------------------|-----------|
| Storage | `CashFlowData.TitheInvestmentIncomeIgnoredThrough` (`DateOnly?`, first of the month), written by `CashFlowDataConverter` only when set | Configuration; a separate settings file | One data file per context; a missing property reads as empty, so no migration |
| Rule | Read from the later of the first resolved month and the month after the ignored one; nothing when the ignored month covers the whole range | Filter afterwards | Same single port read as before; no `AddMonths` past December 9999 |
| Empty | Every month counts | Nothing counts until set | User decision |
| Configuration | `TitheOptions`, its registration and validation, the appsettings entries and the test factory's override are removed | Keep both | User decision: two places would confuse |
| API (stage 2) | `GET`/`PUT tithe/settings` with `{ investmentIncomeIgnoredThrough: "yyyy-MM-dd" \| null }`, normalised to the first of the month | Month string | Same date format as the rest of the API |
| Page (stage 2) | Settings → Tithe, a narrow month input with its help text as a visible hint (recorded as an exception in the forms guide), the shared `FormSaveActions` row (Save enabled only when changed, saving shown on the button, Cancel puts the stored month back), the app success toast, focus back on the field after saving | Field on the Tithe tab; help in an `InfoLabel` | User decision; the UI review asked for the shared save row and kept focus |
| Unsaved changes (stage 2) | No route-leave guard for this single field: leaving discards the edit, and Cancel reverts it | A leave guard | The app has no route-level guard; one field is cheap to retype |

## 4. Component Overview

**Stage 1**

| File Path | New/Modified | Purpose |
|-----------|--------------|---------|
| `Financial.CashFlow.Domain/Entities/CashFlowData.cs` | Modified | The stored month and its setter |
| `Financial.CashFlow.Infrastructure/Persistence/CashFlowDataConverter.cs` | Modified | Read and write the property |
| `Financial.CashFlow.Application/Interfaces/ICashFlowRepository.cs` | Modified | Get and set |
| `Financial.CashFlow.Infrastructure/Repositories/CashFlowJsonRepository.cs` | Modified | Get and set |
| `Financial.CashFlow.Application/Services/TitheService.cs` | Modified | Window from the stored month |
| `Financial.CashFlow.Application/Configuration/TitheOptions.cs` | Deleted | Configuration removed |
| `Financial.Api/Program.cs` | Modified | Options registration removed |
| `Financial.Api/appsettings.Production.json`, `appsettings.Development.json` | Modified | Entries removed |

**Also in the same PR (planned as stage 2, merged into one PR by user decision so the setting never ships without its page):** `TitheSettingsDTO`, `ITitheService` and `TitheService` get/update, `TitheController` routes, the web API client and types, a settings hook, the Settings → Tithe page, its route and Settings navigation entry.

## 5. Error Handling

| Case | Behaviour |
|------|-----------|
| No value stored | Every month counts |
| A date that isn't the first of a month (stage 2) | Stored as the first of its month |
| Save fails (stage 2) | The page keeps the typed value and shows the error |

## 6. Testing Strategy

**Stage 1**
- `CashFlowSerializerAdapterTests`: the month round-trips; older files without it load as empty (criterion 01).
- `TitheServiceTests`: ignored through 12/2026 counts from 01/2027 and not December (02); empty counts every month (02, F01-08); ignoring December 9999 reads nothing.
- `InvestmentIncomeTitheAcceptanceTests`: sets the month through the repository and keeps the F01 criteria.
- `ProgramWiringTests`: the adapter still resolves; no options remain (F01-16).

**Stage 2**
- API tests for `GET`/`PUT tithe/settings`, including clearing and normalising.
- Vitest for the page: loading, error, save, clear, help text, unsaved changes (03).
