# Technical Spec: P77-F01 UK Investment Income in the Tithe Base

Complexity: simple.

## 1. Technical Overview

**What:** A broker gets an "Include in tithe" setting, GBP brokers only, edited in the broker dialog. Each tithe month's income base becomes the month's CashFlow incomes plus the month's net GBP credits of included brokers, counted from a configured start month. The tithe API returns the two parts beside the income base.

**Why:** UK dividends are typed into CashFlow a second time today. The tithe is already worked out on demand, so reading the credits at the same moment keeps it right after any credit edit or delete, without copying data between the two contexts. The user chooses each broker explicitly instead of a rule picking up every GBP broker.

**Scope**

Included:
- Investment: the broker setting with its GBP-only rule, kept the same on both records of a name; the broker DTOs and service; the checkbox in the broker dialog (stage 1).
- Investment.Application: a query of the credits of included brokers in a date range (stage 2).
- CashFlow: a port and its model, a Domain rule of which investment income counts, the start month setting, `TitheService`, two figures on `TitheSummaryDTO` (stage 3).
- Financial.Api: the adapter that implements the port with the Investment query, its registration, the start month in `appsettings.Production.json` and `appsettings.Development.json` (stage 3). Each stage that changes a DTO regenerates the OpenAPI snapshot and web types.

Excluded:
- The Tithe tab (F02). The new tithe figures are in the API and generated types only.
- Including a non-GBP broker, currency conversion, domain events, copying credits into the CashFlow data file, a data version change or migration.
- The Summary tab, Income tab, Month result, account balances and the income reserve split (`TitheRule.NetOfTithe` per income) stay as they are.

