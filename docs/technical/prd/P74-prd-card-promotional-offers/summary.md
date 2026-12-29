# P74 Card Promotional Offers and Part Payments: summary

Full PRD: [prd-card-promotional-offers.md](prd-card-promotional-offers.md)

## What matters

- **The problem.** PayPal Credit doesn't fit the app's card model, which has calendar-month statements and one payment per statement. Workarounds in use today:
  - 0% purchases are moved to the statement of the month their offer ends, and lowered when part of them is paid.
  - A £5.00 copy is split off a charge so the minimum payment shows.
  - Payments to PayPal are recorded as categorised bank expenses, so no statement ever shows as paid.
- **The goal.** The app's PayPal figures match PayPal's, period by period. At any moment you can see what must be paid, and by when, to avoid 23.9% interest.
- **Six features, built in this order:**

  | Wave | Feature | What it adds |
  |---|---|---|
  | 1 | F01 Card statement settings | Statement closing day (5 for PayPal) and due N days after closing (25 for PayPal), on any credit card. Due dates are calculated live; a typed date wins |
  | 2 | F02 0% offers on charges | Opt-in "Track 0% offers and part payments" switch and the 0% offer rule. Mark a charge of at least the card's minimum (£99.00 for PayPal) as a 0% offer with an end date (default: the card's offer length, 4 months). It still counts in its purchase month for categories and reports. On a tracked card it is left out of its statement's amount to pay |
  | 3 | F03 Part payments and minimum | Minimum payment rule (2% of the balance, at least £5.00). Any number of payments, applied in PayPal's order: closed statements' standard balance, then 0% offers, then new purchases. Each statement requires the larger of its standard balance and its minimum. Status is worked out from the payments made after it closes |
  | 4 | F04 Balance breakdown | "What you owe today" panel: the amount to pay by the next due date, the lines that make up the total, each open offer with days left, and warnings. The payment-due banner shows tracked cards' amounts |
  | 4 | F05 Refund applications | Refunds are applied from a suggestion you can edit, skip or leave for later, using F03's payment order. A refund you haven't decided on reduces its own statement, as today |
  | 5 | F06 Pot withdrawals | A tracked card can pay pot withdrawals. Paying the card moves no pot money (changed 2026-12-29) |

- **What gets stored:** the card settings, the end date of each 0% offer, how you applied each refund, due dates and minimum payments you type from a statement, and payments as transfers. Everything else is worked out from those: due dates, statuses, amounts owed and estimated minimums.
- **Cards you don't switch on work exactly as today.**

## What you need to decide

Nothing is open. You accepted F06's choices on 2026-12-17.

## Decisions already taken

### By you

- The feature works on **any card, opt-in**, not as a PayPal-only template.
- A 0% purchase counts in its **purchase statement** for category totals and reports, like any other charge. Only the amount owed waits for the offer's end date.
- Each card can have **its own statement closing day**.
- **Due dates fill in automatically** from "due N days after closing" (25 for PayPal: 5 Dec → 30 Dec). You can still type a different date for any statement, and a typed date wins.
- **F01 holds only the closing day and the due days** (F01 review, 12 Dec 2026). The tracking switch and the 0% offer rule move to F02, the minimum payment rule to F03, so no setting ships before something uses it.
- **Refund applications are their own feature, F05, after F03** (F02 review, 13 Dec 2026). Their suggestions need what each statement and offer still owes, which only exists once F03 adds part payments. Until F05, a refund on a tracked card reduces its own statement, as today.
- **In F02 a 0% charge is left out of its statement's amount to pay and status** on a tracked card, so "Pay statement" pays the statement without it. It still counts in the statement's total, categories and the card's total owed. F03 replaces this with the standard balance.
- **No new rule for moving a charge to an earlier statement.** Editing a charge can already set any unpaid statement month; to fix Robert Dyas you edit it, pick October and tick "0% offer".
- **A tracked card can pay pot withdrawals, like the other cards, with no button to settle them** (decided by the user, 2026-12-17). This is F06. It replaces the decision of 2026-12-15 to block them, the block on turning tracking on, and the block on unmarking older statements with pot withdrawals.
- **Paying a card writes only the card payment** (decided by the user, 2026-12-29): the money taken from the investment is no longer recorded on the paying bank, on any card. The user moves it by hand. "from Pots" is only a reminder, and a payment that covers the statement clears it.
- **F06 is built in two stages:** recording the withdrawal, then allowing new ones. The payment message doesn't mention the pots (decided by the user, 2026-12-17).
- **F06 choices** (accepted by the user, 2026-12-17):
  - A withdrawal is taken from the investment by the first payment after which its statement owes nothing. The money goes to that payment's bank, on its date.
  - A purchase made after that payment doesn't undo it, even on the same statement.
  - If a refund or card credit completes the statement, there is no bank to use, so the withdrawal counts as paid from the next payment on the card. Until then "from Pots" stays.
  - Changing or deleting a payment, or anything that makes the statement owe money on that date again, removes or corrects the entry in the same save.
  - Once taken, only the withdrawal's description and category can change, as on a paid statement today. To change more, change or delete the payment first.
  - The £30.84 on PayPal needs no manual change. If December is paid before F06 is live, the next payment, charge, refund or withdrawal saved on PayPal records it with the original payment's bank and date.
