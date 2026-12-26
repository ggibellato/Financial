# P77 Investment Income in the Tithe

## 1. Executive Summary

Credits recorded in the Investment area (dividends and other income) from the brokers the user marks as included in the tithe count towards the monthly tithe automatically, from January 2027. Only GBP brokers can be marked, so the tithe never mixes currencies. The user stops typing UK dividends into CashFlow by hand a second time.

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

1. Credits of the brokers marked as included in the tithe, dated from January 2027, count towards the tithe without being typed into CashFlow.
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

- As the user, I want to mark which brokers count towards the tithe when I edit a broker, so I choose exactly whose income is included.
- As the user, I want each month's net credits of those brokers added to the tithe base, so I don't type them into CashFlow again.
- As the user, I want a credit I edit or delete in the Investment area to change the tithe at once, so the two never drift.
- As the user, I want the months before January 2027 left as they are, so my hand-typed dividends aren't counted twice.

### F02. Investment Income on the Tithe Tab

- As the user, I want the Tithe card and the year table to show the investment income apart from the income typed into CashFlow, so I can see where the income base comes from.

## 6. Functionalities

### F01. UK Investment Income in the Tithe Base

**Including a broker in the tithe**
- A broker has an "Include in tithe" setting, off by default. Existing data reads as off, so no data migration is needed.
- The setting is a checkbox in the existing broker dialog (create and edit), shown only for GBP brokers, the way legal name and CNPJ show only for BRL brokers.
- Only a GBP broker can be included. On any other currency Investment keeps the setting off, as it drops legal name and CNPJ on a non-BRL broker; changing an included broker's currency away from GBP turns it off.
- A broker name can have both an Active and a Historic record. Setting it on one record sets it on both, the way legal name and CNPJ are copied to the other record today.
- After F01 ships, the user ticks Trading 212, Freetrade and Coinbase before January 2027.

**Which credits count**
- Every credit of a broker included in the tithe whose own currency is GBP. CashFlow checks the currency again, so a non-GBP amount never reaches the tithe even if the data were edited by hand.
- Every credit type (Dividend, JCP, Coupon, SecuritiesLendingIncome).
- Credits of every broker, portfolio and asset, active or not: a credit on an asset sold since still counts.
- The amount is the credit's net amount: value minus withheld tax minus intermediation fee. A negative credit (a correction) lowers the month's investment income.
- A credit counts in the month of its date.

**From when**
- A stored setting, "Ignore investment income through" (a month, kept in the CashFlow data file), leaves out every credit dated in or before that month. Set to December 2026, credits count from January 2027. Empty, every credit counts. It is edited on the Settings → Tithe page (F03). It replaced, after release, a configuration setting (`CashFlow:Tithe:InvestmentIncomeFrom`), which is removed.
- The user stops typing UK dividends into CashFlow from January 2027. The hand-typed Sep to Nov 2026 incomes stay.

**How it is worked out**
- The tithe base of a month is the sum of the month's CashFlow incomes, as today, plus the month's investment income.
- The tithe (10%), the balance and the carry-in are worked out from that base exactly as today.
- Nothing is stored. Each read of the Tithe tab reads the credits again.
- When the Investment data can't be read, the tithe request fails with the usual error. The app never shows a tithe that silently leaves out investment income.

**Boundaries between the contexts**
- CashFlow declares the port (in its Application layer) and the model it returns, in its own terms: date, net amount, currency.
- The rule of which investment income counts in the tithe base (GBP only, from the start month) belongs to CashFlow.
- Investment owns the broker's "Include in tithe" setting, as the user's choice about their own brokers, and exposes a query for the credits of included brokers in a period, with each credit's currency. It doesn't work out anything about the tithe.
- The adapter between them lives in `Financial.Api`, which already composes both contexts. It only translates.
- `BoundedContextIsolationTests` keeps passing: no CashFlow assembly references Investment, and the reverse.

**API**
- `BrokerDTO`, `BrokerCreateDTO` and `BrokerUpdateDTO` gain `includeInTithe`.
- Each tithe month in `GET` tithe summary and year responses gains two figures: `income` (CashFlow incomes) and `investmentIncome`. `incomeBase` stays and is their sum.

