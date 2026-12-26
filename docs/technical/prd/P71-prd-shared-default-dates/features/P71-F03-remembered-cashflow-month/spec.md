# Spec: F03. Remembered CashFlow Month

**Complexity:** simple (web only, three hooks and one new util)

## 1. Technical Overview

**What:** One remembered CashFlow month, `financial.cashflow.month` (`yyyy-MM`, session storage), shared by the Account screen, the Accounts overview and Investment snapshots. Each view writes the month it shows; each view opened without a valid `?month=` starts on the remembered month instead of the current month.

**Why:** The month source today:
- `useAccountScreen` reads `?month=`, falls back to `currentYearMonth()`, and rewrites the address with the fallback (replace).
- `useOverviewAddress` (Accounts overview) reads `?month=` and falls back to `currentYearMonth()`, without rewriting the address.
- `useInvestmentSnapshots` holds the month in `useMonthSelection(currentYearMonth)` page state.

So every entry without a month (side menu `navTree` route `/cashflow/accounts`, "Go to Accounts", `RootRedirect`, `MovedPageRedirect`) lands on the current month. Replacing the `currentYearMonth()` fallback in those three places with "remembered, else current" fixes every entry point at once, without touching links.

**Scope:**

Included:
- New util for reading and writing the remembered month, with invalid values ignored.
- The three views fall back to the remembered month, and write the month they show whenever it changes.
- The Accounts overview puts the resolved month in the address when it's missing or invalid (replace), as the account screen already does.

Input contracts: a valid `?month=` always wins (address → shown month → remembered). Output contracts: none; F01 never reads or writes the month.

Excluded:
- Annual summary (`useAnnualSummary` year), Mensais, Investment pages: unchanged.
- Links that already pass a month (account selector, overview account links, `MonthTransactionsGrid` links): unchanged.
- The account screen's unsaved-changes guard: unchanged. It changes the address only after the user confirms, so writing on "shown month changed" can't remember a month the user declined.

## 2. Architecture Impact

```mermaid
graph TD
    A["Side menu, redirects, links"] --> B["useAccountScreen"]
    A --> C["useOverviewAddress"]
    A --> D["useInvestmentSnapshots"]
    B -->|"no valid ?month: read; shown month changed: write"| E["utils/cashFlowMonth.ts"]
    C -->|"read / write"| E
    D -->|"initial month: read; picked: write"| E
    E --> F["utils/safeStorage.ts (session)"]
```

## 3. Technical Decisions

| Decision | Chosen Approach | Alternative Considered | Trade-off |
|----------|----------------|----------------------|-----------|
| Where the month lives | Session storage via a small util `utils/cashFlowMonth.ts` (`rememberedCashFlowMonth()` returning `YearMonth \| null`, `rememberCashFlowMonth(yearMonth)`) | A React context provider around the CashFlow routes | Same per-tab lifetime as the F01 date; no provider wiring, and it survives a page reload |
| When to write | An effect on the shown `year`/`month` in each of the three hooks | Write inside each setter | Also covers a `?month=` arriving from a link or bookmark, which the PRD requires; one rule for all three views |
| Fallback order | Valid `?month=` → remembered month → `currentYearMonth()` | Remembered month wins over the address | Keeps links, bookmarks and the Monthly grid's month links authoritative |
| Overview address | Add the same replace-normalisation effect the account screen has | Leave the address without a month | The PRD's address criterion; also makes the overview's own account links and reloads explicit |
| Investment snapshots | `useMonthSelection` initial value becomes the remembered-or-current month; writing stays in `useInvestmentSnapshots` | Change `useMonthSelection` itself | `useMonthSelection` stays a generic state hook |
| Invalid stored value | Parsed with `parseMonthInputValue`; anything it rejects is treated as absent | Trust the string | Same protection as F01's date |

## 4. Component Overview

**Frontend (`Financial.Web/src`):**

