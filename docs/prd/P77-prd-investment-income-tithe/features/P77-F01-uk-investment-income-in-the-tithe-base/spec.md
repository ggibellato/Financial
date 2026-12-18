# Technical Spec: P77-F01 UK Investment Income in the Tithe Base

Complexity: simple.

## 1. Technical Overview

**What:** Each tithe month's income base becomes the month's CashFlow incomes plus the month's net credits from GBP brokers in the Investment context, counted from a configured start month. The tithe API returns the two parts beside the income base.

**Why:** UK dividends are typed into CashFlow a second time today. The tithe is already worked out on demand, so reading the credits at the same moment keeps it right after any credit edit or delete, without copying data between the two contexts.

**Scope**

Included:
- Investment.Application: a query of every credit in a date range with its broker's currency (stage 1).
- CashFlow: a port and its model, a Domain rule of which investment income counts, the start month setting, `TitheService`, two figures on `TitheSummaryDTO` (stage 2).
- Financial.Api: the adapter that implements the port with the Investment query, its registration, the start month in `appsettings.Production.json` and `appsettings.Development.json`, the OpenAPI snapshot and generated web types (stage 2).

Excluded:
- Any web change (F02). The new figures are in the API and generated types only.
- BRL credits, currency conversion, a broker list, domain events, copying credits into the CashFlow data file, a data version change.
- The Summary tab, Income tab, Month result, account balances and the income reserve split (`TitheRule.NetOfTithe` per income) stay as they are.

