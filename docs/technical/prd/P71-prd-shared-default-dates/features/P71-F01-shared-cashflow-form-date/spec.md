# Spec: F01. Shared CashFlow Form Date

**Complexity:** simple (web only, no API or data change)

## 1. Technical Overview

**What:** Every CashFlow create form reads and writes one remembered date, `financial.createFormDefault.cashflow.date`, instead of its own key. The date is written only after a successful **create**, never after an edit.

**Why:** `utils/createFormDefaults.ts` already holds the viewed-month rule (`getCreateFormDate`) and the session-storage access, but each hook passes its own `DATE_KEY` (`expense.date`, `income.date`, ...). Swapping those nine keys for one shared constant is what makes the forms agree. The Card credit refund form doesn't remember a date at all today (it always opens on today), so it has to join explicitly.

**Scope:**

Included:
- One exported CashFlow key constant in `createFormDefaults.ts`, used by all 10 forms.
- Stored values that are not a valid ISO date are ignored (treated as absent) by `getCreateFormDate`.
- Date written on successful create only, in all 10 forms. Today, every hook with an edit path also writes it after an edit; that stops.
- Card credit refund opens on the shared date (viewed-month rule, capped at today), and writes it after a successful refund.

Input contracts: the viewed month (`{ year, month }`) each hook already receives through `AccountFormSettings.viewedMonth` or its own `viewedMonth` parameter. Card credit refund gets it from `useAccountActionForms`, which already holds `viewedMonth`.

Output contracts: none consumed by other features. F03 never reads this value, and saving a form never writes the remembered month.

Excluded:
- Other per-form defaults (payment source, category, bank, income source, transfer counterpart, Mensais area): unchanged keys and behaviour.
- Balance start date (`AccountFormDialog`), card statement payment date (`useCardStatements`, `usePayCardStatementForm`), UK bill expense prompt (`UkExpensePromptDialog`): still today.
- Investment forms (F02).

## 2. Architecture Impact

```mermaid
graph TD
    A["Account screen (viewed month)"] --> B["Form hooks (10)"]
    B -->|"open: getCreateFormDate(CASHFLOW_DATE_KEY, viewedMonth)"| C["utils/createFormDefaults.ts"]
    B -->|"create succeeded: setStoredDefault(CASHFLOW_DATE_KEY, date)"| C
    C --> D["utils/safeStorage.ts (session)"]
```

Affected: `utils/createFormDefaults.ts`; hooks `useExpenseForm`, `useIncomeForm`, `useAccountTransferForm`, `useBalanceAdjustmentForm`, `useExternalPaymentForm`, `usePayRecurringBill`, `usePotDepositForm`, `usePotWithdrawalForm`, `useSettlementEntryForm`, `useCardCreditRefundForm`; `useAccountActionForms` (passes `viewedMonth` to the refund form).

## 3. Technical Decisions

| Decision | Chosen Approach | Alternative Considered | Trade-off |
|----------|----------------|----------------------|-----------|
| Where the shared key lives | Exported constant `CASHFLOW_DATE_KEY = 'cashflow.date'` in `createFormDefaults.ts`, next to the storage prefix | A new `getCashFlowFormDate(viewedMonth)` wrapper | Hooks still call the generic helpers; the wrapper would add a second API for the same thing |
| Invalid stored value | `getCreateFormDate` treats a value that isn't a real `yyyy-MM-dd` date as absent | Trust the stored string, as today | One extra check; protects every form from a hand-edited or stale value |
| Write on edit | Write only when the save was a create | Keep writing on edit | Small behaviour change in every hook with an edit path; required by the PRD and stops an old transaction's date from becoming the default |
| Old keys | Not read, not cleaned up | Read old keys as a fallback | Session storage ends with the tab, so a fallback would be dead code within a day |
| Refund dirty check | Keep the date the form opened with in state and compare against it | Compare against `todayIsoDate()` as today | Needed because the opened date is no longer always today |
| Slicing | Two PRs: (1) shared key, validation and create-only writes in `createFormDefaults` + 9 hooks; (2) Card credit refund joins | One PR | PR 1 is the same mechanical change repeated (size-limit exception in `docs/rules/design.md`); the refund change is a judgement change, so it goes separately |

## 4. Component Overview

**Frontend (`Financial.Web/src`):**