- **F02 is built in three stages:** domain and storage, account settings, then the offer on a charge.
- **F03 decisions** (F03 review, 14 Dec 2026):
  - A payment is a new kind of card transfer, not tied to a statement, edited or deleted from the card's transactions. On a tracked card, "Record payment" replaces the row "Pay", and the bank's "Pay card statement" leaves tracked cards out.
  - Statements already closed when tracking starts stay as they are; nothing is rebuilt.
  - A tracked card's statements are never marked paid, so editing their charges isn't locked; only an offer's amount can't go below what was paid to it.
  - Tracking can't be turned off while the card has any recorded payment; no tracking-on date is stored.
  - Settled statements keep today's Settled status. The payment order uses each charge's stored statement.
  - Each offer's amount owed comes from the API and the payment toast in F03; F04's panel shows it.
  - F03 is built in four stages: domain and storage, API, then two web stages.
- **F04 decisions** (F04 review, 15 Dec 2026):
  - The panel's lines use the standard balance still owed, the offers and the new purchases, so they add up to the total. The amount to pay by the due date sits above them, outside the sum, because a minimum payment is paid into the offers and would count twice.
  - Card credit and older statements paid short get their own line, only when there is an amount.
  - An overdue statement has two texts: without the minimum, the provider can cancel the 0% offers; with the minimum paid, interest may be charged on the rest.
  - One overdue message per card, with the total to pay, so a missed £5.00 doesn't bring one message per month.
  - The payment-due banner uses F03's figures for tracked cards, shows the amount, and includes overdue statements and months that only ask for the minimum.
  - The 30-day offer warning stays on the card screen. In the banner an offer has its own row only in its last 5 days or once it has ended unpaid.
  - On a phone the banner uses the full width. On every size it takes at most half the window's height and its rows scroll, so the close button is always in view (decided by the user, 2026-12-16).
  - The banner closes 10 seconds after it was last used: it stays open under the pointer, with the keyboard focus inside and while its list scrolls (decided by the user, 2026-12-16).
  - The panel sits between the header and the tabs and always shows today's figures. Each line opens its statement, or the month of its charge with the charge highlighted.
  - F04 is built in four stages: figures and API, the panel with its warnings, the links, then the banner.
- **F05 decisions** (F05 review, 16 Dec 2026):
  - A refund you haven't decided on keeps working as today, so nothing changes when F05 ships or when you turn tracking on. Closing the panel means "decide later"; leaving the refund not applied is an explicit choice.
  - Leaving a refund not applied raises the card's total owed everywhere, so the figures keep adding up.
  - A refund applied to a closed statement, or sent to card credit that pays it, lowers what it asks for, but never its minimum payment.
  - If a later edit leaves too much applied, the extra becomes card credit and the refund shows "Check refund".
  - A 0% purchase with a refund applied can't be deleted, lose its offer or be lowered too far until the refund is changed.
  - Changing a refund's amount, date or card asks for the choice again.
  - Money left over pays "Earlier statements" (paid short before tracking started) before becoming card credit. It's built first, in its own small PR.
  - The panel is a component of its own, because it saves all its rows together.
  - F05 is built in three stages: rules and storage, the API, then the screen.
