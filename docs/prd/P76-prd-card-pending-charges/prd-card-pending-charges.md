# P76 Card Pending Charges

## 1. Executive Summary

Card pending charges let the user mark a credit card expense as **Pending**: recorded in the app, but not yet checked against the card provider. The card's page then shows its two existing figures, the selected statement and "Total owed", both with and without the pending charges, so the user can compare the app with the provider's posted balance and with its balance including pending transactions.

It is for the single user of this self-hosted tool, who records card charges by hand as they happen and reconciles them with the provider's app later.

The feature is switched on per card. A card with the switch off behaves exactly as today. A pending charge is still a real charge: it stays on its statement, counts in category totals, tithe, the amount to pay and every other figure as it does today. The only new numbers are the two "Excluding pending" amounts on the card's header, worked out when the page is read.

## 2. Problem and Opportunity

### The Problem

**A recorded charge and a posted charge look the same**
- The user records a card charge at the moment of purchase. The provider shows it as pending for some days, and sometimes posts a different amount or drops it.
- Nothing in the transaction list says which charges were already checked against the provider.
- There is no status on a charge today other than the derived paid/unpaid state of its statement.

**The header figures match only one of the provider's two balances**
- The provider's app shows a posted balance and a balance including pending transactions.
- The card's page shows one "<Month yyyy> statement" figure and one "Total owed" figure, both including every recorded charge.
- To compare with the posted balance the user subtracts the unverified charges by hand.

### The Opportunity

- **One flag, two views:** marking a charge Pending gives both the confirmed and the full figure without a second set of totals.
- **Nothing changes for cards that don't use it:** the switch is per card, and off by default.
- **No change to the money rules:** amount to pay, minimum payment, "What you owe today", category totals and tithe keep including every recorded charge, so marking or confirming a charge never moves them.

## 3. Target Audience

### Primary Users

**The household finance owner**
- Records every card charge by hand, on desktop and mobile.
- Checks the card's page against the provider's app before paying a statement.
- Expects existing totals, payments and past statements to stay exactly as they are.

## 4. Objectives

### Product Objectives

- **Allow** a card charge to be marked Pending and later confirmed, on cards that have the feature switched on.
- **Show** the selected statement figure and "Total owed" both including and excluding pending charges.
- **Make** pending charges identifiable in the transaction list without relying on colour.
- **Keep** every existing figure and behaviour unchanged for a card with the feature off, and every figure other than the two new "Excluding pending" amounts unchanged for a card with it on.

### Success Metrics

- 100% of existing accounts and expenses load unchanged after the release, with no migration command and no data version change (the file stays at version 5).
- For a card with the feature off, every figure on the card's page equals the figure before the release, to the penny.
- For a card with the feature on, each "Excluding pending" amount equals the statement's amount to pay, and "Total owed", that the app would show if the pending charges were deleted, to the penny.
- A charge can be confirmed in 1 action from the transaction list.
- Marking or confirming a charge changes 0 figures outside the two "Excluding pending" amounts.

## 5. User Stories

### F01. Pending Charges Setting
- As a user, I want a switch on each credit card that turns pending charges on so that I use it only on the cards where I reconcile.
- As a user, I want a card with the switch off to work exactly as today so that nothing changes until I opt in.

### F02. Pending Status on a Charge
- As a user, I want to mark a card charge as Pending when I record or edit it so that I know it is not yet checked.
- As a user, I want pending charges to carry a visible "Pending" tag in the transaction list so that I can find them at a glance.
- As a user, I want a "Confirm" action on a pending charge so that I can confirm it without opening the form.
- As a user, I want a pending charge to sit on its statement like any other charge so that moving or re-dating it works the same way.
- As a user, I want to be stopped from turning the card's switch off while charges are still pending so that no charge is left in a state I can't see.

### F03. Totals With and Without Pending
- As a user, I want the selected statement figure to show its amount excluding pending charges next to the existing amount so that I can compare it with the provider's posted figure.
- As a user, I want "Total owed" to show the same pair so that the whole card can be compared the same way.
- As a user, I want confirming a charge to bring the two amounts together so that a fully confirmed card shows the same number twice.

## 6. Functionalities

### F01. Pending Charges Setting

**Consumes:** nothing.

**Provides:** the per-card switch (used by F02, F03).

