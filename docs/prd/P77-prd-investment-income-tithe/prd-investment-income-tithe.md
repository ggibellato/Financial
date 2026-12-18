# P77 Investment Income in the Tithe

## 1. Executive Summary

Credits recorded in the Investment area (dividends and other income) from the UK brokers count towards the monthly tithe automatically, from January 2027. The user stops typing UK dividends into CashFlow by hand a second time.

It is for the single user of this self-hosted tool, who records broker credits in the Investment area and pays a tithe of 10% of each month's net income from CashFlow.

The tithe stays a CashFlow calculation, worked out on demand and never stored. CashFlow reads the credits it needs from the Investment bounded context through a port it owns, so neither context references the other. Nothing is copied between the two data files, so editing or deleting a credit corrects the tithe straight away. The Tithe tab shows the investment income as its own line, beside the income typed into CashFlow.

## 2. Problem and Opportunity

### The Problem

**The same dividend is recorded twice**
- A Trading 212 dividend is recorded in the Investment area as a credit (value, withheld tax, fees).
- To make it count towards the tithe, the user also types it into CashFlow as a "Dividendo Juros" income with no bank (Sep, Oct and Nov 2026 for Trading 212 ISA AGNC).
- The two records can drift: the Nov 2026 credit has value 18.24 with 3.22 withheld, and the hand-typed income is 18.24, the value before withholding.

**Some UK income never reaches the tithe**
- Freetrade dividends are recorded as credits but have never been typed into CashFlow.
- Nothing warns the user when a credit was recorded but not copied.

### The Opportunity

- **Record once:** the credit in the Investment area is the only record; the tithe reads it.
- **Always in step:** the tithe is already worked out on demand, so reading the credits at the same moment keeps it right after any edit or delete.
- **Visible:** a separate line shows how much of the income base came from investments.

## 3. Target Audience

### Primary Users

**The household finance owner**
- Records broker credits in the Investment area as they arrive.
- Checks the Tithe tab each month and pays the tithe from a bank account.
- Expects past tithe months and the carried-forward balance to stay exactly as they are.

## 4. Objectives

### Product Objectives

1. UK broker credits dated from January 2027 count towards the tithe without being typed into CashFlow.
2. The income base, tithe and balance of every month before January 2027 stay exactly as they are.
3. The Tithe tab shows the investment part of the income base.
4. Nothing else changes: the Summary tab, Income tab, Month result, account balances and the Investment area are untouched.

### Success Metrics

| Metric | Target |
|---|---|
| UK dividends typed into CashFlow from Jan 2027 | None |
| Tithe months before Jan 2027 that change | None |
| Credits edited or deleted whose tithe effect needs a manual fix | None |

## 5. User Stories

### F01. UK Investment Income in the Tithe Base

- As the user, I want each month's net UK broker credits added to the tithe base, so I don't type them into CashFlow again.
- As the user, I want a credit I edit or delete in the Investment area to change the tithe at once, so the two never drift.
- As the user, I want the months before January 2027 left as they are, so my hand-typed dividends aren't counted twice.

### F02. Investment Income on the Tithe Tab

- As the user, I want the Tithe card and the year table to show the investment income apart from the income typed into CashFlow, so I can see where the income base comes from.

## 6. Functionalities

### F01. UK Investment Income in the Tithe Base

**Which credits count**
- Every credit of a broker whose currency is GBP (today Trading 212, Freetrade and Coinbase, and any GBP broker added later). XPI (BRL) is left out, as today.
- Every credit type (Dividend, JCP, Coupon, SecuritiesLendingIncome).
- Credits of every broker, portfolio and asset, active or not: a credit on an asset sold since still counts.
- The amount is the credit's net amount: value minus withheld tax minus intermediation fee. A negative credit (a correction) lowers the month's investment income.
- A credit counts in the month of its date.

**From when**
- Only credits dated in or after the start month count. The start month is a setting in configuration (`CashFlow:Tithe:InvestmentIncomeFrom`, `yyyy-MM`), set to `2027-01` for the live install and the local development app (`appsettings.Production.json` and `appsettings.Development.json`).
- When the setting is missing, no investment income counts. Test and example data stay as they are.
- The user stops typing UK dividends into CashFlow from January 2027. The hand-typed Sep to Nov 2026 incomes stay.

**How it is worked out**
- The tithe base of a month is the sum of the month's CashFlow incomes, as today, plus the month's investment income.
- The tithe (10%), the balance and the carry-in are worked out from that base exactly as today.
- Nothing is stored. Each read of the Tithe tab reads the credits again.
- When the Investment data can't be read, the tithe request fails with the usual error. The app never shows a tithe that silently leaves out investment income.

**Boundaries between the contexts**
- CashFlow declares the port (in its Application layer) and the model it returns, in its own terms: date, net amount, currency.
- The rule of which investment income counts (GBP only, from the start month) belongs to CashFlow.
- Investment exposes a query for the credits in a period, with each credit's broker currency. It knows nothing about the tithe.
- The adapter between them lives in `Financial.Api`, which already composes both contexts. It only translates.
- `BoundedContextIsolationTests` keeps passing: no CashFlow assembly references Investment, and the reverse.

