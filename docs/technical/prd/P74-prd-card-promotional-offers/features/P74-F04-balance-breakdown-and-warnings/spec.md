# Spec: Balance Breakdown and Warnings

**Complexity:** medium

## 1. Technical Overview

**What:** A tracked card's screen gets a "What you owe today" panel: the amount to pay by the next due date, the lines
that make up the total owed (closed statements, 0% offers, new purchases and, when they exist, card credit and earlier
statements paid short) and message bars for what needs attention. The payment-due banner uses the same figures for
tracked cards. Everything is worked out live from F03's payment order by two new domain rules, `CardBreakdown` and
`CardWarnings`; nothing is stored.

**Why:** F03 gives each statement and offer its figures, but they are spread over the statements tab and the payment
toast, and no place says what must be paid now. The banner still reads the pre-F03 ledger, which leaves 0% offers out:
from the code, a month with only offers and a £5.00 minimum never reaches it.

**Scope:**
- Included: everything in §4, in four PRs.
- Excluded: refund applications (F05); untracked cards' figures, rows and statement flow; the calendar sync, which
  already follows F03's due date; the Record payment form's before-closing hint; the "Unmark the statement to change it"
  texts on tracked cards (F03 follow-up); any change to the data file (§6).

**PRD traceability:** Consumes (F01 due dates, F03 payment order and figures) → §3 "Standard still owed" to "Warnings";
Capabilities → §3 and §5; Experience → §3 web rows and §4 stages 2 to 4; Section 9 `P74-F04-balance-breakdown-01` to
`-15` and the two open cross-feature criteria that name F04 → §7.