- **Calculated due dates are never stored.** The card's due date becomes the oldest closed, unpaid statement's, else the next to close. Cards without due days keep today's behaviour.
- **With a closing day, a due date can fall up to 60 days after closing**, even in the next month. Without one, it stays in the statement's month, as today.
- **No data version change.** The new settings are optional fields, as Cashback and SettledOn were.
- Payments are applied in an **automatic order**, with no choice per payment. The order is the one your 5 December statement shows: closed statements' standard balance first, then 0% offers by soonest end date, then purchases not yet on a statement.
- **A payment made before a statement closes goes to the 0% offers, not to that period's purchases.** This replaces the earlier decision that such a payment covers the open period first, which the 5 December statement disproved. The £78.01 and £5.00 went to Backmarket and Robert Dyas while every November purchase stayed on the December statement (£113.24). To clear a statement's standard balance, pay after it closes.
- **Refunds are applied from a suggestion**, like "Suggest values" on the Investment snapshots page. The app suggests where the refund goes in date order; you edit the amounts, apply, leave it not applied or decide later. Wayfair's £192.99 is suggested against the Wayfair 0% purchase. For a refund that paid an offer not tracked in the app, you leave it not applied.
- **0% offers need the card's minimum purchase** (£99.00 for PayPal). A smaller charge is an ordinary charge, owed by its statement's due date or interest is charged. The minimum and the offer length (4 months) are card settings, not fixed values.
- **PayPal's minimum payment is 2% of the balance, at least £5.00** (or the whole balance if smaller), 0% offers included. This comes from the PayPal rules you found, and your November statement confirms it: 2.5% would have asked for £5.28, not £5.00.
- **Missing the minimum can cancel the 0% offers** (and bring a £12 late fee), so the app warns 3 days before the due date and after it.
- The **minimum payment belongs in this PRD**. It's a percentage of the balance with a lowest amount of about £5.00, and it removes the £5.00 split-charge workaround.
- **No check against the provider in P74.** It comes in a later PRD for every card provider, not only PayPal.
- **Backmarket isn't rebuilt.** It was paid off before the latest statement, so its records stay as they are.
- **Scope** covers ideas 1–3 from the research. CSV import, Pay in 3 and the provider check come later.

### By the AI (review these)

**Settings**
- One switch turns on both 0% offers and part payments.
- Closing day is limited to 1–28 and due days to 1–60. Setting or changing the closing day doesn't move existing charges; changing the due days doesn't change due dates you typed.
- Closing day and due days work on any credit card, tracked or not.
- Tracking can't be turned off while the card has offers or part payments.

**0% offers**
- The offer end date only has to be after the purchase date; it defaults to the card's offer length.

**Refunds (F05)**
- The "Apply refund" panel opens when you save a refund on a tracked card's screen and stays in the refund's row actions for later changes.
- A 0% purchase for exactly the refund's amount is suggested first; otherwise the suggestion follows the payment order on the refund date.
- What is left after everything owed is suggested as **card credit**. Without this row, a refund on a card that owes nothing could only be left "not applied", and the credit would be lost.
- A refund is taken before the payments of the same day.
- The grid shows "Not decided", "Applied", "Partly applied", "Not applied" or "Check refund".
- "Remove choice" makes a refund not decided again.
- A refund on a statement marked paid before tracking started can't be applied.

**Payments and minimum**
- A statement is Paid when the payments made after it closes, up to its due date, reach its required amount. November: £78.01 + £5.00 = £83.01 against £5.00 required.
- A new status, **Paid late**, for a statement covered only after its due date. Later payments cover what the oldest short statement is missing first, and only the rest counts towards the current one, so each pound counts once (decided by the user, 2026-12-15).
- Required amount = the larger of the standard balance and the minimum, capped at the statement balance. December: £113.24 by 30 December; paying only £5.00 keeps the 0% offer, but PayPal charges interest on the rest.
- The statements tab shows each statement's balance next to its standard balance, so you can compare them with PayPal's statement by eye.
- The payment form warns that a payment before the statement closes goes to the 0% offers first.
- The estimated minimum is based on the total owed at closing, 0% offers included. It is rounded up to the penny and capped at that balance.
- Changing the card's percentage updates estimates only, never minimums you typed.
- A payment larger than what's owed is saved as card credit, with a warning.

