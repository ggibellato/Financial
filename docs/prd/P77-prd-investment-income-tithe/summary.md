# P77 Investment Income in the Tithe: summary

Full PRD: [prd-investment-income-tithe.md](prd-investment-income-tithe.md)

## What matters

- **The idea.** Credits recorded in the Investment area for the UK brokers (Trading 212, Freetrade) count towards the monthly tithe from January 2027, so UK dividends are no longer typed into CashFlow a second time.
- **No new bounded context, no events.** The tithe stays a CashFlow calculation worked out on demand. CashFlow reads the credits through a port it owns; an adapter in `Financial.Api` translates Investment's answer. Nothing is copied between the data files, so edits and deletes of credits correct the tithe straight away.
- **Nothing in the past moves.** Months before January 2027, including the hand-typed AGNC incomes of Sep to Nov 2026, stay exactly as they are.
- **Two features:**

  | Wave | Feature | What it adds |
  |---|---|---|
  | 1 | F01 UK investment income in the tithe base | Investment query (stage 1); CashFlow port, rule, adapter, start month setting, `income` and `investmentIncome` in the API (stage 2) |
  | 2 | F02 Investment income on the Tithe tab | Two lines on the Tithe card and two columns in the year table |

## What you need to decide

Nothing is open. Review the "By the AI" list below.

## Decisions already taken

### By you (2026-12-18)

- Investment credits feed the tithe automatically, replacing the dividends typed by hand.
- UK brokers only; XPI's BRL credits stay out of the tithe, so no currency conversion.
- The net amount counts (value minus withheld tax and fees).
- Credits count from January 2027; you keep typing UK dividends for December 2026.
- The Tithe tab shows investment income as a separate line.
- Tithe only: the Summary tab, Income tab, Month result and balances don't change.
- F01 review: any GBP broker counts, including Coinbase and GBP brokers added later; the start month is set in Production and Development configuration.

### By the AI (review these)

**What counts**
- A "UK broker" is a broker whose currency is GBP (confirmed by you in the F01 review).
- Every credit type counts (Dividend, JCP, Coupon, SecuritiesLendingIncome).
- Credits on inactive brokers, portfolios and sold assets count.
- A credit counts in the month of its date; a negative credit lowers that month.

**How**
- The start month is configuration (`CashFlow:Tithe:InvestmentIncomeFrom: 2027-01`), not stored data: no data file change. Missing means no investment income, so test and example data are unchanged.
- If the Investment data can't be read, the tithe request fails rather than showing a lower tithe.
- The API keeps `incomeBase` and adds `income` and `investmentIncome`.
- Labels: "Income", "Investment income (UK brokers)" on the card; "Income", "Investment income" as table columns.

**Slicing**
- F01 is two PRs (Investment query, then CashFlow and API) to stay within 8 code files each; F02 is one web PR.

**Out of scope**
- BRL credits and conversion, a per-broker switch, a separate Income context, domain events, copying credits into CashFlow, changing the start month in the app, moving savings interest out of CashFlow.