**Decisions taken with the user (2026-12-15, PRD review #1669):** the lines use the standard balance still owed, and
"To pay by" stays outside the sum; card credit and earlier statements paid short get their own line only when there is an
amount; two overdue texts and one overdue message per card; the banner uses F03's figures, shows amounts and includes
overdue statements; the 30-day offer warning stays on the card screen; the panel always shows today's figures; the
server works out the lines and the warnings.

**Assumptions to check with the user:**
1. Four stages instead of the three agreed. The panel with its links would need 9 code files, over the limit of 8, so the
   links and the highlighted row are their own PR.
2. The panel is always open. It can't be collapsed, and the table below keeps a minimum height, so on a short window the
   account screen scrolls instead of squeezing the table.
3. Credit that a statement paid before tracking started had left over is first used by the later statements of that time
   that were paid short, as the ledger already did. Before stage 1 the payment order handed all of it to the tracked
   statements (§3 "Pre-tracking credit").
4. Stage 1 has 10 code files instead of 8 (three are small DTOs).
5. The banner closes itself 10 seconds after it was last in use, overdue rows included (§3 "Banner closing"; decided by
   the user after stage 4. Before, it always closed after 10 seconds).

## 2. Architecture Impact

Additive, inside the CashFlow bounded context. Domain owns the arithmetic and the warning rules; Application maps them to
DTOs; the API adds one read endpoint; the web formats texts and dates. No new project or dependency. Domain learns
nothing of storage: the service reads through the existing `ICashFlowRepository`, declared by Application.

```mermaid
graph TD
    O["CardPaymentOrder (F03)"] --> B["CardBreakdown: lines, amount to pay"]
    O --> W["CardWarnings: due soon, minimum, offers, overdue"]
    B --> S["CardBreakdownService"]
    W --> S
    S --> E["GET /accounts/{id}/breakdown"]
    E --> P["CardBreakdownPanel + CardWarningBars"]
    P --> L["Statements tab row / charge row"]
    O --> D["PaymentsDueService"]
    W --> D
    D --> N["PaymentDueBanner"]
```

Stages run in order 1 → 4. After stage 1 the endpoint exists and is verified through the API; after stage 2 the panel is
complete except for its links; stages 3 and 4 don't depend on each other. `main` can be deployed after any stage.

## 3. Technical Decisions

| Decision | Choice | Alternative | Why |
|---|---|---|---|
| Standard still owed | `CardStatementFigures` gains `StandardOwed` (decimal): what is left today of the statement's charges without an offer, purchases dated ahead included because the card's balance counts them; 0.00 on a pre-tracking statement. `CardPaymentPicture` gains `EarlierStatementsOwed` (decimal) | Work it out again in the breakdown | Only the walk knows how money was applied. `StandardBalance` on a closed statement is the figure at closing and doesn't go down |
| Pre-tracking credit | Walking the pre-tracking statements in month order, credit left by one is first used by later ones paid less than their counted charges. Only what is left becomes the walk's credit, on the same dates as today. Credit left at closing by an earlier statement that was never marked paid covers those short statements first too. A credit refund on a pre-tracking statement takes the walk's credit, then the credit of pre-tracking statements up to its own month. What no credit covers is `EarlierStatementsOwed` | Show two lines that cancel out | Matches `CardStatementLedger`'s running credit. Without it, £20.00 already used before tracking would pay a tracked statement again. Reproduced in stage 1: a statement paid £20.00 over, then one paid £20.00 short, took £20.00 off the first tracked statement again |
| Breakdown | New `Domain/Rules/CardBreakdown.cs`: `CardBreakdown.For(picture, cardTotalOwed, today)` → to pay, lines, total owed, `AddsUp` | Compute in the service or in the web | Business rule, testable without I/O |
| Lines | In this order: `Statement` (each closed statement not pre-tracking with `StandardOwed` ≠ 0.00, oldest first), `Offer` (each with money owed, soonest end date first, then purchase date, then id), `NewPurchases` (sum of `StandardOwed` on open statements, ≠ 0.00, may be negative after a refund), `EarlierStatements` (≠ 0.00), `Credit` (negative, when credit > 0.00) | One line per open statement | PRD Capabilities |
| Adds up | `AddsUp` = the sum of the lines equals `CardChargeFilter.TotalOwed(card, records)`, the figure in the card's header. Each line is worked out on its own. When false, the service logs a warning with the card id only (no amounts) | Use the picture's own total | Comparing the walk with the balance, an independent figure, is what makes the check useful |
| To pay | The oldest closed statement, not pre-tracking, with `RemainingRequired` > 0.00 and status `Unpaid` (due date today or later, or none): month, due date, amount, minimum. Null when there is none | `CardPaymentPicture.NextToPay` | `NextToPay` may return an overdue statement or one not closed yet; the overdue message covers the first and the second asks for nothing yet |
| Warnings | New `Domain/Rules/CardWarnings.cs`: `CardWarnings.For(picture, totalOwed, today)` → ordered list of `CardWarning`. Order: `Overdue`, `MinimumAtRisk`, `EndedUnpaid`, then `DueSoon`, `EndingSoon`; inside a kind, by date | Derive them in the web | One rule for the card screen and the banner; PRD order |
| Open offer | For the warnings, an offer with money owed whose end date is today or later | Any offer with money owed | An offer that has ended has nothing left to keep |
| Due soon and minimum at risk | Per `Unpaid` statement with a due date. `MinimumAtRisk` when due in 0–3 days, the card has an open offer and the minimum isn't covered: amount = the smaller of minimum − amount paid and remaining required. Otherwise `DueSoon` when due in 0–7 days: amount = remaining required | Both messages at once | PRD: the error replaces the warning |
| Overdue | At most one, when any statement is `Overdue`: oldest overdue due date; amount = the sum of their remaining required, capped at the total owed; `MinimumMissed` when any of them has amount paid < minimum; `HasOpenOffer`. No warning when the card owes nothing, because the capped amount is 0.00 | One per statement | User decision. Remaining required already counts each pound once across statements (F03 walk rule 7) |
| Offer warnings | `EndingSoon` and `EndedUnpaid` from F03's offer status, one per offer: description, end date, amount owed | Recompute the 30 days | `CardPaymentOrder.EndingSoonDays` already owns it |
| Service | New `ICardBreakdownService` / `CardBreakdownService` in Application, with the usual span and entry/success logging | Grow `AccountQueryService` | That class already has over 700 lines and its own responsibility |
| Contract | `CardBreakdownDTO` (with the `CardBreakdownToPayDTO` of its `toPay` in the same file), `CardBreakdownLineDTO`, `CardWarningDTO` (§5). Kinds as strings, amounts and dates raw | Texts from the server | As F03's payment result: the web formats currency and dates |
| Panel data | New hook `useCardBreakdown(cardId \| null)` on `useAsyncResource` with `keepDataWhileLoading`; called with null on untracked cards. `notifySaved` in `AccountScreenPage` refreshes it with the rest of the screen | Put the lines in `AccountDetailDTO` | That response depends on the month; the panel doesn't. Every save on the screen already goes through `notifySaved` |
| Panel | New `CardBreakdownPanel.tsx`: a `section` labelled by its `h2` "What you owe today", directly after the header and before the action bar, styled with `makeStyles`. "To pay by 30 Dec: £113.24 (minimum £5.00)" first, the lines as a list (text left, amount right), then the total as a group named "Total owed". Not a `CalculationCard`: its rows take a plain label, and these have details and, from stage 3, links. Its position in the DOM is its visual position | Between the action bar and the tabs | Forms open under the action bar; a panel there would move each time |
| Panel texts | Statement: "December statement" + "due 30 Dec" (nothing when no due date); no due date in the headline → "To pay on the December statement: £X". The minimum in brackets is left out when it is 0.00. Offer: description, "0% until 5 Feb 2027", "56 days left" ("1 day left", "ends today", "ended 3 days ago"), and the purchase date. "Not yet on a statement", "Earlier statements", "Card credit". The year is shown on a statement, and on a due date here and in the warnings, when it isn't the current one; offer dates always show it. Below 600 px the details go under the text and the amount on its own line | Codes or tables | PRD Experience |
| Panel states | Loading: skeleton with an accessible name. Error: `ErrorState` with retry inside the panel, the rest of the screen usable; a failed refresh keeps the last figures with a "may be out of date" message bar, like the statements tab; the bar stays, with its button disabled and reading "Trying again…", until the new figures arrive. Nothing owed (nothing to pay, and no lines or only `Credit`): "Nothing owed on this card." then the credit line, without a total. A negative total reads "Credit £10.00", as in the header. Doesn't add up: "These figures don't add up — please report this" in place of the total, lines kept | Hide the panel on error | CLAUDE.md UI invariant 5 |
| Warning bars | New `CardWarningBars.tsx`, above the panel in the same section: Fluent `MessageBar`, `error` for `Overdue`, `MinimumAtRisk`, `EndedUnpaid`, `warning` for the others, with the built-in icon and `role="status"` on the group, which stays on the page when empty so a later message is announced | `role="alert"` on each | They are there on load and change after a save; an alert each time would interrupt the toast |
| Table height | On tracked cards the table itself keeps a minimum height of 240 px, so neither the panel nor a form open above it on the Statements tab can squeeze it. Below 600 px the page already scrolls; above it nothing did (the app shell clips what doesn't fit), so `.account-screen` scrolls on its own when its content is taller than the window, on every account. It is the positioned parent of the hidden texts inside it, which otherwise stretch the page below the window. The Statements tab brings the viewed month's row into view by scrolling only the table, so opening it doesn't move the header and the messages out of view. Below 600 px the table doesn't scroll on its own, so opening the tab leaves the page at the top and the viewed month's row isn't brought into view, on any card (this replaces P60-F08's "scrolled into view" there) | Collapsible panel | Simple; the panel is what the user opens the screen for |
| Links | Statement line → existing `statementPath`. Offer line → new `chargePath(accountId, month, chargeId)` = `/cashflow/accounts/{id}?month=YYYY-MM&charge={id}` with the charge's statement month. New purchases → `transactionsPath(accountId, year, month)`, the transactions of the first statement not closed. The account is the one the panel shows, which stays on screen while another loads or after its load fails. All through `guardChange`. Fluent links with a real address, so a Ctrl, Shift or middle click still opens a new tab; accessible names start with the visible text and end with where they go: "December statement, show it in the Statements tab", "Robert Dyas, show the 4 Oct 2026 charge in the October 2026 transactions". A link to the address already open works again without a new history entry | Buttons; React Router's `Link`, which has no Fluent look | PRD; the URL parameters already exist for tab and month |
| Highlighted charge | `useAccountScreen` reads `charge`; changing month or tab removes it. The grid marks that row with `aria-current="true"` and the viewed-row background, and scrolls to it once, also when Back or Forward changes the charge. The viewed-row rule, shared with the Statements tab, also gives the row a bar on its left, so the mark doesn't rely on colour alone. The grid's key changes with each link followed, so an old filter can't hide the row, even when the link is followed again; a filter set after that stays when the month changes, as before. A charge no longer in that month: no highlight, no error | Open the edit form | The user asked to see it, not to change it |
| Focus after a link | Focus moves to the heading of the section opened (Statements or Transactions), also when the URL is already the current one, and the row scrolls into view. Below 600 px the page itself scrolls to the row, including for the existing links from a transaction to its statement; the table-only scroll of stage 2 does nothing there. From 600 px up the table scrolls and the screen moves only when the row would still be out of the window. A link counts as followed when the panel opens it or when a transaction opens its statement, also from the All transactions tab; picking the tab, Back, Forward, a reload or a new tab don't move focus. On a tracked card the row waits for the panel to load or fail, because the panel's final height moves the table; focus doesn't wait, and untracked cards have nothing to wait for. It scrolls once per link, not again on a later refresh or retry of the panel, and not at all if the user scrolled meanwhile (wheel, touch, a scrollbar, or scroll keys outside an editable control: typing in a field or picking from a list doesn't count). Nor does it scroll while the focus is in an editable control, because at 375 px the field being typed in could leave the screen; the row stays marked. If the panel never answers, the row stays marked but isn't scrolled to. A linked charge also scrolls into view in a new tab, after a reload or on Back, because its address names it | Focus the row | Rows aren't focusable; headings already take focus after saves |
| Banner rows | `PaymentsDueService` for a tracked card: (1) overdue row from the `Overdue` warning; (2) each unpaid statement due in 0–5 days, with its remaining required amount. It is normally the to-pay statement; a typed due date can make a later one fall due sooner; (3) one row per offer with money owed that ends in 0–5 days or has ended. All three come from `CardWarnings`. `OffersEndingSoon` (offers ending in 0–30 days) goes on the first row 2, or on row 1 when there is no row 2. Untracked cards and recurring bills keep their code path | Keep the ledger filter | PRD. The 5 days stay `NotificationWindowDays` |
| Banner contract | `PaymentDueDTO` gains `Amount` (decimal?), `Currency` (string?), `OfferDescription` (string?) and `OffersEndingSoon` (int); `Type` gains `CreditCardOffer`. `DaysRemaining` is negative when overdue or ended | A second endpoint | One list, one order: by due date, so overdue rows come first |
| Banner texts | Title "Payments due" (user decision after stage 4; "Upcoming payments", P42's title, didn't fit overdue rows). Badge "Overdue since 30 Nov" / "0% offer ended 5 Feb", danger colour with the urgent icon; "0% offer ends 5 Feb" with the existing colour by days. Offer rows add the description. Amount after the name, right after the date. "2 offers end within 30 days" as text on the row | Colour only | WCAG 1.4.1 |
| Banner size | Below 600 px the banner uses the full width of the window; from 600 px up, half of it. On every size it takes at most half the window's height, and its rows scroll under the title and the close button, which stay in view. The list of rows is a region named by the title and takes keyboard focus, so it can be scrolled without a mouse | Half the width with no height limit, as before | User decision in stage 4. On a 375 × 812 phone the longer rows made a banner of ten rows 929 px high, with the close button and the overdue row off the screen |
| Banner closing | It stays open while the pointer is over it, while the keyboard focus is inside it, also when the user switches to another window, and while its list scrolls, by touch too. When that stops, the 10 seconds start again. A focus left behind by a click or a tap doesn't keep it open, or it would never close, unless a key is then pressed inside it. Nor does a mouse already at rest where the banner appears, until it moves: the browser reports it as entering when the page redraws under it | Always 10 seconds, as before | User decision after stage 4. The list can need scrolling, so a fixed time could close it while it is being read |
| Failure isolation | One card's failure in the banner drops the cards block and logs it, as today; the breakdown endpoint returns the usual error | Per-card try/catch | Existing behaviour |
| Criteria ids | `P74-F04-balance-breakdown-NN` (01–15), added to the PRD in their own commit with this spec | Literal kebab of the name | As F03's |

## 4. Component Overview

**Stage 1 — Breakdown API** (branch `feat/p74-f04-breakdown-api`)

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.CashFlow.Domain/Rules/CardPaymentOrder.cs` | Modified | Figures the lines need | `StandardOwed`, `EarlierStatementsOwed`, pre-tracking credit used in month order |
| `Financial.CashFlow.Domain/Rules/CardBreakdown.cs` | New | Lines | To pay, lines, adds-up check |
| `Financial.CashFlow.Domain/Rules/CardWarnings.cs` | New | Warnings | Kinds, thresholds, order, overdue total |
| `Financial.CashFlow.Application/DTOs/CardBreakdownDTO.cs`, `CardBreakdownLineDTO.cs`, `CardWarningDTO.cs` | New | Contract | §5 |
| `Financial.CashFlow.Application/Interfaces/ICardBreakdownService.cs` | New | Service contract | `GetBreakdown(accountId)` |
| `Financial.CashFlow.Application/Services/CardBreakdownService.cs` | New | Use case | Read records, refuse untracked accounts, map, log a mismatch |
| `Financial.CashFlow.Application/DependencyInjection/CashFlowApplicationServiceCollectionExtensions.cs` | Modified | DI | Register the service |
| `Financial.Api/Controllers/AccountsController.cs` | Modified | Endpoint | `GET {id}/breakdown` |

Tests: `CardPaymentOrderTests`, `CardBreakdownTests` (new), `CardWarningsTests` (new), `CardBreakdownServiceTests` (new),
`CardBreakdownAcceptanceTests` (new), plus the generated snapshot and `openapi.ts`. Ten code files, two over
the limit, because each of the three small DTOs has its own file, as everywhere in the project; needs the user's
approval.

**Stage 2 — Panel and messages** (branch `feat/p74-f04-breakdown-panel`)

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.Web/src/api/types.ts` | Modified | Types | Aliases for the three DTOs |
| `Financial.Web/src/api/financialApiClient.ts` | Modified | Client | `getCardBreakdown(id)` |
| `Financial.Web/src/hooks/useCardBreakdown.ts` | New | Data | Load, refresh, stale and error states |
| `Financial.Web/src/components/CardBreakdownPanel.tsx` | New | Panel | Headline, lines, total, states, narrow layout |
| `Financial.Web/src/components/CardWarningBars.tsx` | New | Messages | Text and severity per kind |
| `Financial.Web/src/pages/AccountScreenPage.tsx` | Modified | Placement | Show on tracked cards, refresh after saves |
| `Financial.Web/src/pages/AccountScreenPage.css` | Modified | Layout | Minimum height of the table on tracked cards; the screen scrolls when it doesn't fit |
| `Financial.Web/src/components/CardStatementsTab.tsx` | Modified | Scrolling | Bring the viewed month's row into view inside the table only |

Tests: `financialApiClient.test.ts`, `useCardBreakdown.test.ts` (new), `CardBreakdownPanel.test.tsx` (new),
`CardWarningBars.test.tsx` (new), `AccountScreenPage.test.tsx`, `CardStatementsTab.test.tsx`. Eight code files; the
eighth, `CardStatementsTab.tsx`, was added with the user's yes.

**Stage 3 — Links** (branch `feat/p74-f04-breakdown-links`)

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.Web/src/components/accountActions.ts` | Modified | Paths | `transactionsPath`, `chargePath` |
| `Financial.Web/src/hooks/useAccountScreen.ts` | Modified | URL state | Read and clear `charge`; tell when a link was followed |
| `Financial.Web/src/components/CardBreakdownPanel.tsx` | Modified | Links | Links with accessible names |
| `Financial.Web/src/components/AccountTransactionsGrid.tsx` | Modified | Highlight | Mark and scroll to the charge |
| `Financial.Web/src/components/CardStatementsTab.tsx` | Modified | Focus | Focus and scroll when a link opens it |
| `Financial.Web/src/pages/AccountScreenPage.tsx` | Modified | Wiring | Unsaved-changes guard, focus |
| `Financial.Web/src/pages/AccountScreenPage.css` | Modified | Style | One viewed-row rule for both tables |

Tests: the tests of each file above. Seven code files.

**Stage 4 — Payment-due banner** (branch `feat/p74-f04-payment-due-banner`)

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.CashFlow.Application/DTOs/PaymentDueDTO.cs` | Modified | Contract | Amount, currency, offer description, offers ending soon |
| `Financial.CashFlow.Application/Services/PaymentsDueService.cs` | Modified | Rows | Tracked cards from the payment order and the warnings |
| `Financial.Api/Controllers/PaymentsDueController.cs` | Modified | API text | Summary says what the list now includes |
| `Financial.Web/src/components/PaymentDueBanner.tsx` | Modified | Banner | Overdue and offer rows, amounts, offers text |

Tests: `PaymentsDueServiceTests`, `PaymentsDueEndpointsTests`, `PaymentDueBanner.test.tsx`, `usePaymentsDue.test.ts`
(fixtures), the generated files, and the PRD boxes in their own commit. Four code files.

## 5. API Contracts

**Endpoint: Card breakdown**
- **Method:** GET
- **Path:** `/api/v1/financial/accounts/{id}/breakdown`
- **Authentication:** none, as the rest of the API

**Response (200) — `CardBreakdownDTO`:**

| Field | Type | Description |
|---|---|---|
| `currency` | string | The card's currency |
| `totalOwed` | decimal | The header's total owed; negative when in credit |
| `addsUp` | bool | The lines add up to `totalOwed` |
| `toPay` | object? | `year`, `month`, `dueDate` (date?), `amount`, `minimumPayment`; null when nothing is asked for |
| `lines` | `CardBreakdownLineDTO[]` | In display order |
| `warnings` | `CardWarningDTO[]` | In display order |

`CardBreakdownLineDTO`: `kind` (`Statement`, `Offer`, `NewPurchases`, `EarlierStatements`, `Credit`), `amount`, `year?`,
`month?` (the statement; for an offer its purchase statement; for new purchases the first statement not closed),
`dueDate?`, `expenseId?`, `description?`, `purchaseDate?`, `offerEndDate?`, `daysLeft?` (negative after the end date).

`CardWarningDTO`: `kind` (`Overdue`, `MinimumAtRisk`, `EndedUnpaid`, `DueSoon`, `EndingSoon`), `date` (due or end date),
`amount`, `year?`, `month?` (the statement), `description?` (the offer), `minimumMissed` (bool), `hasOpenOffer` (bool). The two flags are only
meant for `Overdue`; `minimumMissed` is false on the other kinds.

**Response Example (11 December 2026):**
```json
{
  "currency": "GBP",
  "totalOwed": 211.18,
  "addsUp": true,
  "toPay": { "year": 2026, "month": 12, "dueDate": "2026-12-30", "amount": 113.24, "minimumPayment": 5.00 },
  "lines": [
    { "kind": "Statement", "amount": 113.24, "year": 2026, "month": 12, "dueDate": "2026-12-30" },
    {
      "kind": "Offer", "amount": 97.94, "year": 2026, "month": 10,
      "expenseId": "550e8400-e29b-41d4-a716-446655440000", "description": "Robert Dyas",
      "purchaseDate": "2026-10-04", "offerEndDate": "2027-02-05", "daysLeft": 56
    }
  ],
  "warnings": []
}
```

Fields with no value are returned as null; the example leaves them out.

**Error Codes:**

| HTTP Status | When | Message |
|---|---|---|
| 400 | The account isn't a card, or the card doesn't track part payments | "Only a card that tracks part payments has a breakdown." |
| 404 | No such account | The existing not-found message |

**Endpoint: Payments due** — `GET /api/v1/financial/payments-due`, response items extended (stage 4):

```json
[
  { "type": "CreditCard", "name": "PayPal Credit", "dueDate": "2026-11-30", "daysRemaining": -11,
    "amount": 5.00, "currency": "GBP", "offerDescription": null, "offersEndingSoon": 1 },
  { "type": "CreditCardOffer", "name": "PayPal Credit", "dueDate": "2026-12-14", "daysRemaining": 3,
    "amount": 97.94, "currency": "GBP", "offerDescription": "Robert Dyas", "offersEndingSoon": 0 },
  { "type": "Mensais", "name": "Council tax", "dueDate": "2026-12-15", "daysRemaining": 4,
    "amount": null, "currency": null, "offerDescription": null, "offersEndingSoon": 0 }
]
```

**Warning texts (web):**

| Kind | Text |
|---|---|
| `Overdue`, minimum missed, open offer | "Minimum not paid by 30 Nov: the provider can cancel your 0% offers and charge a late fee. Pay £5.00 now." |
| `Overdue`, minimum missed, no open offer | "Minimum not paid by 30 Nov: the provider can charge a late fee. Pay £5.00 now." |
| `Overdue`, minimum paid | "£108.24 wasn't paid by 30 Dec, so interest may be charged on it. Pay £108.24 now." |
| `MinimumAtRisk` | "Pay at least £5.00 by 30 Dec to keep your 0% offers." |
| `EndedUnpaid` | "Ended unpaid: the 0% offer on Robert Dyas ended on 5 Feb 2027 with £97.94 owed. Interest may now be charged." |
| `DueSoon` | "£113.24 is due by 30 Dec for the December statement." |
| `EndingSoon` | "Ending soon: the 0% offer on Robert Dyas ends on 5 Feb 2027 with £97.94 owed." |

## 6. Data Model

No change. Nothing is stored, and the data file keeps its version.

## 7. Testing Strategy

Tests follow the `testing-guide-Financial` skill. Dates come from a fixed `TimeProvider` or an explicit `today`.

| Test | Criterion | What | Asserts |
|---|---|---|---|
| `CardBreakdownTests.Lines_AddUpToTheBalance_*` | 01 | One test each: standard and offers; minimum only; credit; refund making new purchases negative; earlier statement paid short | Sum = `CardChargeFilter.TotalOwed`, `AddsUp` true |
| `CardBreakdownTests.AddsUp_IsFalse_WhenTheBalanceDiffers` | 01 | A total that doesn't match | False, lines unchanged |
| `CardPaymentOrderTests.PreTrackingCredit_IsUsedByLaterShortStatementsFirst` | 01 | June paid £20.00 over, July paid £20.00 short | Credit 0.00, `EarlierStatementsOwed` 0.00, tracked statements untouched |
| `CardPaymentOrderTests.CreditOfAStatementNeverMarkedPaid_IsUsedByLaterShortPreTrackingStatementsFirst` | 01 | June refund of £30.00 never marked paid, July paid £30.00 short | Tracked statement untouched, nothing owed on earlier statements |
| `CardPaymentOrderTests.EarlierStatementsOwed_*` | 01 | Paid short with no credit; ignored credit refund | The short amount |
| `CardBreakdownAcceptanceTests.DecemberStatement_OnThe11th` | 02 | PayPal's 5 December example through the API | §5 response |
| `CardBreakdownTests.ToPay_*` | 02 | Overdue plus a later unpaid statement; open statement only; no due date; nothing due | The right statement or null |
| `AccountScreenPage.test.tsx` "keeps the breakdown when the month changes" | 03 | Change month | Same figures, no new breakdown request |
| `CardWarningsTests.EndingSoon_*` | 04 | 30 and 31 days | Warning, none |
| `CardWarningsTests.EndedUnpaid_*` | 05 | End date yesterday and today; paid off | Error, none, none |
| `CardWarningsTests.DueSoon_*` | 06 | 7 and 8 days; paid | Warning, none, none |
| `AccountScreenPage.test.tsx` "updates the warnings after a payment" | 06 | Record a payment | Breakdown reloaded, warning gone |
| `CardWarningsTests.MinimumAtRisk_*` | 07 | 3 and 4 days; minimum covered; no open offer; part of the minimum paid | Replaces `DueSoon`; `DueSoon` otherwise; amount missing |
| `CardWarningsTests.Overdue_MinimumMissed_*` | 08 | With and without an open offer | First in the list, flags |
| `CardWarningsTests.Overdue_MinimumPaid` | 09 | £5.00 of £113.24 paid | £108.24, `MinimumMissed` false |
| `CardWarningsTests.Overdue_SeveralStatements_*`, `Overdue_NeverAsksForMoreThanTheCardOwes` | 10 | Two overdue; total above what is owed; nothing owed | One warning, oldest date, capped total; none |
| `CardWarningBars.test.tsx` | 04, 05, 07–10 | Each kind | Text of §5, intent, icon |
| `PaymentsDueServiceTests.TrackedCard_DueIn5Days_*`, `TrackedCard_DueIn6Days_ShowsNoRow` | 11 | Standard; minimum only; paid; 6 days | Row with amount; row £5.00; none; none |
| `PaymentsDueServiceTests.TrackedCard_LaterStatementDueSooner_HasItsRow`, `TrackedCard_MinimumAtRisk_StillShowsTheWholeRequiredAmount` | 11 | Typed due date after the next statement's; minimum not covered 3 days before | Row of the later statement; the whole required amount |
| `PaymentsDueServiceTests.TrackedCard_Overdue_*` | 12 | Two overdue statements; overdue on a card that owes nothing | One row, negative days, total; none |
| `PaymentsDueServiceTests.TrackedCard_OverdueAndDueSoon_*`, `TrackedCard_OnlyOverdue_*` | 13 | Offers ending within 30 days, with and without a statement due soon | Counted on the statement due soon; else on the overdue row |
| `PaymentsDueServiceTests.TrackedCard_Offers_*` | 13 | Ends in 5 and 6 days, ended unpaid, paid off | Own row; only counted; own row; none |
| `PaymentsDueServiceTests.UntrackedCardsAndBills_KeepTheirRows` | 14 | Existing cases | Same rows, null amount |
| `CardBreakdownServiceTests` and endpoint test | 14 | Untracked card, bank, unknown id | 400, 400, 404 |
| `AccountScreenPage.test.tsx` "shows no panel on an untracked card" | 14 | Untracked card | No panel, no request |
| `CardBreakdownPanel.test.tsx`, `AccountTransactionsGrid.test.tsx`, `CardStatementsTab.test.tsx`, `useAccountScreen.test.tsx`, `accountActions.test.ts`, `AccountScreenPage.test.tsx` "links" | 15 | Links, names, highlight, focus, missing charge, unsaved changes, address already open, filter hiding the row | Right path and row |
| `CardBreakdownPanel.test.tsx` states | — | Loading, error and retry, stale, nothing owed, credit, doesn't add up | Texts of §3 |
| `usePaymentsDueActivity.test.tsx` | — | Pointer moving over the banner; finger held on it; mouse at rest under it; keyboard focus inside it; focus left by a click, with and without a key pressed after it; another window opened; scrolling | Stays open, then closes 10 seconds after it stops; a mouse at rest or a focus left by a click alone doesn't keep it open |
| `useAccountScreen.test.tsx` "leaves the screen alone while the focus is in an editable control" | 15 | Focus in an input; on the heading a link opened | Doesn't scroll; scrolls |
| `PaymentDueBanner.test.tsx` | 11–14 | Overdue, offer, amount, offers text, scrollable list | Texts of §3; the list takes focus after the close button |

**Cross-feature criteria:** "The F01 due days give each statement's due date in F03, and a typed due date replaces it there
and in F04" → `CardBreakdownAcceptanceTests.TypedDueDate_MovesTheBreakdown`. "The F03 statement and offer figures are the
ones shown in the F04 panel and the payment-due banner" → `PaymentsDueEndpointsTests.TrackedCard_MatchesStatementsAndBreakdown`
(stage 4). Both boxes are ticked in stage 4's last commit with the F04 boxes.

**Checked in the browser** on a copy of `data/dev/data-cashflow.json`, with `ui-reviewer` and every item of
`docs/ui/review-checklist.md`: 375 px, 400 % zoom, keyboard, dark theme, a short window, and the panel with five or more
lines (criterion 15).
