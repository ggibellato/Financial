# Implementation Plan: Part Payments and Minimum Payment

**Prerequisites:**
- P74 F01 (#1626-#1630), F02 (#1633-#1635), the F03 PRD review (#1647) and this spec merged.
- Six PRs, each on its own branch off `origin/main`; each stage starts after the previous one merges.
- Contract regeneration as in CLAUDE.md (`UPDATE_OPENAPI_SNAPSHOT`, then `npm run generate-api-types`) for stages 2, 3,
  5 and 6.
- Local checks on `data/dev/data-cashflow.json` only, never the live data file; the stage 1 check for unlinked
  bank-to-card transfers runs on a copy.
- Deploy F03 only after stage 6 merges (spec §2).
- Strict no-comments policy in all code.

### Stage 1: Domain and data file (PR 1)

**1. Minimum payment rule** - Add the value object for a card's minimum payment percentage and lowest amount, with its
validation and the estimate of a statement's minimum (spec §3).

**2. Rule and typed minimum** - Let a tracked card hold the rule, cleared with tracking and on template change, and let
a statement hold a minimum typed from the provider's statement.

**3. Card payment** - Add the bank-to-card payment transfer that isn't tied to a statement, with its create and update
rules.

**4. Payment order** - Add the calculator that walks a tracked card's payments, closings, charges and offers in the
order spec §3 gives, producing each statement's and offer's figures and status, each payment's allocation and the total
owed.

**5. Tracked due date** - Make a tracked card's due date follow the oldest closed statement still short.

**6. Persistence** - Read and write the rule and the typed minimum as optional fields, version unchanged; check a copy
of the live file for unlinked bank-to-card transfers.

### Stage 2: API figures (PR 2)

**7. Account contract** - Add the minimum payment rule to the account DTOs, plus whether the card has recorded payments
and what its offers owe; build the rule before saving and refuse turning tracking off while recorded payments exist.

**8. Statement figures** - Map the calculator's figures and statuses into the statements read model for tracked cards,
with the open statement's dashes; regenerate the contract.

### Stage 3: API payments (PR 3)

**9. Payment endpoints** - Record, edit and delete card payments through the transfer service and controller, returning
each payment's allocation; regenerate the contract.

**10. Offer floor** - Refuse lowering a 0% charge's amount below what payments have paid towards its offer.

**11. No Pay on tracked cards** - Refuse marking a tracked card's statement paid, keep unmarking pre-tracking statements,
and leave tracked cards out of the payable statements list.

**12. Grid rows** - Show recorded payments in the transaction grids as their own editable row kind.

### Stage 4: Web figures (PR 4)

**13. Account form** - Add the minimum payment line under the offer rule with its defaults, validation, dirty tracking
and requests, and return the tracking switch to on when the card has recorded payments.

**14. Tracked statements table** - Show a tracked card's statements with the ten columns, badges, statuses and dashes of
spec §3, without the row "Pay".

### Stage 5: Typed minimum (PR 5)

**15. Minimum endpoint** - Add the service and route that set or clear a statement's typed minimum, with its refusals;
regenerate the contract.

**16. Minimum panel** - Add the row button and the panel above the table that saves or clears the typed minimum, with
validation and toasts.

### Stage 6: Record payment (PR 6)

**17. Action** - Offer "Record payment" on tracked cards' action bars; regenerate the contract.

**18. Record payment form** - Add the form with its defaults, the before-closing hint, validation, the allocation toast
and the save failure text.

**19. Row edit and delete** - Open the form from a recorded payment's row and delete through the card-payment route.

**20. PRD boxes** - Tick the PRD's F03 boxes, and the cross-feature boxes whose features have all shipped, in their own
commit.
