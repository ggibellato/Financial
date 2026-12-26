# P77 Investment Income in the Tithe: summary

Full PRD: [prd-investment-income-tithe.md](prd-investment-income-tithe.md)

## What matters

- **The idea.** Credits recorded in the Investment area for the brokers you mark "Include in tithe" (GBP brokers only: Trading 212, Freetrade, Coinbase) count towards the monthly tithe from January 2027, so UK dividends are no longer typed into CashFlow a second time.
- **No new bounded context, no events.** The tithe stays a CashFlow calculation worked out on demand. CashFlow reads the credits through a port it owns; an adapter in `Financial.Api` translates Investment's answer. Nothing is copied between the data files, so edits and deletes of credits correct the tithe straight away.
- **Nothing in the past moves.** Months before January 2027, including the hand-typed AGNC incomes of Sep to Nov 2026, stay exactly as they are.
- **Two features:**

  | Wave | Feature | What it adds |
  |---|---|---|
  | 1 | F01 UK investment income in the tithe base | "Include in tithe" on a broker with a dialog checkbox (stage 1); Investment query (stage 2); CashFlow port, rule, adapter, start month setting, `income` and `investmentIncome` in the API (stage 3) |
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
- F01 review: the start month is set in Production and Development configuration. Replaced after release (2026-12-19, F03): a stored "Ignore investment income through" month on a Settings → Tithe page; empty means every month counts; no configuration setting.
- F01 review (replaces "any GBP broker counts"): each broker has an "Include in tithe" setting in Investment, edited in the broker dialog; only GBP brokers can be included; setting it on a broker's Active or Historic record sets it on both.

### By the AI (review these)

**What counts**
- Investment keeps "Include in tithe" off on a non-GBP broker (as it drops legal name and CNPJ on non-BRL brokers), and changing an included broker's currency away from GBP turns it off; CashFlow also counts only GBP credits.
- Existing brokers read as not included; you tick Trading 212, Freetrade and Coinbase after F01 ships.
- Every credit type counts (Dividend, JCP, Coupon, SecuritiesLendingIncome).
- Credits on inactive brokers, portfolios and sold assets count.
- A credit counts in the month of its date; a negative credit lowers that month.

**How**
- The ignored-through month is stored in the CashFlow data file (F03), read on every tithe request; missing means every month counts.
- If the Investment data can't be read, the tithe request fails rather than showing a lower tithe.
- The API keeps `incomeBase` and adds `income` and `investmentIncome`.
- Labels: "Income", "Investment income" on the card; "Income", "Investment income" as table columns.

**Slicing**
- F01 is three PRs (broker setting and checkbox, Investment query, then CashFlow and API) to stay within 8 code files each; F02 is one web PR.

**Out of scope**
- Including a non-GBP broker and currency conversion, a separate Income context, domain events, copying credits into CashFlow, moving savings interest out of CashFlow.