**PRD traceability:** Capabilities "Which credits count", "From when", "How it is worked out", "Boundaries between the contexts" → §3; "API" → §5; Error Handling (tithe fails when Investment data can't be read) → §3; Section 9 F01 criteria and the cross-feature criterion (backend part) → §7. F01 has no Consumes or Provides block; F02 consumes the two figures of §5.

**Decisions taken with the user (2026-12-18):** PRD decisions (GBP brokers only, net amount, from January 2027, tithe only, separate line); F01 review: any GBP broker counts (including Coinbase and brokers added later), and the start month is set in Production and Development configuration, with the base `appsettings.json` and tests left off.

## 2. Architecture Impact

Investment gains one read query and knows nothing about the tithe. CashFlow declares what it needs and owns the rule. The adapter in `Financial.Api`, which already composes both contexts, is the only type that sees both; it only translates.

```mermaid
graph TD
    A["GET tithe summary / year"] --> B[TitheService]
    B --> C["ICashFlowRepository incomes and tithe expenses"]
    B --> D["IInvestmentIncomeReader (CashFlow.Application port)"]
    B --> E["InvestmentIncomeRule (CashFlow.Domain)"]
    D -.implemented by.-> F["InvestmentIncomeReader (Financial.Api adapter)"]
    F --> G["ICreditQueryService.GetCreditsBetween (Investment.Application)"]
    G --> H["IInvestmentRepository: ActiveBrokers and HistoricBrokers"]
```

Design checks (`docs/rules/design.md`):
1. *Where it belongs:* CashFlow owns the tithe and the counting rule; Investment owns credits.
2. *Layers:* Investment.Application (query) ← Api adapter → CashFlow.Application (port, service, options) → CashFlow.Domain (rule). No Investment Domain or Infrastructure change, no CashFlow Infrastructure change.
3. *What keeps Domain clean:* the port is declared in CashFlow.Application and returns a CashFlow model; the Domain rule takes plain values.
4. *SOLID:* dependency inversion at the port; single responsibility in the adapter (translation) and the rule (what counts); `TitheService` gains a second income source without changing how tithe, balance or carry-in are worked out.

## 3. Technical Decisions

| Decision | Chosen Approach | Alternative Considered | Trade-off |
|----------|----------------|----------------------|-----------|
| Integration style | Pull through a CashFlow-owned port, read on every tithe request | Domain event from Investment that writes an income into CashFlow | Events need a bus, idempotency, update and delete events, and two saves to two files that can drift. Pulling costs one in-memory pass over the credits per request |
| Investment query | `GetCreditsBetween(DateOnly from, DateOnly to)` on `ICreditQueryService`, both dates inclusive, returning `PeriodCreditDTO` | Reuse `GetCreditsByBroker` per broker | The existing queries need a broker name, read one scope only, and map to `CreditDTO`, whose attribution fields (yield, market value) are computed per credit and not needed here |
| Which brokers the query reads | Every broker in `ActiveBrokers` and `HistoricBrokers`, every portfolio and asset | Active only | The same broker name appears in both collections, split by asset state; a credit on a sold asset still counts (PRD) |
| `PeriodCreditDTO` | `Id`, `Date` (DateOnly), `NetAmount`, `Currency` (the credit's), `BrokerName`, `BrokerCurrency` | Return domain `Credit` | Application returns DTOs; broker name and credit currency make it useful beyond the tithe at no cost |
| Port | `IInvestmentIncomeReader.GetIncome(DateOnly from, DateOnly to)` returning `IReadOnlyList<InvestmentIncome>`, synchronous | Async, or monthly totals | Both repositories are in memory and `TitheService` reads synchronously today; returning items keeps grouping and the rule in CashFlow |
| Port model | `InvestmentIncome(DateOnly Date, decimal NetAmount, Currency AccountCurrency)` in `CashFlow.Application/Models` | Carry broker names | CashFlow has no broker concept; the currency of the account the money was paid into is all the rule needs |
| Adapter mapping | `AccountCurrency` from `BrokerCurrency`, parsed to `Currency`; a broker currency that doesn't parse is left out | Throw | Broker currency is a free string in Investment; an unknown value can't be GBP, so leaving it out gives the same result as the rule would |
| Counting rule | `InvestmentIncomeRule` in `CashFlow.Domain/Rules`: counts when `AccountCurrency` is GBP and the date is on or after the start month's first day; no start month means nothing counts | Rule in the adapter or service | The rule is CashFlow's business knowledge and must be tested without the API |
| Amount | `NetAmount` (value − withheld − fee); negative credits included as they are | Gross | PRD |
| Month | The credit's date month | Settlement date | PRD; credits have one date |
| Start month setting | `TitheOptions` in `CashFlow.Application/Configuration`, section `CashFlow:Tithe`, `InvestmentIncomeFrom` string `yyyy-MM`, registered in `Program.cs` with validation on start: a value that isn't `yyyy-MM` stops the app at start | Ignore an invalid value | A typo would otherwise silently drop investment income from the tithe |
| Where it's set | `2027-01` in `appsettings.Production.json` and `appsettings.Development.json`; absent from `appsettings.json` and test configuration | Base file | User decision; tests and example data keep today's tithe unless a test sets it |
| Range read | `TitheService` asks the port once per request, from the first month it resolves (the carry-forward anchor or the requested month, whichever is earlier) to the last | One call per month | One pass over the credits per request |
| Failure | No catch: when the Investment repository can't be created or read, the exception reaches the existing error mapping and the tithe request fails | Treat as zero | PRD: never a tithe that silently leaves out investment income |
| Contract | `TitheSummaryDTO` gains `Income` and `InvestmentIncome`, both required decimals; `IncomeBase` stays, equal to their sum | Replace `IncomeBase` | Additive; the web keeps working before F02 |
| Delivery | Two PRs: stage 1 Investment query (3 code files), stage 2 the rest (8 code files plus config, snapshot and generated types) | One PR | One PR would be 11 code files, over the limit of 8. Stage 1 is a working, tested query boundary that stage 2 consumes |

## 4. Component Overview

**Stage 1 — Investment.Application (3)**

| File Path | New/Modified | Purpose | Key Responsibilities |
|-----------|--------------|---------|---------------------|
| `Financial.Investment.Application/DTOs/PeriodCreditDTO.cs` | New | Lean credit row | Id, date, net amount, credit currency, broker name and currency |
| `Financial.Investment.Application/Interfaces/ICreditQueryService.cs` | Modified | Query contract | Adds `GetCreditsBetween(from, to)` |
| `Financial.Investment.Application/Services/CreditService.cs` | Modified | Query | Walks active and historic brokers, filters by date, maps; span and logging as the other queries |

**Stage 2 — CashFlow (6)**

| File Path | New/Modified | Purpose | Key Responsibilities |
|-----------|--------------|---------|---------------------|
| `Financial.CashFlow.Domain/Rules/InvestmentIncomeRule.cs` | New | What counts | GBP and on or after the start month; nothing without a start month |
| `Financial.CashFlow.Application/Interfaces/IInvestmentIncomeReader.cs` | New | Port | Investment income in a date range |
| `Financial.CashFlow.Application/Models/InvestmentIncome.cs` | New | Port model | Date, net amount, account currency |
| `Financial.CashFlow.Application/Configuration/TitheOptions.cs` | New | Setting | Section name, `InvestmentIncomeFrom`, parsed start month |
| `Financial.CashFlow.Application/Services/TitheService.cs` | Modified | Tithe | Reads the port once, applies the rule, groups by month, base = income + investment income |
| `Financial.CashFlow.Application/DTOs/TitheSummaryDTO.cs` | Modified | Contract | Adds `Income`, `InvestmentIncome` |

**Stage 2 — Financial.Api (2 code, 2 config)**

| File Path | New/Modified | Purpose | Key Responsibilities |
|-----------|--------------|---------|---------------------|
| `Financial.Api/Adapters/InvestmentIncomeReader.cs` | New | Anti-corruption adapter | Calls `ICreditQueryService.GetCreditsBetween`, maps to `InvestmentIncome` |
| `Financial.Api/Program.cs` | Modified | Composition | Registers the adapter as `IInvestmentIncomeReader` (singleton) and `TitheOptions` with validation on start |
| `Financial.Api/appsettings.Production.json`, `appsettings.Development.json` | Modified | Config | `CashFlow:Tithe:InvestmentIncomeFrom: "2027-01"` |

**Stage 2 — contract (generated)**: `Tests/Financial.Api.Tests/Contract/openapi-v1.snapshot.json`, `Financial.Web/src/api/generated/openapi.ts`.

No Data Model section: nothing is stored, no data version change.

## 5. API Contracts

**Endpoints (unchanged routes):** `GET /api/v1/financial/tithe/month/{year}/{month}`, `GET /api/v1/financial/tithe/year/{year}` and the response of `PUT /api/v1/financial/tithe/month/{year}/{month}/carry-forward`, which all return `TitheSummaryDTO`.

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
| No `CashFlow:Tithe:InvestmentIncomeFrom` | `investmentIncome` is 0 in every month; tithe as today |
| Setting not `yyyy-MM` | App fails at start with an options validation error |
| Investment repository can't load or read | Tithe request fails with the existing problem response |
| Broker currency not a known `Currency` | That broker's credits are left out by the adapter |
| Negative credit | Lowers the month's investment income; the month's total may be negative only if the credits are |

## 7. Testing Strategy

Per the `testing-guide-Financial` skill; xUnit + FluentAssertions; `Category=Unit` unless noted.

**Stage 1 — `Tests/Financial.Investment.Application.Tests/Services/CreditServiceTests.cs`**
- `GetCreditsBetween_Returns_Credits_From_Active_And_Historic_Brokers`
- `GetCreditsBetween_Includes_Both_Range_Ends_And_Excludes_Outside`
- `GetCreditsBetween_Maps_Net_Amount_Currency_And_Broker`
- `GetCreditsBetween_Returns_Empty_When_No_Credits`

**Stage 2 — Domain, `Tests/Financial.CashFlow.Domain.Tests/Rules/InvestmentIncomeRuleTests.cs`**
- `Counts_Gbp_Income_On_Or_After_Start_Month` (first day of the start month counts)
- `Does_Not_Count_Before_Start_Month` (last day of the previous month)
- `Does_Not_Count_Non_Gbp_Income` (BRL, USD)
- `Counts_Nothing_Without_Start_Month`

**Stage 2 — Application, `Tests/Financial.CashFlow.Application.Tests/Services/TitheServiceTests.cs`** (stub port)
- `Summary_Adds_Counted_Investment_Income_To_Income_Base` (criteria 1, 9)
- `Summary_Ignores_Brl_Investment_Income` (2)
- `Months_Before_Start_Month_Are_Unchanged` (3)
- `No_Start_Month_Keeps_Tithe_As_Today` (4)
- `Negative_Investment_Income_Lowers_Base` (7)
- `Carry_In_And_Balance_After_Start_Month_Use_New_Base` (8)
- `Year_Reads_Investment_Income_Once_Over_The_Whole_Range`
- `TitheOptions` parsing: valid `yyyy-MM`, missing, invalid (in the same project, `Configuration/TitheOptionsTests.cs`)

**Stage 2 — API, `Tests/Financial.Api.Tests/Acceptance/InvestmentIncomeTitheAcceptanceTests.cs`** (`Category=Integration`, real adapter, factory configured with `CashFlow:Tithe:InvestmentIncomeFrom`)
- A GBP-broker credit created through the Investment API in the start month appears in that month's `investmentIncome` and `incomeBase`; editing it and deleting it change the next read (criteria 1, 6; cross-feature backend part).
- A credit on a sold asset (historic broker) counts (5).
- The Summary and Income endpoints for that month are unchanged (10).
- The test creates its own GBP broker, asset and credit rather than adding them to `data.test.json`, so other tests' counts don't move.

**Existing tests that must keep passing:** `BoundedContextIsolationTests` (11), `ControllerDependencyRuleTests`, `OpenApiContractTests` after regeneration, `TitheViewAcceptanceTests`, `TitheEndpointsTests`.

**Definition of Done items:** criterion 12 (live configuration) is checked by reading `appsettings.Production.json` in review; `ProgramWiringTests` (or the existing wiring test) resolves `ITitheService` and `IInvestmentIncomeReader`.

**PRD Section 9 map**

| # | Criterion | Where |
|---|-----------|-------|
| 1 | GBP credit adds net amount | Application + API |
| 2 | BRL never changes tithe | Domain + Application |
| 3 | Before start month unchanged | Domain + Application |
| 4 | No setting = today | Domain + Application |
| 5 | Inactive/sold count | Stage 1 + API |
| 6 | Edit/delete changes next read | API |
| 7 | Negative lowers | Application |
| 8 | Carry-in and balance | Application |
| 9 | `income`, `investmentIncome`, sum | Application + contract snapshot |
| 10 | Other screens unchanged | API |
| 11 | Isolation test, adapter in Api | Architecture tests |
| 12 | Live config `2027-01` | Review (DoD) |
| Cross | Jan 2027 Trading 212 dividend | API (backend part); screen part in F02 |