**Design checks** (`docs/rules/design.md`)
1. *Where it belongs:* CashFlow owns the tithe and the rule of which investment income counts; Investment owns the credits and the per-broker setting, and answers a query.
2. *Layers and direction:* Investment.Domain (broker setting, GBP-only rule) ← Investment.Application (broker update, query) ← Api adapter → CashFlow.Application (port, `TitheService`) → CashFlow.Domain (rule). No Infrastructure change in Investment: the JSON resolver already reads private setters, and a missing value reads as off.
3. *What keeps Domain clean:* the port is declared in CashFlow.Application and returns a CashFlow model; the Domain rule takes plain values. Neither Domain sees the other context or any storage.
4. *SOLID:* dependency inversion at the port (CashFlow depends on its own interface, the adapter depends on both); single responsibility in the adapter (translation only) and the rule (what counts); open/closed in `TitheService`, which gains a second income source without changing how the tithe, balance or carry-in are worked out.

**Stages and tests**
- *Stage 1, Include in tithe on a broker:* the Domain setting and its GBP-only rule, applied to both records of a name; the broker DTOs and service; the checkbox in the broker dialog; the OpenAPI snapshot and generated web types. Domain tests (GBP only, currency change turns it off, both records), service tests, dialog tests. Usable on its own: the user can mark brokers before the tithe reads them.
- *Stage 2, Investment query:* a query on the existing credit query service returning the credits of included brokers in a date range with each credit's currency, across every portfolio and asset in any state, Active and Historic. Application tests over the in-memory repository: range edges, inactive and sold items included, excluded brokers left out, net amount. A working boundary on its own, used by F01 stage 3.
- *Stage 3, CashFlow and API:* the port and its model, the Domain rule, the start month setting, `TitheService` and the two DTO figures, the adapter and its registration, the live configuration, then the OpenAPI snapshot and generated web types. Domain tests for the rule (currency, start month, negative amounts); `TitheService` tests with a stub port (base, balance and carry-in across the start month, setting missing); one API test through the real adapter over test data; the isolation test unchanged and passing.

### F02. Investment Income on the Tithe Tab

**Tithe card**
- Shows "Income" and "Investment income" above "Income base". The two lines add up to the income base.
- The card reads in two groups (user decision after release, 2026-12-19): Income, Investment income and Income base, with a rule above Income base as their total; then, after a gap, "Tithe (10%)", Tithe paid, the carry-in and the balance, ruled as today.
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

- Including a non-GBP broker (XPI or any BRL broker), and currency conversion.
- Investment income in the Summary tab, Income tab, Month result or any account balance.
- Moving savings interest or other "Dividendo Juros" incomes out of CashFlow.
- Changing or deleting the hand-typed AGNC incomes of Sep to Nov 2026.
- Domain events, a message bus or copying credits into the CashFlow data file.
- A separate Income bounded context.

### F03. Ignore Investment Income Through a Month

Added after release at the user's request (2026-12-19).

**Why**
- People who already recorded dividends before this feature existed would see those old credits added to past tithe months, which they already settled. The setting lets them leave that legacy data out instead of deleting it.

**The setting**
- A month, "Ignore investment income through", stored in the CashFlow data file (`TitheInvestmentIncomeIgnoredThrough`). No configuration setting.
- Empty: every investment income counts. A month: credits dated up to the end of that month are left out; counting starts the month after.

**Settings → Tithe page**
- A new page in the Settings section with a month field and Save, and help text next to the field: what the field does, and that it is a legacy setting for people who already have dividend records from before the feature existed.
- Clearing the field and saving makes every month count.
- States: loading, load error with Try again, saving, save error keeping the typed value, saved, unsaved changes as on the other Settings pages.

**API**
- `GET` and `PUT tithe/settings` read and write the month.

**Delivery**
- One PR (user decision, 2026-12-19, over the 8-file limit): shipping the stored setting without its page would have left past months counting legacy dividends with no way to set the month.

## 8. Dependency Graph

```
F01 (broker setting, query, tithe; three PRs) ──> F02 (web)
F01 ──> F03 (stored setting and Settings → Tithe page, one PR)
```

### Execution Waves

| Wave | Feature | Delivers |
|---|---|---|
| 1 | F01 UK investment income in the tithe base | Stage 1: "Include in tithe" on a broker, with the dialog checkbox. Stage 2: Investment query of included brokers' credits in a period. Stage 3: CashFlow port, rule, adapter, start month setting, API figures |
| 2 | F02 Investment income on the Tithe tab | Tithe card lines and year table columns |
| 3 | F03 Ignore investment income through a month | Stored setting read by the tithe, configuration removed, API and Settings → Tithe page, in one PR |

Each PR leaves `main` deployable. After F01 the tithe already includes the included brokers' income from January 2027; F02 makes it visible.