| File Path | New/Modified | Purpose | Key Responsibilities |
|-----------|--------------|---------|---------------------|
| `utils/cashFlowMonth.ts` | New | Remembered CashFlow month | Read (validated) and write `financial.cashflow.month` through `safeStorage` |
| `hooks/useAccountScreen.ts` | Modified | Account screen address | Fallback to the remembered month; write the shown month |
| `hooks/useOverviewAddress.ts` | Modified | Accounts overview address | Fallback to the remembered month; put a missing/invalid month in the address (replace); write the shown month |
| `hooks/useInvestmentSnapshots.ts` | Modified | Investment snapshots | Start on the remembered month; write the picked month |
| `Financial.Web/tests/e2e/remembered-month.spec.ts` | New | Browser flow | Account → account → side menu → snapshots keep the month |

## 5. API Contracts

None.

## 6. Data Model

Browser session storage only:

| Key | Format | Written by | Read by |
|-----|--------|------------|---------|
| `financial.cashflow.month` | `yyyy-MM` | Account screen, Accounts overview, Investment snapshots, whenever the shown month changes | The same three views when the address has no valid month |

## 7. Testing Strategy

| Test File | Test Type | Target |
|-----------|-----------|--------|
| `utils/__tests__/cashFlowMonth.test.ts` | Unit | Read/write/validation |
| `hooks/__tests__/useAccountScreen.test.tsx` | Unit | Fallback, write, guard |
| `hooks/__tests__/useOverviewAddress.test.tsx` | Unit | Fallback, address normalisation, write |
| `hooks/__tests__/useInvestmentSnapshots.test.ts` | Unit | Start month, write |
| `Financial.Web/tests/e2e/remembered-month.spec.ts` | E2E (Playwright, seeded test data) | The PRD's experience flow |

| Test Function | Description | Assertions |
|---------------|-------------|------------|
| `remembered month round-trips` | Write October 2026, read | `{ year: 2026, month: 10 }` |
| `invalid remembered month is absent` | Stored `'2026-13'`, `'oops'` | `null` |
| `unavailable storage is absent` | `sessionStorage.getItem` throws | `null`, no error |
| `account screen without month opens on the remembered month` | Remembered October 2026, route without `?month=` | year/month 2026-10; address gets `month=2026-10` |
| `account screen month in the address wins and is remembered` | Remembered October, `?month=2026-03` | Shows March; remembered becomes March |
| `account screen invalid month falls back to the remembered month` | `?month=bad`, remembered October | Shows October |
| `selecting another account keeps the month` | `selectAccount` after picking October | Navigates with `month=2026-10` |
| `nothing remembered falls back to the current month` | Empty storage, fixed clock 2026-12-02 | Shows December 2026 |
| `overview without month opens on and writes the remembered month into the address` | Remembered October, `/cashflow/accounts` | Address `?month=2026-10`, tab kept |
| `overview month change is remembered` | `setMonthInputValue('2026-09')` | Remembered is September |
| `snapshots start on the remembered month` | Remembered October | Fetches `/investment-snapshots/2026/10` |
| `snapshots month pick is remembered` | Pick September | Remembered is September |

The unsaved-changes guard criterion is covered in `AccountScreenPage` tests: decline the guard after changing the month, and assert both the shown and the remembered month are unchanged. "Saving a CashFlow form never moves the month" holds by construction (F01 hooks don't import the month util) and is asserted once in `useAccountActionForms.test.ts`: after a create dated in another month, the remembered month is unchanged.

E2E (`remembered-month.spec.ts`, following `add-expense.spec.ts`'s fixtures and role/label locators): pick October on one account, open another account from the selector, click Accounts in the side menu, open Investment snapshots; each shows October. Then pick September on snapshots and return to Accounts: September.

Cross-feature (PRD §9): "with October remembered and a CashFlow date of 20 Oct, opening any account from the side menu then Add expense shows 20 Oct" is added to the E2E spec once F01 is merged; if F03 lands first, F01's PR adds it.
