# Technical Spec: P76-F03 Totals With and Without Pending

Complexity: simple.

## 1. Technical Overview

**What:** On a card with "Track pending charges" on, the header shows an "Excluding pending" line under the selected statement's amount and another under "Total owed". Each is the same figure worked out as if the card's pending charges were deleted.

**Why:** The provider's app shows a posted balance and one including pending transactions. The header matches only the second.

**Scope**

Included:
- Application and API: two optional amounts on the account detail the card's page already loads.
- Web: the two lines in the card header.

Excluded:
- Any change to an existing figure, and a second amount anywhere else: Statements tab, "What you owe today", payments-due banner, Accounts overview, calendar, category totals, tithe.
- New domain rules, stored data, endpoints or settings.

**PRD traceability:** Consumes `Account.TracksPendingCharges` (F01) and `Expense.IsPending` (F02) → §3. Provides the two amounts → §5. Capabilities → §3; Experience → §4; Error Handling → none of its own; Section 9 criteria 01-13 and the two cross-feature criteria still open → §7.

**Decisions taken with the user (2026-12-16, F03 review):** the amounts are worked out as if the pending charges were deleted; the statement's line is what would be left to pay, at least 0.00; "Credit" only under "Total owed"; no line on a paid or settled statement; one PR.

## 2. Architecture Impact

Only `AccountQueryService.GetAccount` and the header change. The service runs the existing Domain rules a second time on the records without the pending charges, so Domain needs no change and no figure gets a second definition.

```mermaid
graph TD
    A[AccountHeader] --> B["GET accounts/{id}/{year}/{month}"]
    B --> C["AccountQueryService.GetAccount"]
    C --> D["All records"]
    C --> E["Records without pending charges"]
    D --> F["CardStatementLedger, CardPaymentOrder, CardChargeFilter.TotalOwed"]
    E --> F
    F --> G["ViewedStatement and TotalOwed, as today"]
    F --> H["The two excluding-pending amounts"]
```

## 3. Technical Decisions

| Decision | Chosen Approach | Alternative Considered | Trade-off |
|----------|----------------|----------------------|-----------|
| Calculation | Run the existing rules again on the records without pending charges | Subtract the statement's pending charges from its amount | Subtracting is wrong when credit or a payment moves to another statement, when the minimum payment depends on a 0% purchase, and when payments already cover part. The second run costs one more in-memory pass, only on cards with the switch on |
| Statement amount | The viewed statement's `OutstandingTotal` from the second run, 0.00 when that run has no such month | The amount the header would show for that statement | Without the pending charge a part-paid statement can count as paid, and the header would then show the amount paid instead of what is left |
| Which runs | One path gives the viewed statement for any set of card records; `GetAccount` uses it for both | A separate calculation for the second amount | Tracked and untracked cards both follow automatically, and later changes to the payment order (P74 F05) reach both amounts |
| Paid or settled | No statement amount when the shown statement is marked paid, is covered by payments (`Paid` or `PaidLate`), or is settled | Show 0.00 | PRD. Its figure is the amount paid, which has no pending counterpart |
| Total owed | `CardChargeFilter.TotalOwed` on the records without pending charges; may be negative | Floor at 0.00 | Shown as credit, as today. A pending charge on a paid statement gives a credit, because the payment counts and the charge doesn't |
| Contract | Two nullable decimals on `AccountDetailDTO`, null when they don't apply | A nested object, or a list of pending totals | Null means "no line", so the web holds no rule of its own |
| Switch off | Both null and no second run | Always fill them | A card with the switch off can't have pending charges (F02 guard), and its header stays as it is |
| Where the text is | "Excluding pending <amount> <currency>" directly under the amount, above "from Pots", the status and the due date | After the status | The two amounts are read together |
| Allowed actions | "Refund credit to bank" keeps using today's "Total owed" | Use the excluding amount | Pending charges are real charges |
| P74 F05 | A refund may be applied to a pending 0% purchase. Without that purchase, the refund's money goes wherever the payment order puts the excess (until P74 F05 stage 2, which leaves out the amount applied to that purchase together with it, user decision 2026-12-16; the refund's other targets stay). Whichever of F03 and P74 F05 stage 1 merges second adds a test that the second run doesn't fail and that its total still matches | Order the two features | They share no code file until P74 F05 stage 2 (`AccountQueryService`) |
| Delivery | One PR | Backend and web apart | User decision, 2026-12-16 |

## 4. Component Overview

**Backend (2)**

| File Path | New/Modified | Purpose | Key Responsibilities |
|-----------|--------------|---------|---------------------|
| `Financial.CashFlow.Application/DTOs/AccountDetailDTO.cs` | Modified | Read model | The two amounts of §5 |
| `Financial.CashFlow.Application/Services/AccountQueryService.cs` | Modified | Calculation | Second run without pending charges; when each amount is null |

**Frontend (1)**

| File Path | New/Modified | Purpose | Key Responsibilities |
|-----------|--------------|---------|---------------------|
| `Financial.Web/src/components/AccountHeader.tsx` | Modified | Header | One line under each amount |

Not counted as code files: the OpenAPI snapshot, `src/api/generated/openapi.ts` and the `accountDetail` fixture in `src/test/account.ts`.

Docs: the "Track pending charges" entry in `context.md` gains the two amounts; the PRD's F03 boxes and the two cross-feature boxes still open are ticked in their own commit.

**UI states**