### Priority levels

| Feature | Priority |
|---|---|
| F01 | Must |
| F02 | Must |

## 9. Acceptance Criteria

### F01. UK Investment Income in the Tithe Base

- [x] **P77-F01-uk-investment-income-in-the-tithe-base-01** The broker dialog shows an "Include in tithe" checkbox for GBP brokers only, saved on create and edit.
- [x] **P77-F01-uk-investment-income-in-the-tithe-base-02** Investment keeps "Include in tithe" off on a non-GBP broker, and changing an included broker's currency away from GBP turns it off.
- [x] **P77-F01-uk-investment-income-in-the-tithe-base-03** Setting "Include in tithe" on a broker's Active or Historic record sets it on both.
- [x] **P77-F01-uk-investment-income-in-the-tithe-base-04** A credit of an included broker dated in or after the start month adds its net amount (value − withheld − fee) to its month's tithe base.
- [x] **P77-F01-uk-investment-income-in-the-tithe-base-05** A credit of a broker not included never changes the tithe.
- [x] **P77-F01-uk-investment-income-in-the-tithe-base-06** A credit whose currency isn't GBP never changes the tithe.
- [x] **P77-F01-uk-investment-income-in-the-tithe-base-07** A credit dated in or before the ignored-through month never changes the tithe; those months keep the same income base, tithe and balance as before.
- [x] **P77-F01-uk-investment-income-in-the-tithe-base-08** With no ignored-through month set, the investment income of every month counts (changed with F03; before, no investment income counted).
- [x] **P77-F01-uk-investment-income-in-the-tithe-base-09** Credits of inactive brokers, portfolios and sold assets count.
- [x] **P77-F01-uk-investment-income-in-the-tithe-base-10** Editing or deleting a credit changes the next tithe read with no other step.
- [x] **P77-F01-uk-investment-income-in-the-tithe-base-11** A negative credit lowers the month's investment income.
- [x] **P77-F01-uk-investment-income-in-the-tithe-base-12** The carry-in and balance of months after the start month use the new income base.
- [x] **P77-F01-uk-investment-income-in-the-tithe-base-13** Tithe responses have `income`, `investmentIncome` and `incomeBase = income + investmentIncome`.
- [x] **P77-F01-uk-investment-income-in-the-tithe-base-14** The Summary tab, Income tab, Month result and account balances don't change.
- [x] **P77-F01-uk-investment-income-in-the-tithe-base-15** `BoundedContextIsolationTests` passes; the adapter is in `Financial.Api`.
- [x] **P77-F01-uk-investment-income-in-the-tithe-base-16** No configuration setting controls investment income in the tithe; the ignored-through month is stored data (changed with F03; first shipped as configuration set to `2027-01`).

### F02. Investment Income on the Tithe Tab

- [x] **P77-F02-investment-income-on-the-tithe-tab-01** The Tithe card shows "Income" and "Investment income" above "Income base".
- [x] **P77-F02-investment-income-on-the-tithe-tab-02** The year table shows "Income" and "Investment income" columns with totals, right-aligned.
- [x] **P77-F02-investment-income-on-the-tithe-tab-03** Months before the start month show 0.00 investment income.
- [x] **P77-F02-investment-income-on-the-tithe-tab-04** The new lines are read by screen readers with their labels, on desktop and mobile.
- [x] **P77-F02-investment-income-on-the-tithe-tab-05** The Tithe card shows Income base as the ruled total of the income group, and "Tithe (10%)", Tithe paid, carry-in and balance as a separate group after a gap.

### F03. Ignore Investment Income Through a Month

- [x] **P77-F03-ignore-investment-income-through-a-month-01** The ignored-through month is stored in the CashFlow data file and survives a restart; there is no configuration setting for it.
- [x] **P77-F03-ignore-investment-income-through-a-month-02** Set to December 2026, a credit dated 31 December 2026 doesn't count and one dated 1 January 2027 does; empty, both count.
- [x] **P77-F03-ignore-investment-income-through-a-month-03** The Settings → Tithe page shows the month, saves a new one or an empty value, and shows help text explaining it is a legacy setting for dividend records from before the feature existed.

### Cross-Feature Integration

- [x] **P77-CF-cross-feature-01** With Trading 212 included in the tithe, a Trading 212 dividend recorded in January 2027 shows on the Tithe tab for January 2027 without any CashFlow entry, and the tithe owed rises by 10% of its net amount.