**Capabilities:**
- A credit card account has a "Track pending charges" switch, off by default and independent for each card. It is independent of the "Track 0% offers and part payments" switch.
- Only an account with statements (a credit card) can have it on. An account whose template stops having statements loses it, like the other card settings.
- It is stored in the CashFlow data file as an optional field, left out when off. The file version stays 5.
- The account's API data carries the switch on read, create and update. The OpenAPI snapshot and the web types are regenerated in the same change.

**Experience:**
- Admin › Accounts › account dialog, "Statement" section: a switch "Track pending charges" directly above "Track 0% offers and part payments", with the hint "Lets you mark a charge as pending until you have checked it with the card provider."
- The switch appears only for account types with statements, like the rest of the section.

**Error Handling:**
- Turning it on for an account without statements → "Only credit cards can track pending charges."

### F02. Pending Status on a Charge

**Consumes:** F01: the card's switch.

**Provides:** the pending status of each charge (used by F03).

**Capabilities:**
- A card charge is either pending or confirmed. A charge is confirmed unless it was marked pending; every existing charge is confirmed.
- A charge can be pending only when it is an unpaid charge on a card with the switch on. It may also have a 0% offer.
- A charge that is not a card charge, and a refund, can't be pending. A pot withdrawal paid by such a card can mark its card charge pending from the Withdraw form ("Card charge is pending" under Statement); the pot movement and the investment withdrawal don't change.
- Pending is set when the charge is created or edited, and cleared by editing or by the "Confirm" action.
- Changing a pending charge's card to one with the switch off is refused.
- A pending charge gets its statement by the same rule as any charge: from its date and the card's closing day, or the statement the user picked. Re-dating it and "Move to statement" behave as today and keep the status.
- Confirming changes only the status. It is allowed when the charge's statement is already paid; marking a charge pending on a paid statement is not.
- A charge on an inactive card can't be confirmed, like every other change to an inactive card's rows; reactivate the card first.
- Paying a statement is not blocked by pending charges, and does not confirm them.
- The card's "Track pending charges" switch can't be turned off while the card has at least one pending charge.
- Stored on the expense as an optional field, left out when the charge is confirmed. The file version stays 5.
- The expense's API data carries the status on read, create and update, and a confirm action is added. The OpenAPI snapshot and the web types are regenerated in the same change.

**Experience:**
- Expense form on the card's page: a checkbox "Pending", shown for a charge (not a refund) when that card has the switch on. Off by default for a new charge, and off again for the next one when the form stays open after a save.
- Transaction list on the card's page: a "Pending" tag next to the description, in the same place as the "0% until <date>" tag. A charge with both shows both.
- The month's "All transactions" grid shows the same tags, "Pending" and "0% until <date>"; it showed neither before.
- A "Confirm" row action on a pending charge, on the card's page only, also on rows whose statement is paid. One click confirms, with no dialog: the button shows progress, then the tag disappears and "Charge confirmed" is shown. On failure the row keeps its tag and the message appears above the grid.
- With unsaved changes in an open form, "Confirm" first asks "Discard unsaved changes?", so a form opened earlier can't save the old status back.
- The tag is text, so the status never depends on colour.

**Error Handling:**
- Marking pending on a card with the switch off → "This card doesn't track pending charges."
- Marking pending on a charge that is not an unpaid card charge → "Only an unpaid card charge can be pending."
- Marking pending on a charge whose statement is paid → "A charge on a paid statement can't be pending."
- Confirming a charge that is not pending → "This charge is not pending."
- Turning the card's switch off while it has pending charges → "Confirm this card's pending charges before turning pending charges off.", shown on the switch in the account dialog.

### F03. Totals With and Without Pending

**Consumes:** F01: the card's switch. F02: each charge's status.

**Provides:** the two "Excluding pending" amounts on the card's header.