**Statuses and warnings**
- Statement statuses are Paid, Paid late, Unpaid, Overdue and Nothing due.
- Offer statuses are Open, Ending soon (30 days or fewer), Paid off and Ended unpaid.
- A statement shows a warning from 7 days before its due date. When the card has 0% offers and the minimum isn't covered from 3 days before the due date, an error that missing it can cancel the offers replaces that warning.
- Message bars are ordered: Overdue, other errors, then warnings.
- The overdue total is never more than the card owes.

**Out of scope**
- Calculating interest and PayPal's exact minimum formula. The estimate leaves out interest, fees and arrears; interest and fees are recorded as charges, and the figure you type from the statement always wins.
- A payment order per provider. There's one fixed order; if PayPal ever splits differently, the offer amounts on its statement won't match the app's.
- Cancelling offers or charging the late fee automatically. The app only warns.
- PayPal Credit instalment offers (fixed monthly instalments).
- Existing records are fixed by hand, not migrated: only a few PayPal records need it (see below).

**Priorities**
- F01–F03 are essential (priority 1).
- The breakdown (F04) is priority 2.
- Refund applications (F05) are priority 1, built in wave 4 alongside F04.
- Pot withdrawals (F06) are priority 2, built last.

## Before implementation starts

Checked on 12 December 2026 against the 5 December statement and a copy of the live data.

- **The total already matches.** £113.24 standard on the December statement plus £97.94 on February 2027 = £211.18, PayPal's statement balance. It gets there through workarounds:
  - **Robert Dyas** is £97.94, dated 10 September, on the February 2027 statement. PayPal has £102.94 bought on 4 October, with £5.00 paid on 30 November and £97.94 left, expiring 5 February 2027.
  - **"Backmarket £38.03" (1 December, Samuel)** replaces the two SHEIN purchases of 8 November (£19.76 + £18.27 = £38.03), on purpose. The SHEIN orders were cancelled and refunded, but PayPal used the refunds to pay the oldest offer, Backmarket. Backmarket's spend is counted through its payments, recorded as Samuel bank expenses, so the part the refunds paid would have had no Samuel expense. You kept the SHEIN amount as Backmarket so the Samuel category stays right. It stays as it is.
  - **Payments to PayPal are recorded as bank expenses, not as card payments.** Examples: "Paypal, backmarket celular" £6.51 (4 Nov, Barclays), £78.01 (17 Nov, Trading212), £5.00 (3 Dec, Barclays; PayPal dates it 30 Nov); "Paypal, pequenas despesas" £50.00 (28 Oct, Chase); "Paypal, BackMarket" £5.00 on 4 Aug, 3 Sep and 5 Oct. They carry categories (Samuel, Casa).
  - **The October and November statements show as unpaid**, because no transfer pays them.
  - Wayfair is correctly gone (refunded in full on 4 December), and Sonic Dental (£29.47 + £29.48 = £58.95) matches PayPal.
- **From now on, a payment to a tracked card is a transfer** (no category). If a payment stays a categorised bank expense while the purchase is also a card charge, the spend counts twice. Backmarket is a completed charge, so its records and old payments stay as they are.
- **With P74 this workaround isn't needed again.** The purchase carries the category and payments carry none. A refund that pays an offer then changes no category: a cancelled order nets to zero in its own category, and the offer's purchase is already counted in full.
- **Clean-up once F01–F03 are live**, by hand:
  1. Turn tracking on for PayPal Credit: closing day 5, due 25 days after closing, 2% at least £5.00, offers from £99.00 for 4 months.
  2. Robert Dyas back to £102.94, dated 4 October, on the October statement, marked 0% until 5 February 2027.
  3. Turn the £5.00 expense of 3 December into a payment transfer dated 30 November.
  4. Mark the July to November statements settled, as PayPal shows them paid. Otherwise the £5.00 payment would go to their old standard balance instead of Robert Dyas.
  5. Compare the December statement row with PayPal's: statement balance £211.18, standard balance £113.24, Robert Dyas £97.94.
