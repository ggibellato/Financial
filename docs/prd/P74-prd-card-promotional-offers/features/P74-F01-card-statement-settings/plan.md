# Implementation Plan: Card Statement Settings

**Prerequisites:**
- P74 PRD update (#1624) and this spec merged.
- Four PRs, each on its own branch off `origin/main`; each stage starts after the previous one merges.
- Contract regeneration as in CLAUDE.md (`UPDATE_OPENAPI_SNAPSHOT`, then `npm run generate-api-types`) for stages 2 and 3.
- Local checks on `data/dev/data-cashflow.json` only, never the live data file.

### Stage 1: Domain (PR 1)

**1. Statement schedule** - Add the value object that holds the closing day and due days, with their validation and
the statement-month, closing-date, calculated-due-date and due-window rules (spec §3).

**2. Card account** - Let a credit card hold a statement schedule, refuse it on other templates, and drop it when the
template changes away from a card.

**3. Persistence** - Read and write the schedule as an optional part of the account in the CashFlow data file, left
out when not set, with the data version unchanged.

**4. Charge statement** - Make new card charges default to the statement given by the card's closing day, and make a
date edit follow it, without moving charges whose date did not change.

### Stage 2: Settings API and account form (PR 2)

**5. Account contract** - Add both settings to the account create, update and read DTOs, validate them in the account
admin service before anything is saved, and map them back; regenerate the contract snapshot and the web types.

**6. Account form** - Add the "Statement" section to the account form for credit cards, with the closing day, the due
days shown once a closing day is entered, inline validation and dirty tracking.

**7. Account requests** - Send both settings from the create mapping, the form's save and the deactivate request, so
no path drops them.

### Stage 3: Due dates (PR 3)

**8. Due-date rules** - Resolve each statement's due date from a typed date or the schedule, work out the card's due
date with its statement month, apply the due-date window, and change typing and the first open statement month as in
spec §3.

**9. Due-date editing** - Check a typed due date against the card's window in the statement due-date service.

**10. Statement rows and card due date** - Return each statement's resolved due date, its source and its window, and
fill the account's due date from the new card due date; regenerate the contract snapshot and the web types.

**11. Banner and calendar** - Make the payment-due banner and calendar sync read the amount due from the card due
date's own statement month. Default a pot withdrawal paid by card to the statement given by the card's closing day
when no month is requested (spec §3).

### Stage 4: Web statements and expense form (PR 4)

**12. Statements tab** - Show whether each due date is calculated or from the statement, and limit the due-date
editor to the statement's window with the matching hint and message.

**13. Expense form default** - Default a card charge's statement from the locked card's closing day (the expense form
has no card picker; user decision 2026-12-13), following the date until the statement is picked by hand.

**13a. Pot withdrawal default** - Start a card-paid pot withdrawal's statement options, and so its default, at the
statement the date falls on by the picked card's closing day, as stage 3 does on the server (spec §3).

**14. PRD boxes** - Tick the PRD's F01 boxes in their own commit.
