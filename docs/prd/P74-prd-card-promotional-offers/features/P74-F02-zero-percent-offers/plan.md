# Implementation Plan: 0% Offers on Card Charges

**Prerequisites:**
- P74 F01 (#1626-#1630), the F02 PRD review (#1631) and this spec merged.
- Three PRs, each on its own branch off `origin/main`; each stage starts after the previous one merges.
- Contract regeneration as in CLAUDE.md (`UPDATE_OPENAPI_SNAPSHOT`, then `npm run generate-api-types`) for stages 2 and 3.
- Local checks on `data/dev/data-cashflow.json` only, never the live data file.
- Strict no-comments policy in all code.

### Stage 1: Domain, JSON and ledger (PR 1)

**1. Offer rule** - Add the value object that holds a card's minimum purchase and offer length, with their validation,
the minimum check and the default end date (spec §3).

**2. Card account** - Let a credit card hold the offer rule as its tracking switch, refuse it on other templates, and
drop it when the template changes away from a card.

**3. Offer on a charge** - Give a charge an optional offer end date with its rules, and re-check a kept offer when the
charge is edited (spec §3).

**4. Persistence** - Read and write the offer rule and the offer end date as optional fields in the CashFlow data file,
left out when not set, with the data version unchanged.

**5. Amount to pay and paid state** - Leave 0% charges out of their statement's amount to pay while keeping them in its
total, and stop treating them as paid through their statement.

### Stage 2: Account settings API and account form (PR 2)

**6. Account contract** - Add the tracking switch and the offer rule to the account create, update and read DTOs, plus
whether the card has 0% charges; validate them in the account admin service before anything is saved, refuse turning
tracking off while the card has 0% charges, and map them back; regenerate the contract snapshot and the web types.

**7. Account form** - Add the tracking switch and the offer rule to the account form's Statement section, with the
defaults, inline validation, the switch returning to on for a card with 0% charges, and dirty tracking.

**8. Account requests** - Send the three values from the create mapping, the form's save and the deactivate request,
so no path drops them.

### Stage 3: Offer on a charge (PR 3)

**9. Expense contract** - Add the offer end date to the expense create, update and read DTOs; set and remove it in the
expense service in the order spec §3 gives, with the paid-statement locks for 0% charges; regenerate the contract
snapshot and the web types.

**10. Card terms in the form** - Carry the card's offer terms from the account screen into the expense form's locked
card.

**11. Expense form** - Add the "0% offer" checkbox and "Offer ends on" field under the statement picker, with the
minimum hint, the default end date that follows the charge date, validation, the edit load, dirty tracking and the save
failure text (spec §3).

**12. Grid tag** - Show "0% until <date>" next to a 0% charge's description in the card's transaction grid.

**13. PRD boxes** - Tick the PRD's F02 boxes in their own commit.
