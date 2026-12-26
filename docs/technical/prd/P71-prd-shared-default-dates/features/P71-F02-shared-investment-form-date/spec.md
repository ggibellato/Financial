# Spec: F02. Shared Investment Form Date

**Complexity:** trivial (web only, three hooks)

## 1. Technical Overview

**What:** Add transaction, Add credit and Add price history (price mode) read and write one remembered date, `financial.createFormDefault.investment.date`, instead of `investmentTransaction.date`, `investmentCredit.date` and `priceHistory.date`. The date is written only after a successful create.

**Why:** The three hooks each read `getStoredDefault(DATE_KEY) ?? todayIsoDate()` with their own key. One shared key makes them agree. Investment has no month picker, so the viewed-month rule doesn't apply: `getCreateFormDate(key)` with no viewed month already returns "stored date, or today", and after F01 it also ignores invalid stored values.

**Scope:**

Included:
- One exported Investment key constant in `createFormDefaults.ts`, used by the three hooks.
- The three hooks open on `getCreateFormDate(INVESTMENT_DATE_KEY)`.
- `useTransactions` and `useCredits` write the date only on create and `usePriceHistory` writes it only when a new price is added (today all three also write after an edit). Price history already skips balance mode.
- The shared date is not reset when another node is selected in the tree (it is session storage, independent of the selected node).

Input contracts: none. Output contracts: none. The CashFlow key (F01) and the CashFlow month (F03) are never read or written here.

Excluded:
- Price-history balance mode (still today), corporate action effective date (`useCorporateActions`, still today).
- Remembered transaction type and credit type: unchanged.
- Investment period filters (`selectedFilter`).

## 2. Architecture Impact

```mermaid
graph TD
    A["Investment tree selection"] --> B["useTransactions / useCredits / usePriceHistory"]
    B -->|"open: getCreateFormDate(INVESTMENT_DATE_KEY)"| C["utils/createFormDefaults.ts"]
    B -->|"create succeeded: setStoredDefault(INVESTMENT_DATE_KEY, date)"| C
    C --> D["utils/safeStorage.ts (session)"]
```

## 3. Technical Decisions

| Decision | Chosen Approach | Alternative Considered | Trade-off |
|----------|----------------|----------------------|-----------|
| Key | Exported constant `INVESTMENT_DATE_KEY = 'investment.date'` beside F01's `CASHFLOW_DATE_KEY` | Keep the reads in each hook | One place shows both area keys and that they are different |
| Default lookup | `getCreateFormDate(INVESTMENT_DATE_KEY)` without a viewed month | Keep `getStoredDefault(...) ?? todayIsoDate()` | Reuses F01's invalid-value check instead of duplicating it |
| Order with F01 | Implement after F01 PR 1 (it adds the validation and the key module shape) | Independent | The PRD has no dependency; if F02 lands first, it adds the constant and F01 adds the validation |

## 4. Component Overview

**Frontend (`Financial.Web/src`):**

| File Path | New/Modified | Purpose | Key Responsibilities |
|-----------|--------------|---------|---------------------|
| `utils/createFormDefaults.ts` | Modified | Shared default storage | Export `INVESTMENT_DATE_KEY` |
| `hooks/useTransactions.ts` | Modified | Investment transactions | Open on the shared date; write only on create |
| `hooks/useCredits.ts` | Modified | Investment credits | Open on the shared date; write only on create |
| `hooks/usePriceHistory.ts` | Modified | Price history | Price mode opens on and writes the shared date; balance mode unchanged |

## 5. API Contracts

None.

## 6. Data Model

Browser session storage only:

| Key | Format | Written by | Read by |
|-----|--------|------------|---------|
| `financial.createFormDefault.investment.date` | `yyyy-MM-dd` | Add transaction, Add credit, Add price history (price mode), after a successful create | The same three forms on open |

No longer used: `financial.createFormDefault.{investmentTransaction,investmentCredit,priceHistory}.date`.

## 7. Testing Strategy

| Test File | Test Type | Target |
|-----------|-----------|--------|
| `hooks/__tests__/useTransactions.test.ts` | Unit | Shared date, create-only write, area separation |
| `hooks/__tests__/useCredits.test.ts` | Unit | Shared date, create-only write |
| `hooks/__tests__/usePriceHistory.test.ts` | Unit | Price mode shares; balance mode still today |

| Test Function | Description | Assertions |
|---------------|-------------|------------|
| `new transaction opens on the Investment date` | Seed `investment.date` = 2026-11-14 | Form date is 2026-11-14 |
| `new credit opens on the date a transaction saved` | Transaction create succeeds with 2026-11-14, then open credit | Credit date is 2026-11-14 |
| `price entry opens on the Investment date` | Seed 2026-11-14, price mode | Form date is 2026-11-14 |
| `balance entry still opens on today` | Seed 2026-11-14, balance mode | Form date is today |
| `editing a transaction leaves the Investment date` | Edit saves 2026-01-02 | Stored value unchanged |
| `failed create leaves the Investment date` | API rejects | Stored value unchanged |
| `invalid stored date falls back to today` | Stored `'garbage'` | Form date is today |
| `selecting another holding keeps the Investment date` | Save on holding A, select holding B, open the form | Date is the saved one |
| `transaction save leaves the CashFlow date` | Seed `cashflow.date` = 2026-10-20, create a transaction on 2026-11-14 | `cashflow.date` still 2026-10-20 |
| `CashFlow date is not used by Investment forms` | Seed only `cashflow.date` | Investment form opens on today |

Corporate action effective date staying on today is covered by the existing `useCorporateActions` tests. "No source file reads the old keys" is a grep in the PR review guide. The cross-feature criterion "saving a CashFlow expense leaves the Investment date unchanged" is covered by the last two tests: no CashFlow hook knows the Investment key.