**PRD traceability:** Capabilities "Including a broker in the tithe" → §3, §4 stage 1; "Which credits count", "From when", "How it is worked out", "Boundaries between the contexts" → §3; "API" → §5; Error Handling (tithe fails when Investment data can't be read) → §6; Section 9 F01 criteria and the cross-feature criterion (backend part) → §7. F01 has no Consumes or Provides block; F02 consumes the two figures of §5.

**Decisions taken with the user (2026-12-18):** PRD decisions (net amount, from January 2027, tithe only, separate line). F01 review: the start month is set in Production and Development configuration, with the base `appsettings.json` and tests left off; each broker has an "Include in tithe" setting in Investment, edited in the broker dialog (replacing "every GBP broker counts", and preferred over a broker-name list in CashFlow configuration, which would tie CashFlow to Investment's names); only GBP brokers can be included, so no conversion; setting it on one record of a name sets it on both.

## 2. Architecture Impact

Investment owns the per-broker choice and answers a query for the included brokers' credits; it works out nothing about the tithe. CashFlow declares what it needs and owns the counting rule. The adapter in `Financial.Api`, which already composes both contexts, is the only type that sees both; it only translates.

```mermaid
graph TD
    W["Broker dialog"] --> X["PUT/POST brokers (includeInTithe)"]
    X --> Y["Investments.RenameBroker / CreateActiveBroker"]
    Y --> Z["Broker.IncludeInTithe (GBP only, both records)"]
    A["GET tithe summary / year"] --> B[TitheService]
    B --> C["ICashFlowRepository incomes and tithe expenses"]
    B --> D["IInvestmentIncomeReader (CashFlow.Application port)"]
    B --> E["InvestmentIncomeRule (CashFlow.Domain)"]
    D -.implemented by.-> F["InvestmentIncomeReader (Financial.Api adapter)"]
    F --> G["ICreditQueryService.GetTitheCreditsBetween (Investment.Application)"]
    G --> Z
```

Design checks (`docs/rules/design.md`):
1. *Where it belongs:* CashFlow owns the tithe and the counting rule; Investment owns credits and the user's per-broker choice.
2. *Layers:* Investment.Domain (setting, GBP-only rule, twin sync) ← Investment.Application (broker service, query) ← Api adapter → CashFlow.Application (port, service, options) → CashFlow.Domain (rule). No Infrastructure change in either context.
3. *What keeps Domain clean:* the port is declared in CashFlow.Application and returns a CashFlow model; both Domain rules take plain values.
4. *SOLID:* dependency inversion at the port; single responsibility in the adapter (translation) and the rules; `TitheService` gains a second income source without changing how tithe, balance or carry-in are worked out.

## 3. Technical Decisions

After release, F03 replaced the start month in configuration with a stored "ignore investment income through" month (empty means every month counts). The rows below about `TitheOptions`, `appsettings` and the test configuration describe the first release; see the F03 spec for the current design.

| Decision | Chosen Approach | Alternative Considered | Trade-off |
|----------|----------------|----------------------|-----------|
| Integration style | Pull through a CashFlow-owned port, read on every tithe request | Domain event from Investment that writes an income into CashFlow | Events need a bus, idempotency, update and delete events, and two saves to two files that can drift. Pulling costs one in-memory pass over the credits per request |
| Which brokers count | `Broker.IncludeInTithe`, a bool in Investment, default false | Every GBP broker; a broker-name list in CashFlow config | User decision: explicit per broker; a name list would break silently on a rename and tie CashFlow to Investment names |
| GBP only | `Broker.AcceptsTithe` is true only for GBP; `Update` stores `IncludeInTithe` only when it accepts, else false | Throw on a non-GBP broker | Mirrors `AcceptsLegalIdentity` (BRL only) and its silent drop; the dialog never offers it for other currencies |
| Both records | `Investments.RenameBroker` copies the flag to the twin record when the name is unchanged and the twin is GBP, as it copies legal name and CNPJ today; a Historic record created by archiving an asset copies it from the Active one | Per record | User decision; most credits sit on Historic records |
| Create | `BrokerCreateDTO.IncludeInTithe` (optional, default false) passed to `CreateActiveBroker` | Edit only | The dialog is shared by create and edit; a new GBP broker can be included at once |
| Persistence | No change: `InvestmentTypeInfoResolver` reads private setters and a missing property reads false | Data migration, version bump | Existing files stay valid; the field is written on the next save |
| Investment query | `GetTitheCreditsBetween(DateOnly from, DateOnly to)` on `ICreditQueryService`, both dates inclusive, credits of brokers with `IncludeInTithe` only, returning `PeriodCreditDTO` | Return every credit with a flag; reuse `GetCreditsByBroker` | Investment owns the meaning of its own flag, so the adapter only translates. The existing queries need a broker name, read one scope only, and compute yield fields not needed here |
| Brokers walked | Included brokers in `ActiveBrokers` and `HistoricBrokers`, every portfolio and asset | Active only | The same name appears in both collections, split by asset state; a credit on a sold asset still counts (PRD) |
| `PeriodCreditDTO` | `Id`, `Date` (DateOnly), `NetAmount`, `Currency` (the credit's, as the shared `Currency` enum), `BrokerName` | Return domain `Credit`; currency as a string like `CreditDTO` | Application returns DTOs; the DTO is not on the wire, so the enum spares the adapter a parse |
| Port | `IInvestmentIncomeReader.GetIncome(DateOnly from, DateOnly to)` returning `IReadOnlyList<InvestmentIncome>`, synchronous | Async, or monthly totals | Both repositories are in memory and `TitheService` reads synchronously today; returning items keeps grouping and the rule in CashFlow |
| Port model | `InvestmentIncome(DateOnly Date, decimal NetAmount, Currency Currency)` in `CashFlow.Application/Models` | Carry broker names | CashFlow has no broker concept |
| Adapter mapping | Field-for-field: date, net amount, currency | Parse a currency string | The query already returns the shared `Currency` enum |
| Counting rule | `InvestmentIncomeRule` in `CashFlow.Domain/Rules`: counts GBP income only. The start-month window is applied once, by `TitheService`, which reads only from the start month (and nothing without one) | Trust Investment's GBP-only flag; check the start month in both the rule and the service | The tithe is in GBP; checking again in CashFlow means a hand-edited data file can't put another currency into it |
| Amount | `NetAmount` (value − withheld − fee); negative credits included as they are | Gross | PRD |
| Month | The credit's date month | Settlement date | PRD; credits have one date |
| Start month setting | `TitheOptions` in `CashFlow.Application/Configuration`, section `CashFlow:Tithe`, `InvestmentIncomeFrom` string `yyyy-MM`, registered in `Program.cs` with validation on start | Ignore an invalid value | A typo would otherwise silently drop investment income from the tithe |
| Where it's set | `2027-01` in `appsettings.Production.json` and `appsettings.Development.json`; absent from `appsettings.json` and test configuration | Base file | User decision |
| Range read | `TitheService` asks the port once per request, from the later of the first month it resolves (the carry-forward anchor or the requested month, whichever is earlier) and the start month, to the last day of the last month; with no start month, or a request wholly before it, the port isn't called | One call per month | One pass over the credits per request; the default configuration never reads Investment for the tithe |
| Test configuration | API tests set `CashFlow:Tithe:InvestmentIncomeFrom` to empty by default (the test host runs as Development, whose file sets `2027-01`); `ApiTestFactory` and `ApiEndpointTests` take an optional settings dictionary so a test can set it | Leave the Development value in force | Other tests keep today's tithe; only tests that set the month count investment income |
| Failure | No catch: when the Investment repository can't be created or read, the exception reaches the existing error mapping and the tithe request fails | Treat as zero | PRD: never a tithe that silently leaves out investment income |
| Contract | `TitheSummaryDTO` gains `Income` and `InvestmentIncome`, both required decimals; `IncomeBase` stays, equal to their sum | Replace `IncomeBase` | Additive; the web keeps working before F02 |
| Delivery | Three PRs: stage 1 broker setting (8 code files), stage 2 query (3), stage 3 tithe (8 plus config) | Two PRs | The setting adds 8 code files; each stage leaves `main` deployable and usable. If stage 1 ends up over 8, split it into API then dialog |

## 4. Component Overview

**Stage 1 — Include in tithe on a broker (8)**

| File Path | New/Modified | Purpose | Key Responsibilities |
|-----------|--------------|---------|---------------------|
| `Financial.Investment.Domain/Entities/Broker.cs` | Modified | Setting | `IncludeInTithe`, `AcceptsTithe` (GBP), `Update` takes the flag and keeps it off when not accepted |
| `Financial.Investment.Domain/Entities/Investments.cs` | Modified | Aggregate | `CreateActiveBroker` and `RenameBroker` take the flag (`RenameBroker` as its last optional parameter, after `preferHistoric`); `RenameBroker` copies it to a GBP twin; archiving copies it to a new Historic record |
| `Financial.Investment.Application/DTOs/BrokerDTO.cs` | Modified | Contract | `IncludeInTithe` |
| `Financial.Investment.Application/DTOs/BrokerCreateDTO.cs` | Modified | Contract | Optional `IncludeInTithe` |
| `Financial.Investment.Application/DTOs/BrokerUpdateDTO.cs` | Modified | Contract | Optional `IncludeInTithe` |
| `Financial.Investment.Application/Services/BrokerService.cs` | Modified | Use cases | Passes the flag on create and update, maps it to `BrokerDTO` |
| `Financial.Web/src/components/BrokerFormDialog.tsx` | Modified | UI | "Include in tithe" checkbox, shown only for GBP, sent only for GBP; a currency change away from GBP on a ticked broker shows "This broker will no longer be included in the tithe when you save." under Currency, like the legal identity warning |
| `Financial.Web/src/pages/BrokersPage.tsx` | Modified | UI | Passes the flag to create and update |

Plus the regenerated `openapi-v1.snapshot.json` and `openapi.ts`.

**Stage 2 — Investment query (3)**

| File Path | New/Modified | Purpose | Key Responsibilities |
|-----------|--------------|---------|---------------------|
| `Financial.Investment.Application/DTOs/PeriodCreditDTO.cs` | New | Lean credit row | Id, date, net amount, credit currency, broker name |
| `Financial.Investment.Application/Interfaces/ICreditQueryService.cs` | Modified | Query contract | Adds `GetTitheCreditsBetween(from, to)` |
| `Financial.Investment.Application/Services/CreditService.cs` | Modified | Query | Walks included active and historic brokers, filters by date, maps; span and logging as the other queries |

**Stage 3 — CashFlow (6)**

| File Path | New/Modified | Purpose | Key Responsibilities |
|-----------|--------------|---------|---------------------|
| `Financial.CashFlow.Domain/Rules/InvestmentIncomeRule.cs` | New | What counts | GBP only |
| `Financial.CashFlow.Application/Interfaces/IInvestmentIncomeReader.cs` | New | Port | Investment income in a date range |
| `Financial.CashFlow.Application/Models/InvestmentIncome.cs` | New | Port model | Date, net amount, currency |
| `Financial.CashFlow.Application/Configuration/TitheOptions.cs` | New | Setting | Section name, `InvestmentIncomeFrom`, parsed start month |
| `Financial.CashFlow.Application/Services/TitheService.cs` | Modified | Tithe | Reads the port once, applies the rule, groups by month, base = income + investment income |
| `Financial.CashFlow.Application/DTOs/TitheSummaryDTO.cs` | Modified | Contract | Adds `Income`, `InvestmentIncome` |

**Stage 3 — Financial.Api (2 code, 2 config)**

| File Path | New/Modified | Purpose | Key Responsibilities |
|-----------|--------------|---------|---------------------|
| `Financial.Api/Adapters/InvestmentIncomeReader.cs` | New | Anti-corruption adapter | Calls `ICreditQueryService.GetTitheCreditsBetween`, maps to `InvestmentIncome` |
| `Financial.Api/Program.cs` | Modified | Composition | Registers the adapter as `IInvestmentIncomeReader` (singleton) and `TitheOptions` with validation on start |
| `Financial.Api/appsettings.Production.json`, `appsettings.Development.json` | Modified | Config | `CashFlow:Tithe:InvestmentIncomeFrom: "2027-01"` |

Plus the regenerated snapshot and `openapi.ts`.

No Data Model section: the new broker field needs no migration, and nothing else is stored.

## 5. API Contracts

**Brokers (unchanged routes):** `POST /api/v1/financial/brokers`, `PUT /api/v1/financial/brokers/{name}`, and every response carrying `BrokerDTO`.

| DTO | Field | Type | Description |
|-----|-------|------|-------------|
| `BrokerDTO` | `includeInTithe` | boolean | New. Always false for a non-GBP broker |
| `BrokerCreateDTO`, `BrokerUpdateDTO` | `includeInTithe` | boolean, optional | New. Missing means false; ignored (stored false) for a non-GBP broker |

```json
{ "name": "Trading 212", "currency": "GBP", "includeInTithe": true }
```

**Tithe (unchanged routes):** `GET /api/v1/financial/tithe/month/{year}/{month}`, `GET /api/v1/financial/tithe/year/{year}` and the response of `PUT /api/v1/financial/tithe/month/{year}/{month}/carry-forward`, which all return `TitheSummaryDTO`.

`TitheSummaryDTO`, also inside each `TitheMonthDTO.summary`:

| Field | Type | Description |
|-------|------|-------------|
| `income` | number | New. Sum of the month's CashFlow incomes (net) |
| `investmentIncome` | number | New. Sum of the month's counted investment income (net); 0 before the start month or with no setting |
| `incomeBase` | number | Unchanged meaning for clients: `income + investmentIncome` |
| `calculatedTithe`, `tithePaid`, `titheBalance`, `carryForward` | | Unchanged, worked out from the new `incomeBase` |

```json
{
  "income": 3000.00,
  "investmentIncome": 15.02,
  "incomeBase": 3015.02,
  "calculatedTithe": 301.502,
  "tithePaid": 300.00,
  "titheBalance": 1.502,
  "carryForward": null
}
```

Errors: unchanged. A failure reading Investment data surfaces as the existing 500 problem response.

## 6. Error Handling

| Case | Behaviour |
|------|-----------|
| `includeInTithe: true` on a non-GBP broker | Stored false, as legal name and CNPJ on a non-BRL broker |
| Included broker's currency changed away from GBP | Flag turns off; the dialog warns before saving |
| Twin record not GBP | Twin's flag stays as it is (off) |
| Saving the broker fails | The dialog's existing saving and error states; nothing new |
| No `CashFlow:Tithe:InvestmentIncomeFrom` | `investmentIncome` is 0 in every month; tithe as today |
| Setting not `yyyy-MM` | App fails at start with an options validation error |
| Investment repository can't load or read | Tithe request fails with the existing problem response |
| Negative credit | Lowers the month's investment income; the month's total may be negative only if the credits are |

## 7. Testing Strategy

Per the `testing-guide-Financial` skill; xUnit + FluentAssertions; Vitest + Testing Library for the dialog; `Category=Unit` unless noted.

**Stage 1 — Domain, `Tests/Financial.Investment.Domain.Tests/Entities/BrokerTests.cs` and `InvestmentsTests.cs`**
- `Update_Stores_IncludeInTithe_For_Gbp_Broker`
- `Update_Keeps_IncludeInTithe_Off_For_Non_Gbp_Broker`
- `Update_Turns_IncludeInTithe_Off_When_Currency_Leaves_Gbp`
- `RenameBroker_Copies_IncludeInTithe_To_Gbp_Twin` (from Active and from Historic)
- `CreateActiveBroker_Stores_IncludeInTithe`
- `ArchiveAsset_Of_An_Included_Broker_Creates_The_Historic_Record_Included`

**Stage 1 — Persistence, `Tests/Financial.Investment.Infrastructure.Tests/Persistence/InvestmentTypeInfoResolverTests.cs`**
- A broker without the property reads as off; the flag round-trips and `AcceptsTithe` isn't written.

**Stage 1 — API, `Tests/Financial.Api.Tests/Acceptance/BrokerIncludeInTitheAcceptanceTests.cs`** (`Category=Integration`, AC-tagged)
- Create and update save the flag; a BRL broker keeps it off; a currency change away from GBP turns it off; updating either record of a GBP twin sets both. The service only passes the flag through, so it is proven through the host rather than with a stub-repository unit test.

**Stage 1 — Web, `Financial.Web/src/components/__tests__/BrokerFormDialog.test.tsx` and `BrokersPage` tests**
- The checkbox shows for GBP and hides for BRL; switching currency away from GBP hides it and stops sending it.
- Create and edit submit the flag; editing an included broker shows it ticked; the checkbox has an accessible label and is keyboard operable.

**Stage 2 — `Tests/Financial.Investment.Application.Tests/Services/CreditServiceTests.cs`**
- `GetTitheCreditsBetween_Returns_Credits_Of_Included_Active_And_Historic_Brokers`
- `GetTitheCreditsBetween_Leaves_Out_Brokers_Not_Included`
- `GetTitheCreditsBetween_Includes_Both_Range_Ends_And_Excludes_Outside`
- `GetTitheCreditsBetween_Maps_Net_Amount_Currency_And_Broker`
- `GetTitheCreditsBetween_Returns_Empty_When_No_Credits`

**Stage 3 — Domain, `Tests/Financial.CashFlow.Domain.Tests/Rules/InvestmentIncomeRuleTests.cs`**
- `Counts_GbpIncome`
- `DoesNotCount_NonGbpIncome` (BRL, USD)
- The start-month window (before it, none set) is tested through `TitheService`

**Stage 3 — Application, `Tests/Financial.CashFlow.Application.Tests/Services/TitheServiceTests.cs`** (stub port)
- `Summary_Adds_Counted_Investment_Income_To_Income_Base`
- `Summary_Ignores_Non_Gbp_Investment_Income`
- `Months_Before_Start_Month_Are_Unchanged`
- `No_Start_Month_Keeps_Tithe_As_Today`
- `Negative_Investment_Income_Lowers_Base`
- `Carry_In_And_Balance_After_Start_Month_Use_New_Base`
- `Year_Reads_Investment_Income_Once_Over_The_Whole_Range`
- `TitheOptions` parsing: valid `yyyy-MM`, missing, invalid (`Configuration/TitheOptionsTests.cs`)

**Stage 3 — API, `Tests/Financial.Api.Tests/Acceptance/InvestmentIncomeTitheAcceptanceTests.cs`** (`Category=Integration`, real adapter, factory configured with `CashFlow:Tithe:InvestmentIncomeFrom`)
- A credit of a GBP broker created with `includeInTithe: true` through the Investment API, in the start month, appears in that month's `investmentIncome` and `incomeBase`; editing it and deleting it change the next read; turning the broker's flag off removes it (cross-feature backend part).
- A broker not included adds nothing.
- A credit on a sold asset (historic record) of an included broker counts.
- The Summary and Income endpoints for that month are unchanged.
- The test creates its own brokers, assets and credits rather than adding them to `data.test.json`, so other tests' counts don't move.

**Existing tests that must keep passing:** `BoundedContextIsolationTests`, `ControllerDependencyRuleTests`, `OpenApiContractTests` after regeneration, `TitheViewAcceptanceTests`, `TitheEndpointsTests`, the existing broker dialog and broker service tests.

**Definition of Done items:** the live configuration criterion is checked by reading `appsettings.Production.json` in review; `ProgramWiringTests` binds `TitheOptions`, resolves `IInvestmentIncomeReader` as the Api adapter, and shows a start month not in `yyyy-MM` stops the app at start; `docs/ui/review-checklist.md` against the broker dialog in stage 1.

**PRD Section 9 map**

| Criterion | Where |
|-----------|-------|
| Checkbox for GBP only, saved on create and edit | Stage 1 web + service |
| Kept off on non-GBP, currency change turns it off | Stage 1 domain |
| Both records | Stage 1 domain |
| Included broker's credit adds net amount | Stage 3 application + API |
| Broker not included never changes tithe | Stage 2 + API |
| Non-GBP credit never changes tithe | Stage 3 domain + application |
| Before start month unchanged | Stage 3 domain + application |
| No setting = today | Stage 3 domain + application |
| Inactive/sold count | Stage 2 + API |
| Edit/delete changes next read | API |
| Negative lowers | Stage 3 application |
| Carry-in and balance | Stage 3 application |
| `income`, `investmentIncome`, sum | Stage 3 application + contract snapshot |
| Other screens unchanged | API |
| Isolation test, adapter in Api | Architecture tests |
| Live config `2027-01` | Review (DoD) |
| Cross: Jan 2027 Trading 212 dividend | API (backend part); screen part in F02 |
