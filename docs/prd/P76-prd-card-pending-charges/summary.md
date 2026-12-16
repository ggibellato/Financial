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
  | 1 | F01 Pending charges setting | "Track pending charges" checkbox per card, storage and API |
  | 2 | F02 Pending status on a charge | "Pending" checkbox in the expense form, "Pending" tag on the row, "Confirm" row action |
  | 3 | F03 Totals with and without pending | "Excluding pending" line under the statement figure and under "Total owed" |

## What you need to decide

1. **Which amount is the main one?** The PRD keeps today's amounts (including pending) as the main figures and adds "Excluding pending" below. The alternative is the confirmed amount as the main figure with "Including pending" below; that would also raise whether the amount to pay and minimum payment should ignore pending charges.
2. **Do pending charges count everywhere else?** The PRD says yes: amount to pay, minimum payment, "What you owe today", category totals, tithe and calendar events all include them. The alternative (leave them out until confirmed) changes the payment rules and is a much larger change.
3. **Show the line when nothing is pending?** The PRD shows "Excluding pending" whenever the switch is on, even when it repeats the main amount. The alternative is to show it only while a charge is pending.

## Decisions already taken

### By you

- Pending is a status on a credit card expense, changeable once confirmed.
- The two existing totals are extended; no additional totals.
- The feature is configurable per card, independently; off means existing behaviour.
- Pending charges are attributed to their statement like any charge.

### By the AI (review these)

**Setting**
- Label "Track pending charges", independent of "Track 0% offers and part payments".
- Can't be turned off while the card has pending charges.

**Status**
- Two states only: pending or confirmed. Every existing charge is confirmed.
- Only an unpaid card charge can be pending; 0% offer charges can, pot withdrawal charges and refunds can't.
- "Confirm" is a row action; confirming is also done by unticking the checkbox in the form.
- Paying a statement is not blocked by pending charges and doesn't confirm them. A pending charge on a paid statement can still be confirmed; a charge on a paid statement can't be marked pending.
- The tag also shows in the month's "All transactions" grid.

**Totals**
- "Excluding pending" means the same figure calculated as if the pending charges were not on the card.
- A paid statement shows its amount paid, with no second amount.
- An excluding amount below zero is shown as credit.

**Out of scope**
- A pending split anywhere else (Statements tab, "What you owe today", Accounts overview, banner, calendar), bulk confirm, a pending filter, provider import, pending on non-card accounts.