**API**
- Each tithe month in `GET` tithe summary and year responses gains two figures: `income` (CashFlow incomes) and `investmentIncome`. `incomeBase` stays and is their sum.

**Design checks** (`docs/rules/design.md`)
1. *Where it belongs:* CashFlow owns the tithe and the rule of which investment income counts; Investment owns the credits and only answers a query.
2. *Layers and direction:* Investment.Application (query) ← Api adapter → CashFlow.Application (port, `TitheService`) → CashFlow.Domain (rule). No Domain or Infrastructure change in Investment.
3. *What keeps Domain clean:* the port is declared in CashFlow.Application and returns a CashFlow model; the Domain rule takes plain values. Neither Domain sees the other context or any storage.
4. *SOLID:* dependency inversion at the port (CashFlow depends on its own interface, the adapter depends on both); single responsibility in the adapter (translation only) and the rule (what counts); open/closed in `TitheService`, which gains a second income source without changing how the tithe, balance or carry-in are worked out.

**Stages and tests**
- *Stage 1, Investment query:* a query on the existing credit query service returning every credit in a date range with its broker's currency, across every broker, portfolio and asset in any state. Application tests over the in-memory repository: range edges, inactive and sold items included, net amount. A working boundary on its own, used by F01 stage 2.
- *Stage 2, CashFlow and API:* the port and its model, the Domain rule, the start month setting, `TitheService` and the two DTO figures, the adapter and its registration, the live configuration, then the OpenAPI snapshot and generated web types. Domain tests for the rule (currency, start month, negative amounts); `TitheService` tests with a stub port (base, balance and carry-in across the start month, setting missing); one API test through the real adapter over test data; the isolation test unchanged and passing.

### F02. Investment Income on the Tithe Tab

**Tithe card**
- Shows "Income" and "Investment income (UK brokers)" above "Income base". The two lines add up to the income base.
- "No income this month." shows only when the income base is zero, as today.

**Year table**
- Gets "Income" and "Investment income" columns before "Income base", each with its total in the totals row.
- Values are right-aligned like the other money columns. On narrow screens each row shows the two new figures with their labels, like the other cells.

**States**
- Loading, error and empty states are the tab's existing ones. There is nothing to save and no new control.

**Tests**
- Vitest for `TitheTab`: both lines and the income base, the two columns with totals, zero investment income, the empty-month text.
- The `docs/ui/review-checklist.md` items for the Tithe tab, on desktop and mobile widths.

## 7. Out of Scope

- XPI and any BRL credit, and currency conversion.
- A per-broker on/off setting.
- Investment income in the Summary tab, Income tab, Month result or any account balance.
- Moving savings interest or other "Dividendo Juros" incomes out of CashFlow.
- Changing or deleting the hand-typed AGNC incomes of Sep to Nov 2026.
- Domain events, a message bus or copying credits into the CashFlow data file.
- A separate Income bounded context.
- Changing the start month from the app (it is configuration).

## 8. Dependency Graph

```
F01 (backend, two PRs) ──> F02 (web)
```

### Execution Waves

| Wave | Feature | Delivers |
|---|---|---|
| 1 | F01 UK investment income in the tithe base | Stage 1: Investment query of credits in a period. Stage 2: CashFlow port, rule, adapter, start month setting, API figures |
| 2 | F02 Investment income on the Tithe tab | Tithe card lines and year table columns |

Each PR leaves `main` deployable. After F01 the tithe already includes UK investment income from January 2027; F02 makes it visible.

### Priority levels

| Feature | Priority |
|---|---|
| F01 | Must |
| F02 | Must |

## 9. Acceptance Criteria

### F01. UK Investment Income in the Tithe Base

- [ ] A GBP-broker credit dated in or after the start month adds its net amount (value − withheld − fee) to its month's tithe base.
- [ ] A credit of a BRL broker never changes the tithe.
- [ ] A credit dated before the start month never changes the tithe; every month before the start month has the same income base, tithe and balance as before.
- [ ] With no start month configured, the tithe is exactly as today.
- [ ] Credits of inactive brokers, portfolios and sold assets count.
- [ ] Editing or deleting a credit changes the next tithe read with no other step.
- [ ] A negative credit lowers the month's investment income.
- [ ] The carry-in and balance of months after the start month use the new income base.
- [ ] Tithe responses have `income`, `investmentIncome` and `incomeBase = income + investmentIncome`.
- [ ] The Summary tab, Income tab, Month result and account balances don't change.
- [ ] `BoundedContextIsolationTests` passes; the adapter is in `Financial.Api`.
- [ ] The Production and Development configuration set `CashFlow:Tithe:InvestmentIncomeFrom` to `2027-01`; the base configuration and tests don't.

### F02. Investment Income on the Tithe Tab

- [ ] The Tithe card shows "Income" and "Investment income (UK brokers)" above "Income base".
- [ ] The year table shows "Income" and "Investment income" columns with totals, right-aligned.
- [ ] Months before the start month show 0.00 investment income.
- [ ] The new lines are read by screen readers with their labels, on desktop and mobile.

### Cross-Feature Integration

- [ ] A Trading 212 dividend recorded in January 2027 shows on the Tithe tab for January 2027 without any CashFlow entry, and the tithe owed rises by 10% of its net amount.