**Capabilities:**
- The existing figures stay the "including pending" amounts and are calculated exactly as today:
  - the selected statement figure (the statement's amount to pay);
  - "Total owed".
- For a card with the switch on, each gets an "excluding pending" amount: the same figure calculated as if the card's pending charges did not exist. One exception (P74 F05, user decision 2026-12-16): a refund applied to a pending 0% purchase is left out together with that purchase, with the amount applied to it; what the refund paid elsewhere still counts.
- A pending charge counts against the statement it is on. Leaving it out can also change another statement's excluding amount, when card credit or a payment that covered it moves to that statement instead.
- The statement's excluding amount is always what would be left to pay, and never goes below 0.00. It is 0.00 when the payments already cover the confirmed charges.
- A confirmed charge is in both amounts. With no pending charges the two amounts are equal.
- When the selected statement is paid or settled, its figure is as today and it has no excluding amount. "Total owed" keeps its own: a pending charge on a paid statement makes it lower, because the payment counts and the charge doesn't.
- Both excluding amounts are worked out when the card's page is read; nothing is stored.
- No other figure changes or gains a second amount: the Statements tab, "What you owe today" and its warnings, minimum payment, the payments-due banner, the Accounts overview, calendar events, category totals and tithe keep including pending charges.

**Experience:**
- Card header, for a card with the switch on:
  - under the "<Month yyyy> statement" amount: "Excluding pending 300.00 GBP";
  - under the "Total owed" amount: "Excluding pending 850.00 GBP".
- The line is always shown while the switch is on, so the place to look doesn't move; with nothing pending it repeats the main amount.
- "Total owed" excluding pending below zero is shown as credit, like "Total owed" today ("Excluding pending Credit 20.00 GBP").
- The line sits directly under its amount, above the "from Pots", status and due date texts.
- For a card with the switch off the header is exactly as today.
- While the page loads or saves, the lines follow the header's existing loading behaviour.

**Error Handling:**
- None of its own: the amounts come with the card's page, so a failed load shows the page's existing error.

## 7. Out of Scope

**Other totals**
- A pending split in the Statements tab columns, "What you owe today", the Accounts overview, the payments-due banner or calendar events.
- Leaving pending charges out of the amount to pay, the minimum payment, category totals or tithe.

**Reconciliation**
- Importing or matching the provider's transactions.
- Confirming several charges at once.
- A filter for pending charges in the transaction list.
- A reminder for charges that stay pending.

**Other accounts**
- A pending status for bank, savings or Pots transactions.

## 8. Dependency Graph

| # | Feature | Priority | Dependencies |
|---|---|---|---|
| F01 | Pending Charges Setting | 1 | none |
| F02 | Pending Status on a Charge | 1 | F01 |
| F03 | Totals With and Without Pending | 1 | F01, F02 |

### Execution Waves

- **Wave 1:** F01
- **Wave 2:** F02
- **Wave 3:** F03

### Priority levels

- **1:** essential. All three are needed for the feature to be useful.

```mermaid
graph LR
  F01[F01 Pending Charges Setting] --> F02[F02 Pending Status on a Charge]
  F01 --> F03[F03 Totals With and Without Pending]
  F02 --> F03
```

## 9. Acceptance Criteria

### F01. Pending Charges Setting

- [x] **P76-F01-pending-charges-setting-01** A credit card can be saved with "Track pending charges" on, and reads back on.
- [x] **P76-F01-pending-charges-setting-02** A new credit card and every existing credit card have it off.
- [x] **P76-F01-pending-charges-setting-03** Turning it on for one card leaves every other card's setting unchanged.
- [x] **P76-F01-pending-charges-setting-04** Saving it on for an account without statements is refused with "Only credit cards can track pending charges."
- [x] **P76-F01-pending-charges-setting-05** The switch appears in the "Statement" section of the account dialog only for account types with statements.
- [x] **P76-F01-pending-charges-setting-06** A data file at version 5 without the field loads with the setting off on every card, and a card with it off is written without the field. The version stays 5.
- [x] **P76-F01-pending-charges-setting-07** Turning it on and off is independent of "Track 0% offers and part payments".

### F02. Pending Status on a Charge

- [x] **P76-F02-pending-status-01** On a card with the setting on, a charge saved with "Pending" ticked reads back as pending.
- [x] **P76-F02-pending-status-02** The "Pending" checkbox is not shown in the expense form for a card with the setting off, and saving a pending charge on such a card is refused with "This card doesn't track pending charges."
- [x] **P76-F02-pending-status-03** A pending charge shows a "Pending" text tag next to its description in the card's transaction list and in the month's "All transactions" grid; a confirmed charge shows none.
- [x] **P76-F02-pending-status-04** A pending charge with a 0% offer shows both tags, in the card's transaction list and in the month's "All transactions" grid.
- [x] **P76-F02-pending-status-05** "Confirm" on a pending charge makes it confirmed and removes the tag without opening the form; the action is offered only on pending charges.
- [x] **P76-F02-pending-status-06** Unticking "Pending" in the form confirms the charge.
- [x] **P76-F02-pending-status-07** On a card closing on day 5, a pending charge dated 6 December 2026 is on the January 2027 statement, and one dated 5 December 2026 is on the December 2026 statement.
- [x] **P76-F02-pending-status-08** Moving a pending charge to another statement, or changing its date, keeps it pending.
- [x] **P76-F02-pending-status-09** A charge on a paid statement can't be marked pending ("A charge on a paid statement can't be pending."); a pending charge on a paid statement can be confirmed.
- [x] **P76-F02-pending-status-10** A statement with a pending charge can be paid, and the charge stays pending.
- [x] **P76-F02-pending-status-11** An expense paid from a bank and a refund can't be marked pending. (Changed 2026-12-18: a pot withdrawal's card charge can be pending, set from the Withdraw form.)
- [x] **P76-F02-pending-status-12** A data file at version 5 without the field loads every charge as confirmed, and a confirmed charge is written without the field. The version stays 5.
- [x] **P76-F02-pending-status-13** Marking a charge pending or confirming it leaves the statement's amount to pay, the minimum payment, "Total owed", "What you owe today", the month's category totals and the tithe unchanged.
- [x] **P76-F02-pending-status-14** Turning "Track pending charges" off on a card with a pending charge is refused with "Confirm this card's pending charges before turning pending charges off."; after the charge is confirmed it is saved.
- [x] **P76-F02-pending-status-15** When "Confirm" fails, the charge keeps its tag, the message is shown above the grid, and the action can be tried again.
- [x] **P76-F02-pending-status-16** "Confirm" is not offered on an inactive card's rows, and confirming such a charge is refused.