| File Path | New/Modified | Purpose | Key Responsibilities |
|-----------|--------------|---------|---------------------|
| `utils/createFormDefaults.ts` | Modified | Shared default storage | Export `CASHFLOW_DATE_KEY`; ignore stored dates that aren't valid ISO dates |
| `hooks/useExpenseForm.ts` | Modified | Expense form | Use the shared key; write only on create (refund cap unchanged) |
| `hooks/useIncomeForm.ts` | Modified | Income form | Use the shared key; write only on create |
| `hooks/useAccountTransferForm.ts` | Modified | Transfer form | Use the shared key; write only on create |
| `hooks/useBalanceAdjustmentForm.ts` | Modified | Adjust balance form | Use the shared key; write only on create |
| `hooks/useExternalPaymentForm.ts` | Modified | External payment form | Use the shared key; write only on create |
| `hooks/usePayRecurringBill.ts` | Modified | Pay recurring bill | Use the shared key (create-only form) |
| `hooks/usePotDepositForm.ts` | Modified | Pot deposit form | Use the shared key; write only on create |
| `hooks/usePotWithdrawalForm.ts` | Modified | Pot withdrawal form | Use the shared key; write only on create |
| `hooks/useSettlementEntryForm.ts` | Modified | Settlement entry form | Use the shared key (future-date cap unchanged); write only on create |
| `hooks/useCardCreditRefundForm.ts` | Modified (PR 2) | Card credit refund | Open on the shared date with the viewed-month rule capped at today; write after a successful refund; dirty check against the opened date |
| `hooks/useAccountActionForms.ts` | Modified (PR 2) | Account action forms | Pass `viewedMonth` to the refund form |

## 5. API Contracts

None. No request or response changes; the OpenAPI snapshot is untouched.

## 6. Data Model

No server data. Browser session storage only:

| Key | Format | Written by | Read by |
|-----|--------|------------|---------|
| `financial.createFormDefault.cashflow.date` | `yyyy-MM-dd` | The 10 CashFlow create forms, after a successful create | The same 10 forms on open |

No longer used: `financial.createFormDefault.{expense,income,transfer,balanceAdjustment,externalPayment,payRecurringBill,potDeposit,potWithdrawal,settlementEntry}.date`.

## 7. Testing Strategy

Vitest + Testing Library hook tests, following the existing `hooks/__tests__/*` setup (clear `sessionStorage` in `beforeEach`, fixed clock with `vi.setSystemTime`).

| Test File | Test Type | Target |
|-----------|-----------|--------|
| `utils/__tests__/createFormDefaults.test.ts` | Unit | Validation of stored dates |
| `hooks/__tests__/useExpenseForm.test.ts` and the 8 other form hook tests | Unit | Shared key, create-only write |
| `hooks/__tests__/useCardCreditRefundForm.test.ts` | Unit | Refund joins the shared date (PR 2) |
| `hooks/__tests__/useAccountActionForms.test.ts` | Unit | Cross-form sharing (PR 2) |

| Test Function | Description | Assertions |
|---------------|-------------|------------|
| `getCreateFormDate ignores a stored value that is not a date` | Stored `'garbage'` and `'2026-02-30'` | Falls back to the viewed-month rule |
| `<form> opens on the CashFlow date saved by another form` (one per hook) | Seed `cashflow.date` = 2026-11-14, viewed month November 2026 | Form date is 2026-11-14 |
| `<form> writes the CashFlow date after a create` (one per hook) | Create succeeds with 2026-11-20 | Stored `cashflow.date` is 2026-11-20 |
| `<form> leaves the CashFlow date after an edit` (hooks with an edit path) | Edit saves 2026-09-01 | Stored value unchanged |
| `<form> leaves the CashFlow date after a failed save` | API rejects | Stored value unchanged |
| `expense refund default is capped at today` | Shared date in the future, refund mode | Date is today |
| `refund opens on the shared date in the viewed month` | Viewing October 2026 with 2026-10-20 stored | Date is 2026-10-20 |
| `refund opens on the last day of a past viewed month` | Viewing October 2026, nothing in October stored | Date is 2026-10-31 |
| `refund never defaults after today` | Shared date after today in the current month | Date is today |
| `refund writes the CashFlow date after a successful refund` | Refund saved on 2026-11-03 | Stored value is 2026-11-03 |
| `refund is not dirty when only opened` | Opened on the shared date | `isDirty` is false |
| `saving an expense moves the next income form's date` | Integration through `useAccountActionForms` | Income opens on the expense's date |

Acceptance criteria (PRD §9 F01) map to these tests one to one; "no source file reads the old keys" is checked with a grep in the PR review guide. "Balance start date, card statement payment date and UK bill prompt still default to today" is covered by their existing tests staying green unchanged.

Cross-feature: "saving a CashFlow expense leaves the Investment date unchanged" is asserted in F02's tests, once F02 has landed; whichever of F01/F02 merges second adds it.
