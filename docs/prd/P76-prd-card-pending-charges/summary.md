# P76 Card Pending Charges: summary

Full PRD: [prd-card-pending-charges.md](prd-card-pending-charges.md)

## What matters

- **The idea.** A card charge can be marked **Pending** (recorded, not yet checked with the provider). The card's header shows its two existing figures, the selected statement and "Total owed", with an extra "Excluding pending" amount under each.
- **Per card, off by default.** A card with the switch off is exactly as today. No migration, no data version change (stays 5): both new fields are optional.
- **A pending charge is still a real charge.** It stays on its statement and keeps counting in the amount to pay, minimum payment, "What you owe today", category totals and tithe. Only the two new "Excluding pending" amounts leave it out.
- **How the request differs from the code:**
  - The header's first figure is not a "statement total": it is the statement's **amount to pay** (or the amount paid once it is paid). The second is labelled "Total owed". The PRD extends these two.
  - There is no separate card settings page: the switch goes in the "Statement" section of the Admin › Accounts dialog, beside the P74 settings.
- **Three features:**

  | Wave | Feature | What it adds |
  |---|---|---|
  | 1 | F01 Pending charges setting | "Track pending charges" switch per card, storage and API |
  | 2 | F02 Pending status on a charge | "Pending" checkbox in the expense form, "Pending" tag on the row, "Confirm" row action |
  | 3 | F03 Totals with and without pending | "Excluding pending" line under the statement figure and under "Total owed" |

## What you need to decide

Nothing is open. Review the "By the AI" list below.

## Decisions already taken

### By you

- Pending is a status on a credit card expense, changeable once confirmed.
- The two existing totals are extended; no additional totals.
- The feature is configurable per card, independently; off means existing behaviour.
- Pending charges are attributed to their statement like any charge.
- 2026-12-16 (F01 review): the turn-off guard moves from F01 to F02; F01 was planned in two stages. 2026-12-16 (implementation): F01 ships as one PR of 10 code files, over the limit of 8, because the generated request types make the dialog change with the API contract.
- 2026-12-16 (F02 review): F02 ships as one PR of about 23 code files, over the limit of 8.
- 2026-12-16: today's amounts (including pending) stay the main figures; "Excluding pending" is the added line below each.
- 2026-12-16: pending charges keep counting everywhere else: amount to pay, minimum payment, "What you owe today", category totals, tithe and calendar events.
- 2026-12-16: the "Excluding pending" line shows whenever the switch is on, even when it repeats the main amount.
- 2026-12-16 (F03 review), all as recommended:
  - "Excluding pending" is worked out as if the pending charges were deleted, so credit or a payment that covered one can lower another statement too. Exception (P74 F05, 2026-12-16): a refund applied to a pending 0% purchase is left out together with that purchase.
  - The statement's line is what would be left to pay: 0.00 when payments already cover the confirmed charges, and never a credit. Only "Total owed" can read "Credit".
  - No line on a paid or settled statement; a pending charge on a paid statement shows as credit under "Total owed".
  - The line sits directly under its amount. F03 is one PR.

### By the AI (review these)

**Setting**
- Label "Track pending charges", independent of "Track 0% offers and part payments".
- Can't be turned off while the card has pending charges (built in F02, where pending charges first exist).

**Status**
- Two states only: pending or confirmed. Every existing charge is confirmed.
- Only an unpaid card charge can be pending; 0% offer charges and pot withdrawal charges can (decided by the user 2026-12-18; set from the Withdraw form, the pot side unchanged), refunds can't.
- "Confirm" is a row action; confirming is also done by unticking the checkbox in the form.
- Paying a statement is not blocked by pending charges and doesn't confirm them. A pending charge on a paid statement can still be confirmed; a charge on a paid statement can't be marked pending.
- The month's "All transactions" grid shows the "Pending" tag and, new there, the "0% until" tag, from one shared component.
- "Confirm" is one click with no dialog, on the card's page only; it works on paid-statement rows but not on an inactive card, and asks before discarding unsaved changes in an open form.

**Out of scope**
- A pending split anywhere else (Statements tab, "What you owe today", Accounts overview, banner, calendar), bulk confirm, a pending filter, provider import, pending on non-card accounts.