### F03. Totals With and Without Pending

- [x] **P76-F03-totals-01** A card with the setting on, a December 2026 statement with a 300.00 confirmed charge and a 50.00 pending charge, and nothing else owed, shows "December 2026 statement 350.00 GBP" with "Excluding pending 300.00 GBP", and "Total owed 350.00 GBP" with "Excluding pending 300.00 GBP".
- [x] **P76-F03-totals-02** With a further 500.00 confirmed charge on the January 2027 statement, the December statement lines are unchanged and "Total owed" is 850.00 with "Excluding pending 800.00 GBP".
- [x] **P76-F03-totals-03** With the pending charge on the January 2027 statement instead, the December statement shows 300.00 and "Excluding pending 300.00 GBP", and viewing January shows the 50.00 difference there.
- [x] **P76-F03-totals-04** After the pending charge is confirmed, each "Excluding pending" amount equals its main amount.
- [x] **P76-F03-totals-05** With no pending charges and the setting on, both lines are shown and equal the main amounts.
- [x] **P76-F03-totals-06** With the setting off, the header shows no "Excluding pending" line and every figure equals the figure before the release.
- [x] **P76-F03-totals-07** A paid statement, whether marked paid or covered by payments, shows its amount paid and no "Excluding pending" line, and a settled one shows no line either; "Total owed" still shows its line.
- [x] **P76-F03-totals-08** When "Total owed" excluding pending is below zero (card credit larger than the confirmed charges), it is shown as "Excluding pending Credit <amount>"; the statement's excluding amount stops at 0.00.
- [x] **P76-F03-totals-09** A pending charge with a 0% offer is left out of both excluding amounts to the same extent that it counts in the main amounts.
- [x] **P76-F03-totals-10** The Statements tab, "What you owe today", the payments-due banner, the Accounts overview and the calendar event amount are the same with and without pending charges marked.
- [x] **P76-F03-totals-11** With 80.00 of card credit brought into December, a 50.00 pending charge on the December statement and a 200.00 confirmed charge on the January statement, December shows 0.00 and "Excluding pending 0.00 GBP", and January shows 170.00 and "Excluding pending 120.00 GBP".
- [x] **P76-F03-totals-12** On a card with "Track 0% offers and part payments" on, a closed statement with a 300.00 confirmed and a 50.00 pending charge and a 300.00 payment shows 50.00 and "Excluding pending 0.00 GBP".
- [x] **P76-F03-totals-13** After a 350.00 statement that includes a 50.00 pending charge is paid, with nothing else owed, "Total owed" shows 0.00 and "Excluding pending Credit 50.00 GBP".

### Cross-Feature Integration

- [x] Each "Excluding pending" amount equals the statement's amount to pay, or "Total owed", after deleting the card's pending charges, for a card with and a card without "Track 0% offers and part payments". Exception, added by P74 F05: a purchase with a refund applied to it can't be deleted, and the refund's amount applied to a pending 0% purchase is left out with it.
- [x] Turning the setting on, marking charges pending, confirming them all and turning the setting off leaves the data file identical to the file before.
- [x] With pending charges present, an unpaid statement's figure on the header equals its "To pay" in the Statements tab, and "Total owed" equals the card's accumulated outstanding.