| State | Behaviour |
|---|---|
| Switch on | Both lines, also when they repeat the main amounts |
| Switch off, or not a card | No line; header as today |
| Paid or settled statement | No line under the statement; the one under "Total owed" stays |
| Below zero | "Excluding pending Credit 20.00 GBP", only under "Total owed" |
| Loading, refreshing | The header's existing busy state; the lines change with the main amounts, also after "Confirm" |
| Load error | The page's existing error |

No input, saving, validation or unsaved-changes state: the lines are read-only.

**Accessibility:** plain text in reading order after the amount it belongs to, the same style as the header's other secondary texts, with no meaning carried by colour. Checked at desktop, 375px and 400% zoom, in light and dark, with every other secondary text present at once.

## 5. API Contracts

`GET /api/v1/financial/accounts/{id}/{year}/{month}` gains two response fields, always present:

| Field | Type | Description |
|-------|------|-------------|
| `statementAmountExcludingPending` | `decimal?` | What would be left to pay on the viewed statement without the card's pending charges. At least 0.00. Null when the card doesn't track pending charges, the viewed statement is paid or settled, or the account has no statements |
| `totalOwedExcludingPending` | `decimal?` | "Total owed" without the card's pending charges; below zero is credit. Null when the card doesn't track pending charges or the account has no statements |

```json
{
  "id": "7b1e0000-0000-0000-0000-000000000001",
  "name": "Amex",
  "year": 2026,
  "month": 12,
  "totalOwed": 350.00,
  "statementAmountExcludingPending": 300.00,
  "totalOwedExcludingPending": 300.00
}
```

The example leaves out the unchanged fields. A viewed month with no statement gives 0.00, as the header shows today. No new errors.

## 6. Data Model

No change. Nothing is stored and the data version stays 5.

## 7. Testing Strategy

Follow the `testing-guide-Financial` skill. Expected amounts are literals, and dates come from a fixed `TimeProvider`.

| Test File | Type | Target |
|-----------|------|--------|
| `Tests/Financial.CashFlow.Application.Tests/Services/AccountQueryServiceTests.cs` | Unit | The two amounts in each situation |
| `Tests/Financial.Api.Tests/Acceptance/CardTotalsExcludingPendingAcceptanceTests.cs` (new) | Integration | Criteria through the host |
| `Tests/Financial.CashFlow.Application.Tests/Services/CardStatementServiceTests.cs` | Unit | Calendar amount with a pending charge |
| `OpenApiContractTests` | Contract | Wire format |
| `Financial.Web/src/components/__tests__/AccountHeader.test.tsx` | Unit | Text, position and when the lines show |
| `Financial.Web/src/pages/__tests__/AccountScreenPage.test.tsx` | Page | Amounts after "Confirm" |

| Criterion | Test |
|-----------|------|
| 01 | `APendingCharge_IsLeftOutOfBothAmounts`: 350.00 and 300.00, twice; header test for both texts under their amounts |
| 02 | `AnotherStatementsCharge_ChangesOnlyTotalOwed`: 850.00 and 800.00, December unchanged |
| 03 | `APendingChargeOnTheNextStatement_IsLeftOutThere`: December 300.00 and 300.00; January 50.00 and 0.00 |
| 04 | `ConfirmingTheCharge_BringsTheAmountsTogether`; page test: the line follows after "Confirm" |
| 05 | `NoPendingCharges_RepeatsTheMainAmounts`; header test shows both lines |
| 06 | `GetAccount_NotTrackingPendingCharges_HasNoExcludingAmounts`; header test shows no line |
| 07 | `GetAccount_PaidOrSettledStatement_HasNoStatementAmount` theory: marked paid, covered by payments, paid late, settled; total still filled |
| 08 | `GetAccount_CreditLargerThanTheConfirmedCharges_StopsTheStatementAtZeroAndLeavesTheTotalInCredit`: statement 0.00, total below zero; header test reads "Excluding pending Credit 20.00 GBP" |
| 09 | `GetAccount_PendingZeroPercentPurchase_IsLeftOutAsFarAsItCounts`: a small one leaves the statement amount alone and lowers the total; a large one, 100.00 standard plus 6,000.00 at 0% with a 2% minimum, gives 122.00 and 100.00, and 6,100.00 and 100.00 |
| 10 | `MarkingAChargePending_ChangesNoOtherRead`, on a card with and one without part payments: statements, breakdown, payments due and Accounts overview responses are identical before and after; `CardStatementServiceTests`: same amount due with and without the status |
| 11 | `GetAccount_CreditUsedByAPendingCharge_MovesToTheNextStatement`: December 0.00 and 0.00, January 170.00 and 120.00 |
| 12 | `GetAccount_PaymentCoveringTheConfirmedCharges_LeavesNothingToPayExcludingPending`: 50.00 and 0.00 |
| 13 | `PayingAStatementWithAPendingCharge_LeavesCreditExcludingPending`: 0.00 and -50.00 |
| Cross-feature: same as deleting | `ExcludingPending_OnACardWithCredit_EqualsTheFiguresAfterDeletingThePendingCharge` and `ExcludingPending_OnACardTrackingPartPayments_EqualsTheFiguresAfterDeletingThePendingCharges` (part payment and a 0% purchase). Reads the amounts, deletes the pending charges through the API, and compares with `outstandingTotal` and `totalOwed` |
| Cross-feature: header matches | `WithPendingCharges_TheHeaderMatchesTheStatementsTabAndTheAccountsOverview`: unpaid statement figure equals its `outstandingTotal` in the list, "Total owed" equals the card's in the Accounts overview, which is its accumulated outstanding |

Definition of Done items (Release build, lint, web build, coverage gates, UI review checklist for the header) apply as in `docs/rules/implementation.md`.
