# Card Promotional Offers and Part Payments

> **Partly replaced (noted 2027-01-02).** Paying a card no longer writes an investment withdrawal, which changes F06 (see the notes of 2026-12-29 below). The text below is kept as it was written.

## 1. Executive Summary

Card Promotional Offers and Part Payments extends the CashFlow credit card model so a card such as PayPal Credit can be tracked the way the provider actually runs it: a statement period that closes on a fixed day of the month (the 5th for PayPal), purchases on a 0% offer that are owed months after they were bought, several payments a month instead of one payment per statement, and a minimum payment that must be paid even when every purchase is on a 0% offer.

It is for the single user of this self-hosted tool, who pays PayPal Credit in several parts each month, buys larger items on PayPal's "0% interest for 4 months" offer, and has repeatedly lost track of what is owed because PayPal's website and statements apply payments and refunds to whichever balance PayPal chooses. Today the user works around the app's one-payment-per-calendar-month statement model by moving 0% purchases to the statement of the month the offer ends, and by splitting a £5.00 copy off a charge so the current statement shows the minimum payment. Payments to PayPal are recorded as categorised bank expenses, so no statement ever shows as paid.

Any credit card can get a statement closing day and a "payment due N days after closing" rule. The rest is opt-in per card: a card that turns on "Track 0% offers and part payments" also gets a 0% offer rule and a minimum payment rule (a percentage of the statement balance with a lowest amount). Charges on it can be marked as a 0% offer with an end date: they still count in the statement they were bought in for category totals and reports, like any other charge, but they are owed separately by their end date. A refund is applied to the balance from a suggestion the user can edit, accept or leave unapplied. Any number of payments can be recorded; the app applies them in the order PayPal's 5 December 2026 statement shows (the standard balance of closed statements first, then 0% offers by soonest end date, then purchases not yet on a statement) and works out each statement's status from that. The card screen shows the balance split into standard balance and each open offer, with warnings for due dates and offers about to end. Each statement's due date fills in from the card's "due N days after closing" setting and can be typed by hand.

## 2. Problem and Opportunity

### The Problem

**Statements don't match the provider's cycle**
- PayPal's statement runs from the 6th to the 5th; the app assigns charges to calendar-month statements, so a charge on 6–30 November lands on the November statement in the app but on the December statement at PayPal.
- The user corrects each charge by hand or leaves it wrong, so the app's statement totals never equal PayPal's.

**0% offers distort statements and reports**
- A £102.94 purchase on 4 October on a 4-month 0% offer is recorded on the February 2027 statement so it isn't shown as due in October; its category spend then counts in February instead of October.
- Nothing shows when an offer ends or how much of it is still owed. To make the app agree with PayPal after the £5.00 payment of 30 November went to the Robert Dyas offer, the user lowered that purchase from £102.94 to £97.94 instead of recording the payment.
- If an offer is not cleared by its end date, PayPal charges interest at 23.9%; the app gives no warning.

**One payment per statement doesn't fit how the card is paid**
- The app marks a statement paid by exactly one transfer. The user pays PayPal several times a month (e.g. £50.00 on 24 October, £6.51 on 30 October, £78.01 on 17 November), so payments are recorded as categorised bank expenses instead ("Paypal, backmarket celular"): the PayPal account has no payment transfers at all and the October and November statements show as unpaid.
- PayPal requires a minimum payment even when the whole balance is on 0% offers. It is a percentage of the balance with a lowest amount of £5.00 (the November statement asked for £5.00 on £211.14); the percentage isn't shown anywhere the user can find. To make the app show it, the user duplicates the nearest charge as a £5.00 charge and reduces the original by £5.00, which falsifies the purchase records.

**The balance can't be reconciled**
- PayPal's website showed a balance of £155.87 next to a single 0% offer of £102.94 and one recent purchase of £14.90, which doesn't add up on screen. The figures only reconcile by hand: statement balance £211.14, plus £52.93 of purchases, minus £108.20 of payments and refunds.
- PayPal applied the user's £78.01 payment and two SHEIN refunds to an expiring 0% offer, not to the purchases they related to, leaving £52.93 of standard balance exposed to interest without the user knowing.
- Because payments are recorded as categorised expenses, a refund that pays an offer leaves that offer's category short. The SHEIN orders were cancelled and their refunds paid Backmarket, so the user replaced the £38.03 of SHEIN charges with a "Backmarket £38.03" charge in the Samuel category to keep categories right.
- The app has no place to compare its figure with the provider's, so missing records (for example the 8 November SHEIN charges and refunds) go unnoticed.

### The Opportunity

- **Statement closing day per card** makes the app's statements cover the same days as the provider's, so statement totals can be compared one to one.
- **0% offers on charges** keep spend in the month it happened while showing the amount owed by the offer's end date, with no record moved to a fake month.
- **Part payments with a fixed payment order** let every real payment be recorded as it was made; the app works out what each statement and offer still owes, including the minimum payment, so no £5.00 copies of charges are needed.
- **Balance breakdown with warnings** shows the standard balance that must be cleared to avoid interest separately from each offer, and flags due dates and offers ending within 30 days.

## 3. Target Audience

### Primary Users

**Household finance owner (single user)**
- Uses PayPal Credit for online shopping, with several purchases and several payments a month, and buys items of £99 or more on PayPal's 4-month 0% offer.
- Already records every card charge in the app and relies on its category totals and reports; needs those to stay in the month of purchase.
- Wants to know, at any moment, what must be paid by when to avoid interest, and wants to catch missing records by comparing the app's statement figures with the provider's statement.

## 4. Objectives

### Product Objectives

1. **Match the provider's statement** — the app's statement balance for a tracked card equals the provider's statement balance when every transaction is recorded.
2. **Remove the workarounds** — 0% purchases stay in their purchase statement and the minimum payment is shown without split or moved charges.
3. **Record every payment** — all payments to a tracked card are recorded as they were made, with statement status worked out from them.
4. **Prevent interest charges** — the user sees, before each due date, the amount needed to avoid interest and every offer ending within 30 days.

### Success Metrics

1. For PayPal Credit, the app's statement balance, standard balance and each offer's amount owed equal the provider's statement on 3 consecutive statements after the user has recorded all transactions for those periods.
2. Zero new £5.00 split charges and zero charges whose statement is moved to an offer's end month are created on a tracked card in the 3 months after release.
3. 100% of payments to PayPal Credit made after release are recorded as payment transfers, and no PayPal statement whose required amount was paid shows as Unpaid.
4. No interest charge appears on a PayPal statement during the 6 months after release.

## 5. User Stories

### F01. Card Statement Settings
- As the user, I want to set the day a card's statement closes (5 for PayPal) so that each charge goes to the same statement as at the provider.
- As the user, I want each statement's due date to fill in from "due N days after closing" (25 for PayPal) and still be able to type a different date so that I don't type every due date but can follow the provider when it differs.
- As the user, I want cards I don't change to keep working exactly as today so that my Barclays, Chase and Amex records are not affected.

### F02. 0% Offers on Card Charges
- As the user, I want to turn on "Track 0% offers and part payments" on a credit card so that the card gets 0% offers, and later part payments and a minimum payment (F03).
- As the user, I want to set the card's 0% offer terms (minimum purchase £99.00 and 4 months for PayPal) so that offers follow the provider's rules without fixed values in the app.
- As the user, I want to mark a charge as a 0% offer with an end date so that it is owed by that date instead of on its statement's due date.
- As the user, I want the end date to default to the card's offer length (4 months for PayPal) after the purchase date so that recording an offer takes one click.
- As the user, I want a charge below the card's minimum purchase (£99.00 for PayPal) to be treated as an ordinary charge, owed by its statement's due date, so that I don't record an offer the provider won't give.
- As the user, I want a 0% purchase to count in the statement it was bought in for category totals and reports so that my spending reports show when I spent the money.
- As the user, I want to turn an existing charge into a 0% offer, or remove the offer, so that I can correct the purchases I recorded on the February 2027 statement.

### F03. Part Payments and Minimum Payment
- As the user, I want to set a tracked card's minimum payment rule (a percentage of the statement balance, at least £5.00 for PayPal) so that each statement gets an estimated minimum.
- As the user, I want to leave the percentage empty when I don't know it so that the estimate uses the lowest amount until I type the real figure.
- As the user, I want to record any number of payments to a tracked card, each with its own date, amount and bank, so that every real payment is in the app.
- As the user, I want each payment to go automatically to the standard balance of closed statements first, then to 0% offers by soonest end date, then to purchases not yet on a statement, as the provider applies it, so that I don't decide each time and the app's balances match the provider's.
- As the user, I want each statement to show its minimum payment, standard balance, the amount required by the due date, what has been paid, and a status so that I know whether it is settled.
- As the user, I want to type the minimum payment from the provider's statement so that it replaces the estimate and the required amount is exactly what the provider asks for.
- As the user, I want each 0% offer to show how much is still owed after payments so that I know what is left before it ends.

### F04. Balance Breakdown and Warnings
- As the user, I want the card screen to split the total owed into standard balance per statement and each open 0% offer so that I can see what the total is made of.
- As the user, I want to see the amount to pay by the next due date to avoid interest so that I pay the right amount on time.
- As the user, I want a warning on the card screen when an offer ends within 30 days with money still owed, and an alert when an offer has ended unpaid, so that I clear it before interest starts.
- As the user, I want tracked-card amounts due or overdue, and offers about to end, to appear in the existing payment-due banner so that I see them without opening the card.

### F05. Refund Applications
- As the user, I want the app to suggest where a refund goes, in date order, and to edit the suggestion, apply it, leave the refund not applied or decide later, so that the balance follows what the provider did even when the provider used the refund on something not in the app.

### F06. Pot Withdrawals on Tracked Cards
- As the user, I want to pay for something from my pots with a tracked card, and have the money taken from the investment when I pay the card, so that it works like my other cards.

## 6. Functionalities

### F01. Card Statement Settings

**Provides:**
- Statement closing day and the statement a charge belongs to (used by F02, F03)
- Each statement's closing date and due date, calculated or typed (used by F03, F04)

**Capabilities:**
- Two new settings on any account with the Credit card template, in the account form: "Statement closes on day" (whole number 1–28, optional) and "Payment due days after closing" (whole number 1–60, optional, only with a closing day).
- Statement assignment with a closing day N: a charge dated on day 1..N belongs to that month's statement; a charge dated after day N belongs to the next month's statement. A charge on 8 November with closing day 5 goes to the December statement; a charge on 5 November goes to the November statement.
- Without a closing day, statement assignment stays the calendar month of the charge, as today.
- The closing day applies to new charges and to charges whose date is edited. Setting or changing it does not move existing charges.
- The user can still move an unpaid charge to a later statement by hand, as today.
- A statement's closing date is day N of its month, or the last day of the month without a closing day.
- Due date with due days set: each statement's due date is its closing date plus that many days (PayPal: 25, so 5 November → 30 November and 5 December → 30 December). It is worked out live and never stored. A due date the user types with the existing due-date editing is stored and wins for that statement; clearing it returns to the calculated date. Changing the setting changes calculated due dates only, never typed ones.
- Due date window: on a card with a closing day, a typed due date must be after the statement's closing date and at most 60 days after it, so a card closing on the 20th can be due the next month. On a card without a closing day, a due date stays inside the statement's month, as today.
- The card's due date (used by the payment-due banner, calendar sync and the expense form's default statement): with due days set, the due date of the oldest statement that has closed and isn't paid or settled; if there is none, the due date of the next statement to close. Without due days, it is the latest typed due date, and typing a due date clears the later statements' typed dates, as today. With due days set, typing a due date changes only that statement.
- Saving the settings triggers calendar sync, as saving a card does today.
- Settings are stored in the CashFlow data file as optional fields, left out when empty, with no data version change. Existing files load with no closing day and no due days, with no change to existing records.

**Experience:**
- In the account form for a credit card, a "Statement" section shows "Statement closes on day" (whole-number field, placeholder "Last day of the month") with the helper text "Leave empty for the last day of the month. Charges after this day go on the next statement." Below it, once a closing day is entered, "Payment due days after closing" (whole-number field, empty by default, helper "Leave empty to type each statement's due date.").
- In the statements list a calculated due date is marked "Calculated" and a typed one "From statement", with text, not colour alone. The due-date editor limits the date to the statement's window and shows it in the hint.
- Saving shows the existing save progress and success toast; a validation error shows next to the field ("Enter a day from 1 to 28.").
- In the expense form for a charge on a card with a closing day, the statement picker defaults to the statement worked out from the charge date, or the first statement not yet paid if that is later, as today. When the user edits the date, the default follows the new date unless the user has picked a statement by hand. The expense form adds charges from the card's screen only; where a card is picked in a form (a pot withdrawal paid by card), the default statement follows that card's closing day the same way.

**Error Handling:**
- Closing day outside 1–28 → "Enter a day from 1 to 28." The form doesn't save.
- Due days not a whole number from 1 to 60 → "Enter a number of days from 1 to 60."
- Due days without a closing day (direct API request) → "Set the statement closing day before the due days."
- Typed due date outside the window → "The due date must be between <day after closing> and <closing + 60 days>." (with a closing day) or the existing "The due date must be in <month>." (without one).
- Save fails on the server → the existing error alert shows the server's message, or "The account couldn't be saved. Try again." when it gives none, and the form keeps the entered values.

### F02. 0% Offers on Card Charges

**Consumes:**
- F01: statement closing day and the statement a charge belongs to

**Provides:**
- Card tracking setting (on/off) (used by F03)
- 0% offer charges: charge id, description, purchase date, purchase statement, amount, offer end date (used by F03)

**Capabilities:**
- New settings on an account with the Credit card template, in the account form: "Track 0% offers and part payments" (on/off, default off) and, when it is on, the 0% offer rule: "Minimum purchase for a 0% offer" (amount 0.00–100,000.00, two decimal places, default 99.00 when tracking is first turned on) and "0% offer length" (whole months 1–120, default 4). Both are the provider's terms for the card, so they are settings, not fixed values. Changing them affects only charges marked as an offer afterwards; existing offers keep their end dates.
- Turning tracking off is allowed only when the card has no charge marked as a 0% offer (F03 adds: and no payment recorded with "Record payment"; F05 adds: and no decided refund). Otherwise the form shows why.
- The settings are optional fields in the CashFlow data file, left out when empty, with no data version change.
- A charge on a tracked card whose value is at least the card's minimum purchase for a 0% offer (£99.00 for PayPal) can carry a 0% offer end date. The end date must be after the charge date.
- A charge below the minimum purchase can't be an offer: it is an ordinary charge in its statement's amount to pay (F03: standard balance), owed by that statement's due date, after which the provider charges interest.
- Default end date: the charge date plus the card's offer length (4 months for PayPal: 4 October 2026 → 4 February 2027). The user can change it to match the provider's stated expiry date.
- A 0% offer charge keeps its purchase statement for category totals, reports and listing, like any other charge (the existing reporting date rules are unchanged). It is left out of what its statement asks to be paid and owed through its offer instead.
- On a tracked card, a 0% offer charge is left out of its statement's amount to pay and status, so "Pay statement" pays the statement without it. It still counts in the statement's total, in category totals and in the card's total owed. F03 replaces the amount to pay with the standard balance and required amount.
- Until the user chooses where it goes (F05), a refund on a tracked card reduces its own statement's amount to pay, as refunds do today.
- A tracked card can't pay a pot withdrawal until F06, which replaces this rule and the two checks that came with it (turning tracking on, and unmarking a statement with pot withdrawals). A pot withdrawal's charge is never a 0% offer.
- A refund is never itself an offer: it has no end date. Refunds on untracked cards work as today.
- The offer end date can be added, changed or removed on an unpaid charge.

**Experience:**
- In the account form's "Statement" section (F01), a "Track 0% offers and part payments" switch. With it on, "0% offers: purchases of at least [amount], for [n] months" appears, prefilled with £99.00 and 4.
- In the expense form, when the chosen card is tracked, a "0% offer" checkbox appears under the statement picker when the value is at least the card's minimum purchase. Below the minimum it is hidden and a hint reads "0% offers start at £99.00 on this card." Ticking it shows "Offer ends on" (date field) prefilled with the charge date plus the card's offer length.
- In the card's transaction grid a 0% charge shows a "0% until 4 Feb 2027" tag next to its description. The tag is text, not colour alone.
- To fix existing records such as Robert Dyas (now on the February 2027 statement), the user edits the charge, picks its purchase statement and ticks "0% offer". Editing a charge can already set any unpaid statement month, earlier ones included, so no new rule is needed.
- Saving shows the existing save progress and success toast. Unsaved changes trigger the existing discard-changes dialog.

**Error Handling:**
- Minimum purchase for a 0% offer negative or with more than 2 decimals → "Enter an amount from 0.00 to 100,000.00 with up to 2 decimal places."
- Offer length not a whole number from 1 to 120 → "Enter a number of months from 1 to 120."
- Turning tracking off with offers recorded → "This card has 0% offers or part payments. Remove them before turning tracking off." The switch returns to on.
- End date on or before the charge date → "The offer must end after the purchase date."
- Value below the card's minimum purchase (direct API request, or the value lowered after ticking the box) → "0% offers on this card need a purchase of at least £99.00." The charge isn't saved until the value is raised or the offer is removed.
- Offer end date on a refund → the checkbox is hidden for negative values; a direct API request is rejected with "A refund can't have an offer end date."
- Save fails on the server → "The charge couldn't be saved. Try again."; the form keeps the entered values.

### F03. Part Payments and Minimum Payment

**Consumes:**
- F01: statement closing dates and due dates
- F02: card tracking setting, 0% offer charges (amount, purchase date, offer end date)

**Provides:**
- Per statement: statement balance, standard balance, minimum payment, required amount, amount paid, remaining required, due date, status (used by F04)
- Per 0% offer: amount, amount paid, amount owed, end date, status (used by F04)
- Payment order (what is still owed on each statement today, card credit) and total owed on the card (used by F04, F05)

**Capabilities:**
- A minimum payment rule on tracked cards, in the account form: "Minimum payment percentage" (0.01–100.00 %, two decimal places, optional) and "Lowest minimum payment" (amount 0.00–10,000.00, two decimal places, default 5.00 when first shown). Optional fields in the data file, with no data version change.
- The percentage is optional because providers rarely publish it. For PayPal the November 2026 statement (£5.00 minimum on £211.14) fits 2 % (2 % × £211.14 = £4.22, raised to the £5.00 lowest amount) and rules out 2.5 % (£5.28), so PayPal's percentage is set to 2. Leaving the percentage empty makes every estimate equal the lowest amount, and the user types the real figure per statement.
- Turning tracking off (F02) is also refused while the card has any payment recorded with "Record payment". No date for turning tracking on is stored.
- Once payments have reduced an offer's amount owed, the charge's amount can't be lowered below the amount already paid towards it.
- Until the user chooses where a refund goes (F05), a refund on a tracked card is a negative charge in its own statement's standard balance.
- On a tracked card, a payment is a new kind of transfer from a bank account to the card with a date and amount, not tied to one statement. Any number of payments a month. A payment is edited or deleted from the card's transactions, like other transfers. The existing "pay this statement" flow, which creates one transfer linked to one statement, stays for untracked cards.
- Statements closed before tracking is turned on (marked paid with their linked payment, or settled) stay as they are: their charges count as paid and are left out of the payment order, which runs over every other charge and offer. No history is rebuilt.
- A tracked card's statements are never marked paid: their status is worked out from the payments. Editing a charge or a due date on them isn't locked as it is on a paid statement today; the edit recalculates every figure. The only limit is the offer amount rule above.
- A charge belongs to its stored statement (F01), which the user can change by hand. The payment order, standard balances and statement balances use that statement, not the month of the charge date.
- Minimum payment: each statement of a tracked card has a minimum payment. Until the user types one, it is an estimate worked out live from the card's rule: the larger of the lowest amount and the percentage × the statement balance (the total owed on the card when the statement closed, 0% offers included), rounded up to the penny and never more than that statement balance. Example: 2 % rule, lowest £5.00, statement balance £500.00 → £10.00; statement balance £211.14 → £5.00; statement balance £3.20 → £3.20.
- The user can type the provider's figure for a statement (0.00–10,000.00). A typed figure is stored and replaces the estimate; clearing it returns to the estimate. Changing the card's rule changes only estimates, never typed figures.
- Payment order (worked out live, never stored). Payments are taken in date order, after the refund applications (F05, once it ships) dated on or before them, and each payment is applied in this order:
  1. The standard balance of closed statements still unpaid, oldest first.
  2. 0% offers, soonest end date first.
  3. Charges without an offer on statements not yet closed and dated on or before the payment date, i.e. purchases that will be on the next statement.
  4. What statements marked paid before tracking started were paid short (F04's "Earlier statements"), oldest first. Decided in the F05 review; it stops the card from showing money owed and card credit at the same time.
  5. Anything left after everything owed is paid is card credit, as today.
- This is the order PayPal's 5 December 2026 statement shows. The November statement closed on 5 November with a standard balance of £0.00 and two offers, Backmarket £108.20 (ending first) and Robert Dyas £102.94. The £18.27 and £11.92 SHEIN refunds and the £78.01 payment of 17 November cleared Backmarket, and the £5.00 payment of 30 November reduced Robert Dyas to £97.94. The purchases made since 5 November (£113.24) stayed in full on the December statement.
- So a payment made before a statement closes does not reduce that statement: while any offer is owed, it goes to the offers. To clear a statement's standard balance, pay after it closes.
- Standard balance of a statement at closing = its charges without an offer, less any money the order applied to them before the statement closed. The December 2026 statement: £19.76 + £18.27 + £14.90 + £1.36 + £58.95 = £113.24.
- Statement balance at closing = the total owed on the card at the closing date: the standard balance of every closed statement still unpaid plus every offer's amount owed. December 2026: £113.24 + £97.94 = £211.18.
- Required amount of a statement = the larger of its standard balance and its minimum payment, but no more than its statement balance. The November 2026 statement (standard £0.00, minimum £5.00) required £5.00; the December 2026 statement (standard £113.24, minimum £5.00) requires £113.24 by 30 December. Paying only the minimum keeps the 0% offers, and the provider charges interest on the standard balance left unpaid.
- Paid towards a statement = the payments dated after its closing date and on or before its due date. Payments dated after the due date and before the next statement closes count towards it only while it is still short. When more than one closed statement is short, a payment counts towards what each one still asks for, oldest first, so no money counts twice; this includes a missed statement, one still short after the next statement closed. Anything above that counts towards the statement whose payment period it is in. Example: January requires £100.00, of which £70.00 was paid, and February requires £50.00; a later £50.00 payment covers January's £30.00 and £20.00 of February. A statement never asks for more than is still owed of its own statement balance, so once everything in that balance is paid, its minimum asks for nothing. A missed statement also asks for less by any other credit applied to it since it closed, such as the credit of a refund with no choice. A refund is never a payment, so it never counts towards a minimum payment. A refund applied to a closed statement (F05) does lower what that statement asks for, because less of its standard balance is owed, but never below the part of its minimum not yet paid. Example: a statement requires £100.00 with a £5.00 minimum and offers are open; after a £30.00 refund is applied to it, it asks for £70.00; after a £98.00 refund, for £5.00. The same holds when the refund was sent to card credit, or became credit because its target owed less, and that credit pays the statement, whether or not the statement was already missed. November 2026: £78.01 + £5.00 = £83.01 between 6 and 30 November, against £5.00 required.
- Statement status: **Paid** when it asks for nothing more by its due date; **Paid late** when that happens after its due date, including after the next statement has closed (a statement with no due date shows Paid); **Unpaid** when the due date hasn't passed and it doesn't; **Overdue** when the due date has passed and it doesn't; **Nothing due** when the required amount is 0.00. Settled statements (closed by pot withdrawals only) keep today's Settled status with nothing due.
- Offer status: **Open**, **Ending soon** (30 days or fewer to the end date with money owed), **Paid off** (amount owed 0.00), **Ended unpaid** (end date passed with money owed).
- Each 0% offer's amount owed is returned by the API and named in the payment toast; F04's balance panel shows it on the card's screen.
- Deleting or editing a payment or charge recalculates every status. Nothing is stored except the payments, charges, refund applications (F05), offer end dates, the due dates and minimum payments typed from the provider's statements, and the investment withdrawals of pot withdrawals (F06), which are real bank entries.

**Experience:**
- In the account form, with tracking on, "Minimum payment" appears as one line: "[percentage] % of the statement balance, at least [amount]", with the amount prefilled with £5.00 in the card's currency and the percentage empty (placeholder "Unknown").
- On a tracked card's screen the action bar shows "Record payment". The statements tab has no row "Pay" action for a tracked card (statements marked paid before tracking started keep their existing row actions), and the bank screen's "Pay card statement" action doesn't list tracked cards. The form has Date (default today), Amount (default: the next statement's remaining required amount), From (bank accounts that can pay) and an optional note.
- After saving, the statement list updates without a page reload. The success toast says how the payment was applied: "£78.01 recorded: £52.93 to the November statement, £25.08 to Robert Dyas (0% until 5 Feb 2027)."
- When the payment date is before the next statement closes, an offer is owed and no closed statement still owes its standard balance (which the payment would pay first), the form shows a hint: "Paid before the statement closes, this goes to your 0% offers first. To clear the statement's standard balance, pay after <closing date>."
- The statements tab for a tracked card shows one row per statement with columns Statement, Closes, Due, Statement balance, Standard balance, Minimum, Required, Paid, Remaining, Status. Numbers are right-aligned. Status is shown with text and an icon, not colour alone.
- The statement's minimum payment is edited from a row button that opens a small form above the table, like today's due-date editing. An estimate is marked "Estimated" with a tooltip showing the rule used ("2 % of £500.00, at least £5.00"); a typed figure is marked "From statement".
- The statements tab shows loading, empty ("No statements yet") and error states using the existing components.

**Error Handling:**
- Lowest minimum payment negative or with more than 2 decimals → "Enter an amount from 0.00 to 10,000.00 with up to 2 decimal places."
- Percentage 0, above 100 or with more than 2 decimals → "Enter a percentage from 0.01 to 100 with up to 2 decimal places, or leave it empty."
- Payment amount 0 or negative → "Enter an amount greater than 0."
- Payment dated in the future → "Date must not be in the future." (the existing transaction date rule).
- Paying from an inactive bank account → the existing inactive-account message; the payment is not saved.
- Payment larger than everything owed → saved; the toast says "£X is more than the card owes; it is kept as card credit." so the user can check the amount.
- Lowering an offer's amount below what was already paid to it → "£X has already been paid towards this offer, so the amount can't be lower."
- Save fails on the server → the server's message, the app's connection message, or "The payment couldn't be saved. Try again."; a failed delete shows the app's existing delete messages. Nothing changes on screen until the server confirms.

### F04. Balance Breakdown and Warnings

**Consumes:**
- F01: each statement's due date and the card's due date (for the payment-due banner)
- F03: payment order (the standard balance still owed on each statement today, card credit); per-statement minimum, remaining required, due date, status; per-offer amount owed, end date, status; total owed on the card

**Capabilities:**
- The breakdown shows, for a tracked card and always as of today, the total owed and the lines it is made of:
  - one line per closed statement with standard balance still owed (statement month, due date, amount still owed);
  - one line per 0% offer that isn't paid off (description, purchase date, end date, amount owed, days left);
  - "Not yet on a statement": the purchases on statements not yet closed, less what payments and refunds have already covered;
  - "Card credit", as a negative amount, only when the card has credit;
  - "Earlier statements", only when a statement marked paid before tracking started was paid less than its charges and no later money has covered the difference (F03 payment order).
- The lines add up exactly to the total owed shown on the card. If they don't, the breakdown shows "These figures don't add up — please report this" instead of a wrong total. Each line is worked out on its own, never as the difference that makes the sum match.
- A statement's minimum payment is never a line: it is paid into the standard balance or the offers, so adding it would count the same money twice.
- "To pay by <due date>" = the remaining required amount of the oldest closed statement that still asks for money and whose due date hasn't passed. It is shown above the lines and isn't part of the sum. A statement without a due date reads "To pay on the <month> statement". It is left out when no such statement exists.
- Warnings, worked out on the server with the breakdown:
  - **Due soon** (warning): a statement due in 7 days or fewer with money still required.
  - **Minimum at risk** (error): a statement due in 3 days or fewer whose minimum payment isn't covered, while the card has an open offer: "Pay at least £X by <due date> to keep your 0% offers", where £X is what is missing from the minimum. It replaces that statement's Due soon warning.
  - **Ending soon** (warning): an offer ending in 30 days or fewer with money owed.
  - **Ended unpaid** (error): an offer whose end date passed with money owed; "interest may now be charged".
  - **Overdue** (error): one message per card, however many statements are overdue. It names the oldest one's due date, and £X is the total the overdue statements still ask for, never more than the card owes. If any of them hasn't had its minimum paid: "Minimum not paid by <due date>: the provider can cancel your 0% offers and charge a late fee. Pay £X now.", without the part about 0% offers when the card has no open offer. If every minimum was paid: "£X wasn't paid by <due date>, so interest may be charged on it. Pay £X now."
- A missed minimum keeps later statements short until the extra amount is paid (F03 "Paid towards a statement"). The single Overdue message covers this, so a missed £5.00 doesn't bring one message per month.
- The payment-due banner uses F03's figures for tracked cards:
  - a closed statement due in 5 days or fewer (the banner's existing window) with money still required, with its due date and remaining required amount. This includes a statement whose only required amount is its minimum because everything else is on 0% offers;
  - overdue statements, as one row per card with the oldest due date and the total still asked for;
  - an offer with money owed, as its own row, when it ends in 5 days or fewer or has ended unpaid;
  - "N offers end within 30 days" as text on the card's statement row when there are any. It never opens the banner by itself; the 30-day warning is on the card screen.
- Amounts appear in the banner only for tracked cards. Recurring bills and untracked cards keep their rows as they are today.

**Experience:**
- A "What you owe today" panel sits between the card's header and its tabs. The header's statement figure follows the selected month; the panel doesn't, which is why its title says "today".
- On 11 December 2026 with the 5 December statement recorded, the panel shows "To pay by 30 Dec: £113.24 (minimum £5.00)", then the lines "December statement — due 30 Dec — £113.24", "Robert Dyas — 0% until 5 Feb 2027 — 56 days left — £97.94" and "Not yet on a statement — <new charges since 5 Dec>", then the total.
- A statement line links to its row in the statements tab. An offer line links to the transactions of its purchase statement's month, with the charge highlighted. Following a link with unsaved changes opens the existing discard-changes dialog. The "Not yet on a statement" line links to the transactions of the next statement to close; "Card credit" and "Earlier statements" have no link.
- Warnings appear as Fluent message bars above the panel, errors before warnings and Overdue first. Each has text and an icon.
- On narrow screens the panel stacks into one line per item, with the amount on its own line and right-aligned.
- The panel and the warnings update without a page reload after a payment, charge, due date or minimum is saved or deleted.
- Loading and error states reuse the card screen's existing ones; an error offers a retry and leaves the rest of the screen usable. A tracked card that owes nothing shows "Nothing owed on this card.", followed by the "Card credit" line when it has credit.
- In the banner an overdue row reads "Overdue since <due date>", and an offer row reads "0% offer ends <end date>" or "0% offer ended <end date>", each with text and an icon. On a phone the banner uses the full width; on every size it takes at most half the window's height and its rows scroll, with the close button always in view.
- Untracked cards show no panel and no card-screen warnings.

### F05. Refund Applications

**Consumes:**
- F02: card tracking setting, 0% offer charges
- F03: payment order, each statement's standard balance and each offer's amount owed on a date

**Provides:**
- Refund applications: for each refund, the amounts the user applied to closed statements, 0% offers, purchases since the last closing or card credit (used by F03's payment order and, through F03's figures, F04)

**Capabilities:**
- A refund (negative charge) on a tracked card is in one of two states:
  - **Not decided**: the user hasn't chosen where it goes. It works as before this feature: it reduces its own statement. Every existing refund starts here, so no figure changes when this feature ships or when tracking is turned on for a card that already has refunds.
  - **Decided**: the user applied all, part or none of it. It reduces only what the user applied it to.
- The app suggests where a refund goes, the same way "Suggest values" works on the Investment snapshots page:
  - The suggestion follows date order: on the refund date, F03's payment order (closed statements' standard balance, then 0% offers by soonest end date, then purchases since the last closing). What is left after everything owed on that date is suggested as card credit. A 0% purchase on the card for exactly the refund's amount, made on or before the refund date, is suggested first, because the refund most likely cancels it. If payments have already reduced that purchase, only what it still owes is suggested there, and the rest follows the order.
  - The user can change any suggested amount, untick any row, apply, leave the refund not applied, or close the panel and decide later. The total applied can't be more than the refund.
  - Only what the user chose is stored, as an optional field of the refund, with no data version change. An applied refund reduces its targets on the refund date, before the payments of that day and later ones.
- The part not applied reduces no balance; this covers a refund the provider used on a purchase that isn't in the app. The card's total owed therefore goes up by that part everywhere it is shown: the card's header, the Accounts page, "What you owe today", the statements tab and the month-end balances. Those figures keep adding up.
- Every refund keeps its own statement for category totals and reports, decided or not, as today.
- From the 5 December 2026 statement: the £192.99 Wayfair refund is suggested in full against the £192.99 Wayfair 0% purchase, as PayPal did. The £18.27 and £11.92 SHEIN refunds went to the Backmarket offer. Recorded today, the user would leave such refunds not applied, because Backmarket's records before tracking stay as they are.
- A refund applied to a closed statement, or whose credit pays it, lowers what that statement asks for, never its minimum payment (F03 "Paid towards a statement").
- If a later edit (a payment dated before the refund, a deleted or changed charge) leaves a refund applied to more than a target owes, the excess becomes card credit, so no money disappears from the card, and the refund's row shows "Check refund".
- A 0% purchase that a refund is applied to can't be deleted, lose its offer, or have its amount lowered below what payments and refunds have already covered, until the refund is changed.
- Changing a refund's amount, date or card clears its choice: the refund is not decided again and the panel reopens. Changing only its description or category keeps the choice. Deleting a refund deletes its choice.
- A refund on a statement marked paid before tracking started stays as it is and can't be applied.
- Turning tracking off (F02) is also refused while the card has a decided refund.

**Experience:**
- Saving a refund on a tracked card's screen opens an "Apply refund" panel that looks like "Suggest values": one row per target (statement, 0% offer, new purchases or card credit) with what it still owes, the suggested amount in an editable number field and an "Include" checkbox, then "Apply N suggestions", "Leave not applied" and "Decide later". A line under the table shows "£X not applied" when the included amounts are less than the refund.
- All the rows are saved together: either the whole choice is stored or nothing is.
- "Apply refund" is also in the refund's row actions on the card's screen, to make, change or remove a choice. With an earlier choice, the panel opens with its amounts, and "Remove choice" makes the refund not decided again.
- A negative card expense typed outside the card's screen is saved as not decided; nothing opens there.
- The panel has loading, error-with-retry and applying states like "Suggest values"; the refund itself is already saved, so closing the panel loses nothing but the choice.
- In the card's transaction grid a refund shows "Not decided", "Applied", "Partly applied (£X not applied)", "Not applied" or "Check refund" next to its description, as text.

**Error Handling:**
- Included amounts larger than the refund → "You can apply at most £X of this refund." Nothing is applied.
- An amount larger than what a row still owes → "<target> only owes £X."
- An included amount that is empty, 0 or negative → "Enter an amount greater than 0, or untick the row."
- Applying a refund, or leaving it not applied, on an inactive card → the existing inactive-card message, as for any new entry; an earlier choice can still be removed.
- Deleting, removing the offer from, or lowering too far a charge a refund is applied to → "A refund is applied to this offer. Change the refund first."
- The figures changed since the panel opened and an amount no longer fits → the row's message above; nothing is applied and the panel loads the new figures.
- Applying fails on the server → "The refund couldn't be applied. Try again."; the panel keeps the entered amounts.
- Turning tracking off with a decided refund → "This card has refunds you've applied or left not applied. Remove those choices before turning tracking off."

### F06. Pot Withdrawals on Tracked Cards

> **Changed on 2026-12-29 (user decision).** Paying a card no longer writes the investment withdrawal (−X) on the paying bank: the user moves that money by hand, when they want, so the automatic entry made the bank balance wrong. Paying writes only the card payment, the same for every card, and clears the "from Pots" reminder. A covered withdrawal is still locked, and "covered" now also decides when it leaves "from Pots". Current rules: `docs/baseline/10-domain-cashflow.md` §Withdrawals paid by card.

**Consumes:**
- F02: card tracking setting
- F03: payment order (which payment covers which statement)
- F05: refund applications, through F03's payment order

**Provides:**
- Pot withdrawals paid by a tracked card, with their investment withdrawal recorded by the payment that covers them

**Capabilities:**
- A tracked card can pay a pot withdrawal, like any other credit card: in the pot withdrawal form, and with "Withdraw from pots" on the card's screen. Its charge is never a 0% offer, so it is always in its statement's standard balance.
- A pot withdrawal is **covered** by the first payment after which its statement owes nothing on the payment's date. A purchase made after that payment doesn't change this, even on the same statement.
- When a payment covers a withdrawal, the app records the investment withdrawal by itself, as marking a statement paid does on an untracked card: the same amount, into the bank the payment came from, on the payment date, in the Pots account's category, and reported in the statement's month. There is no button and no question.
- A payment that covers only part of a statement records nothing. When payments from two banks cover a statement, the money goes to the bank of the payment that completes it.
- A statement completed by a refund or by card credit has no bank to use. Its withdrawals wait for the next payment recorded on the card, and are recorded with that payment's bank and date.
- The recorded investment withdrawals always follow the payments. When a payment, charge, refund, credit sent to a bank or withdrawal is added, changed or deleted, the app adds the ones now covered, removes the ones no longer covered, and corrects the bank or date of the others, in the same save.
- A withdrawal whose investment withdrawal is recorded is locked, as on a paid statement today: only its description and category can change. It can't be deleted or moved to another statement until its payment is changed or deleted.
- The "from Pots" amounts leave out withdrawals whose investment withdrawal is recorded, under the statement, under Total owed and on the Accounts page.
- Turning tracking on is no longer refused because of pot withdrawals on unpaid statements. A statement paid or settled before tracking started can be unmarked even with pot withdrawals: its investment withdrawals are removed, and the payment that covers it records them again.
- Untracked cards work as today.

**Experience:**
- The pot withdrawal form offers tracked cards. An unpaid withdrawal on one says "Investment withdrawal: Pending — taken when a payment covers the December 2026 statement"; once covered, "Investment withdrawal: Done — Barclays, 30/12/2026".
- The payment's success toast stays as F03 has it. The recorded entry shows in the bank's transactions and the account screen updates without a reload.
- A locked withdrawal says why in the form and offers no delete.

**Error Handling:**
- Changing, deleting or moving a withdrawal that is already paid → "This pot withdrawal is paid. Change or delete its card payment first."
- The Pots account has no category → the existing "Set a category on <Pots account> first." The payment isn't saved.
- The bank of the covering payment has since been made inactive and the entry has to be recorded again → the existing inactive-account message. Nothing is saved.

## 7. Out of Scope

**Importing provider data**
- Importing PayPal's activity CSV or statements, and any automatic connection to PayPal.

**Other PayPal products**
- PayPal Pay in 3 and other pay-later plans paid from a bank or debit card.
- PayPal Credit instalment offers (a purchase repaid in fixed monthly instalments). Only the "0% for N months" offer is covered.
- PayPal balance (wallet) accounts.

**Interest and provider rules**
- Calculating interest or fees. Interest or fees the provider charges are recorded by the user as ordinary charges.
- Reproducing the provider's exact minimum payment formula. PayPal's minimum is the percentage plus any instalment payments, interest, fees (such as a £12 late or returned-payment fee) and arrears. The app estimates from the percentage and lowest amount only:
  - Interest and fees are recorded by the user as ordinary charges, so their statement requires them through its standard balance.
  - Arrears stay as the earlier statement's own Overdue line, which payments cover first.
  - The figure the user types from the provider's statement is always the one used.
- Cancelling 0% offers or charging a late fee automatically when a minimum is missed. The app warns; if the provider cancels an offer, the user removes the offer from the charge (F02) and records any fee as a charge.
- A payment order per provider. The app has one fixed order, taken from PayPal's 5 December 2026 statement (F03). If a later statement splits a payment differently, the offer amounts on the statement won't match the app's.

**Existing records**
- Any automatic change to existing records. The few PayPal records that need fixing (the 0% purchase moved to February 2027 and reduced by a £5.00 payment) are fixed by hand using F02's edit flow and F03's "Record payment". Purchases already paid off before tracking starts (Backmarket) are not rebuilt: their charges, the "Backmarket £38.03" charge that stands in for the cancelled SHEIN orders, and the payments recorded for them as categorised bank expenses stay as they are.
- Changing how untracked cards are paid or how their statements work.

**Check against the provider**
- Typing the provider's figures and comparing them with the app's. It will come in a later PRD for every card provider, not only PayPal, and will use the statement balance, standard balance and offer figures F03 provides.

## 8. Dependency Graph

| # | Feature | Priority | Dependencies |
|---|---------|----------|--------------|
| F01 | Card Statement Settings | 1 | None |
| F02 | 0% Offers on Card Charges | 1 | F01 |
| F03 | Part Payments and Minimum Payment | 1 | F01, F02 |
| F04 | Balance Breakdown and Warnings | 2 | F01, F03 |
| F05 | Refund Applications | 1 | F02, F03 |
| F06 | Pot Withdrawals on Tracked Cards | 2 | F02, F03, F05 |

### Execution Waves
Features within the same wave can be built in parallel. A wave starts only after every feature in earlier waves is complete.

- **Wave 1**: F01
- **Wave 2**: F02
- **Wave 3**: F03
- **Wave 4**: F04, F05
- **Wave 5**: F06

### Priority levels
- **1** = Essential — product does not work without it
- **2** = Important — significant value addition
- **3** = Desirable — incremental improvement

```mermaid
graph TD
  F01[F01 Card settings] --> F02[F02 0% offers]
  F01 --> F03[F03 Part payments]
  F02 --> F03
  F03 --> F04[F04 Breakdown]
  F01 --> F04
  F02 --> F05[F05 Refund applications]
  F03 --> F05
  F02 --> F06[F06 Pot withdrawals]
  F03 --> F06
  F05 --> F06
```

## 9. Acceptance Criteria

### F01. Card Statement Settings
- [x] **P74-F01-card-statement-settings-01** A credit card can be saved with closing day 5 and payment due 25 days after closing, and the values are shown again after reload.
- [x] **P74-F01-card-statement-settings-02** With closing day 5, a new charge dated 8 November 2026 is assigned to the December 2026 statement, and one dated 5 November 2026 to the November 2026 statement.
- [x] **P74-F01-card-statement-settings-03** A card without a closing day assigns a charge dated 8 November 2026 to the November 2026 statement (unchanged behaviour).
- [x] **P74-F01-card-statement-settings-04** Setting or changing a closing day doesn't change the statement of any existing charge.
- [x] **P74-F01-card-statement-settings-05** Closing day 0 or 29 is rejected with "Enter a day from 1 to 28."
- [x] **P74-F01-card-statement-settings-06** With closing day 5 and payment due 25 days after closing, the November 2026 statement's due date is 30 November 2026 and the December 2026 one is 30 December 2026, both marked "Calculated".
- [x] **P74-F01-card-statement-settings-07** Typing 29 December 2026 as the December due date marks it "From statement" and changing the due days to 20 leaves it unchanged; clearing it returns to the calculated date.
- [x] **P74-F01-card-statement-settings-08** Due days of 0 or 61 are rejected with "Enter a number of days from 1 to 60."; the field doesn't appear without a closing day, and due dates are then typed by hand as today.
- [x] **P74-F01-card-statement-settings-09** With closing day 20, a typed due date of 10 December 2026 is accepted for the November 2026 statement (closes 20 November), and 20 November or 20 January 2027 is rejected with the window message.
- [x] **P74-F01-card-statement-settings-10** With due days set and the November 2026 statement closed and unpaid, the payment-due banner and calendar sync use 30 November 2026; once it is paid, they use the December 2026 statement's due date.
- [x] **P74-F01-card-statement-settings-11** A card without due days keeps today's due-date behaviour: same-month window, latest typed date is the card's due date.
- [x] **P74-F01-card-statement-settings-12** A charge added from a picker (not the card's screen) on a card with closing day 5 and dated 8 November 2026 defaults to the December 2026 statement.
- [x] **P74-F01-card-statement-settings-13** An existing data file without the new fields loads with no closing day and no due days on every card, keeps data version 5, and all existing statement totals are unchanged.
- [x] **P74-F01-card-statement-settings-14** On a card with due days set, typing a due date for one statement leaves every other statement's due date unchanged.

### F02. 0% Offers on Card Charges
- [x] **P74-F02-zero-percent-offers-01** Turning tracking on prefills the 0% offer rule with a minimum purchase of £99.00 and a length of 4 months; an offer length of 0 or 121 is rejected.
- [x] **P74-F02-zero-percent-offers-02** Turning tracking off on a card with a 0% offer charge is rejected with the message in F02 Error Handling.
- [x] **P74-F02-zero-percent-offers-03** On a tracked card, ticking "0% offer" for a charge dated 4 October 2026 prefills the end date as 4 February 2027.
- [x] **P74-F02-zero-percent-offers-04** A £102.94 0% charge on the October 2026 statement counts £102.94 in October 2026 category totals and in the card's total owed, and adds £0.00 to the October 2026 statement's amount to pay.
- [x] **P74-F02-zero-percent-offers-05** An end date on or before the charge date is rejected with the F02 message; an end date years after the charge date is accepted.
- [x] **P74-F02-zero-percent-offers-06** With a £99.00 minimum purchase, a £98.99 charge can't be marked as a 0% offer (checkbox hidden, API rejects it) and counts in its statement's amount to pay; a £99.00 charge can.
- [x] **P74-F02-zero-percent-offers-07** With an offer length of 6 months, ticking "0% offer" on a charge dated 4 October 2026 prefills 4 April 2027.
- [x] **P74-F02-zero-percent-offers-08** The "0% offer" checkbox doesn't appear for untracked cards or for refunds.
- [x] **P74-F02-zero-percent-offers-09** A charge on the February 2027 statement edited to the October 2026 statement and ticked "0% offer" is saved with its offer end date and adds £0.00 to the October 2026 statement's amount to pay.
- [x] **P74-F02-zero-percent-offers-10** A pot withdrawal can't be paid by a tracked card: the form doesn't offer it and the API refuses it. One already on the card can still be edited or deleted, and offers no "0% offer" option. (Shipped with F02 and F03; replaced by F06.)
- [x] **P74-F02-zero-percent-offers-11** Removing the offer from an unpaid charge puts its full amount back into its statement's amount to pay.

### F03. Part Payments and Minimum Payment
- [x] **P74-F03-part-payments-01** A tracked card can be saved with a minimum payment rule with no percentage and a lowest amount of £5.00, and the values are shown again after reload.
- [x] **P74-F03-part-payments-02** A percentage of 0 or 100.01 is rejected with the F03 percentage message; an empty percentage is accepted.
- [x] **P74-F03-part-payments-03** A tracked card accepts 3 payments in the same month (£50.00, £6.51, £78.01), each saved as a separate transfer from the chosen bank.
- [x] **P74-F03-part-payments-04** With a statement standard balance of £52.93 and an open £102.94 offer, a £78.01 payment pays the statement £52.93 and the offer £25.08 (leaving £77.86 owed on the offer), and the statement shows Paid.
- [x] **P74-F03-part-payments-05** With all closed statements covered and an offer open, a payment dated before the next statement closes reduces the soonest-ending offer and leaves that next statement's standard balance unchanged.
- [x] **P74-F03-part-payments-06** A payment larger than every closed standard balance and every offer then covers the charges since the last closing, and only the rest becomes card credit.
- [x] **P74-F03-part-payments-07** A statement with standard balance £0.00, minimum £5.00 and an open offer requires £5.00. A £5.00 payment between closing and due date makes it Paid and reduces the soonest-ending offer by £5.00.
- [x] **P74-F03-part-payments-08** A refund dated between a statement's closing and due dates doesn't count towards that statement's required amount.
- [x] **P74-F03-part-payments-09** Lowering a 0% charge's amount below what payments have already paid towards its offer is rejected with the F03 message.
- [x] **P74-F03-part-payments-10** A statement whose required amount is reached only by a payment after its due date shows Paid late.
- [x] **P74-F03-part-payments-11** A statement whose due date has passed without its required amount shows Overdue.
- [x] **P74-F03-part-payments-12** With a 2 % rule and lowest amount £5.00, statements whose balances at closing are £500.00, £211.14 and £3.20 show estimated minimums of £10.00, £5.00 and £3.20, each marked "Estimated".
- [x] **P74-F03-part-payments-13** With no percentage set, every estimated minimum equals the lowest amount (capped at the statement balance).
- [x] **P74-F03-part-payments-14** Typing £7.50 as a statement's minimum marks it "From statement" and changes its required amount to max(standard balance, £7.50) at once; clearing it returns to the estimate.
- [x] **P74-F03-part-payments-15** Changing the card's percentage changes estimated minimums but not typed ones.
- [x] **P74-F03-part-payments-16** Deleting a payment recalculates every statement and offer to the values they had before that payment was recorded.
- [x] **P74-F03-part-payments-17** A payment of 0 or dated in the future is rejected with the F03 messages, and nothing is saved.
- [x] **P74-F03-part-payments-18** Untracked cards still show "Pay statement" and are paid with one transfer per statement, as before.
- [x] **P74-F03-part-payments-19** A tracked card's statements tab shows no row "Pay" action, and the bank screen's "Pay card statement" action doesn't list tracked cards.
- [x] **P74-F03-part-payments-20** Turning tracking off on a card with a payment recorded with "Record payment" is rejected with the F02 message; once every such payment and offer is removed, it is allowed.
- [x] **P74-F03-part-payments-21** A statement marked paid before tracking is turned on keeps its status and linked payment, and its charges take no money from the payment order.
- [x] **P74-F03-part-payments-22** On a tracked card, editing a charge on a closed statement is allowed and recalculates that statement's figures and status.
- [x] **P74-F03-part-payments-23** With statements marked paid before tracking that were paid £15.00 short, money left after every closed statement, offer and new purchase is paid clears those £15.00 before any card credit appears; only the rest becomes credit. (Added in the F05 review, built with F05.)

### F04. Balance Breakdown and Warnings
- [x] **P74-F04-balance-breakdown-01** For a tracked card, the panel's lines add up exactly to the total owed shown on the card, including with a statement whose only required amount is its £5.00 minimum, with card credit, and with a statement paid short before tracking started.
- [x] **P74-F04-balance-breakdown-02** With the 5 December 2026 statement recorded, on 11 December 2026 the panel shows £113.24 to pay by 30 December, a £113.24 December statement line and a £97.94 Robert Dyas line with 56 days left.
- [x] **P74-F04-balance-breakdown-03** The panel's figures don't change when another month is selected on the card screen.
- [x] **P74-F04-balance-breakdown-04** An offer ending in 30 days or fewer with money owed shows an "Ending soon" warning with text and icon; at 31 days no warning shows.
- [x] **P74-F04-balance-breakdown-05** An offer whose end date has passed with money owed shows "Ended unpaid" as an error message bar.
- [x] **P74-F04-balance-breakdown-06** A statement due in 7 days or fewer with money still required shows a warning, and at 8 days none; once paid, the warning disappears without a reload.
- [x] **P74-F04-balance-breakdown-07** With an open offer and a statement due in 3 days whose £5.00 minimum isn't covered, an error message bar reads "Pay at least £5.00 by <due date> to keep your 0% offers" in place of the 7-day warning; at 4 days only the 7-day warning shows.
- [x] **P74-F04-balance-breakdown-08** An Overdue statement whose minimum wasn't paid shows "Minimum not paid by <due date>: the provider can cancel your 0% offers and charge a late fee. Pay £X now." first among the message bars; on a card with no open offer the part about 0% offers is left out.
- [x] **P74-F04-balance-breakdown-09** An Overdue statement requiring £113.24 of which £5.00 was paid, covering its £5.00 minimum, shows "£108.24 wasn't paid by <due date>, so interest may be charged on it. Pay £108.24 now."
- [x] **P74-F04-balance-breakdown-10** A card with two or more Overdue statements shows one Overdue message, with the oldest due date and the total still asked for.
- [x] **P74-F04-balance-breakdown-11** The payment-due banner shows a tracked card's statement due in 5 days or fewer with its due date and remaining required amount, including a statement with only 0% offers and a £5.00 minimum, and shows no row once that amount is paid.
- [x] **P74-F04-balance-breakdown-12** The payment-due banner shows a tracked card's overdue statements as one "Overdue since <due date>" row with the total still asked for.
- [x] **P74-F04-balance-breakdown-13** The payment-due banner shows an offer with money owed as its own row when it ends in 5 days or fewer or has ended unpaid; an offer ending in 6 to 30 days is only counted on the card's statement row and doesn't open the banner by itself.
- [x] **P74-F04-balance-breakdown-14** Recurring bills and untracked cards keep their payment-due banner rows, with no amount, and untracked cards show no panel.
- [x] **P74-F04-balance-breakdown-15** The panel is usable by keyboard, each line's link has an accessible name and opens its statement row or its charge, and at 375 px wide the lines stack with amounts right-aligned.

### F05. Refund Applications
- [x] **P74-F05-refund-applications-01** Saving a £192.99 refund on a tracked card with a £192.99 0% purchase opens "Apply refund" with £192.99 suggested against that purchase; applying it leaves the offer Paid off and every other balance unchanged.
- [x] **P74-F05-refund-applications-02** With no 0% purchase of the same amount, a refund's suggestion follows F03's payment order on its date: closed statements' standard balance first, then the soonest-ending offer, then new purchases, and what is left as card credit.
- [x] **P74-F05-refund-applications-03** An edited suggested amount or an unticked row is applied as edited. "Leave not applied" makes the refund show "Not applied" and reduce no balance, and it still counts as a negative amount in its own statement's category totals.
- [x] **P74-F05-refund-applications-04** A refund with no choice, including every refund recorded before this feature and after "Decide later", shows "Not decided" and gives the same figures as before this feature.
- [x] **P74-F05-refund-applications-05** After a refund is left not applied, wholly or partly, the card's total owed is higher by that part in the header, the Accounts page and "What you owe today", and the panel's lines still add up to the total.
- [x] **P74-F05-refund-applications-06** Included amounts above the refund, or above what a row owes, are rejected with the F05 messages and nothing is applied.
- [x] **P74-F05-refund-applications-07** "Apply refund" from a refund's row actions changes or removes an earlier choice, and the statements, offers and panel update without a reload.
- [x] **P74-F05-refund-applications-08** "Apply refund" doesn't appear on untracked cards, and refunds there work as today.
- [x] **P74-F05-refund-applications-09** A refund dated between a statement's closing and due dates never counts towards its minimum payment. Applied to a statement that requires £100.00 with a £5.00 minimum and open offers, a £30.00 refund makes it ask for £70.00 and a £98.00 refund makes it ask for £5.00; a refund sent to card credit does the same with what that credit pays on the statement; applied in full to something else, or not applied, it changes nothing that statement asks for.
- [x] **P74-F05-refund-applications-10** When a payment dated earlier leaves a refund applied to more than its target owes, the excess becomes card credit, the refund shows "Check refund" and the panel's lines still add up.
- [x] **P74-F05-refund-applications-11** Deleting a 0% purchase a refund is applied to, removing its offer, or lowering it below what is already covered is rejected with the F05 message.
- [x] **P74-F05-refund-applications-12** Changing a refund's amount, date or card makes it "Not decided" and reopens the panel; changing its description or category keeps its choice.
- [x] **P74-F05-refund-applications-13** Turning tracking off on a card with a decided refund is rejected with the F05 message.
- [x] **P74-F05-refund-applications-14** A refund that cancels a closed statement's whole debt, applied to it, leaves that statement asking for nothing in the panel and the payment-due banner.
- [x] **P74-F05-refund-applications-15** PayPal's 5 December 2026 statement is reproduced. With closing day 5, a 2 % / £5.00 rule, and the November 2026 statement closed with standard balance £0.00 and offers Backmarket £108.20 (ending first) and Robert Dyas £102.94 (ending 5 February 2027), record:
  - charges SHEIN £19.76 and £18.27 (8 Nov), UNIQLO £14.90 (18 Nov), SHEIN £1.36 (24 Nov), Sonic Dental £58.95 (25 Nov);
  - Wayfair £192.99 (27 Nov) as a 0% offer, and its £192.99 refund (4 Dec) applied as suggested (to Wayfair);
  - SHEIN refunds of £18.27 (8 Nov) and £11.92 (9 Nov), applied as suggested (to Backmarket);
  - payments of £78.01 (17 Nov) and £5.00 (30 Nov).

  Then Backmarket and Wayfair show Paid off and Robert Dyas owes £97.94. The November statement shows required £5.00, paid £83.01, Paid. The December statement shows standard balance £113.24, statement balance £211.18, minimum £5.00 (Estimated), required £113.24, due 30 December.

### F06. Pot Withdrawals on Tracked Cards

Changed on 2026-12-29: payments no longer record investment withdrawals. 02 becomes "the £113.24 payment lowers Barclays by £113.24"; 04 keeps only the "from Pots" part; 05, 06, 07 and 10 apply only to entries that already exist, which are removed and never written again; 11 and 12 no longer apply.

- [x] **P74-F06-pot-withdrawals-01** The pot withdrawal form offers tracked cards, a tracked card's screen has "Withdraw from pots", and the withdrawal is saved on the chosen statement with no "0% offer" option.
- [x] **P74-F06-pot-withdrawals-02** With a £113.24 statement that includes £30.84 of pot withdrawals, a £113.24 payment from Barclays on 30 December 2026 lowers Barclays by £82.40, records £30.84 from the pots into Barclays on that date, and leaves the pot's balance unchanged. An untracked card with the same records, marked paid, gives the same bank balance and category totals.
- [x] **P74-F06-pot-withdrawals-03** After that payment "from Pots" is 0.00 under Total owed and on the Accounts page, for that and every later month.
- [x] **P74-F06-pot-withdrawals-04** A £50.00 payment towards that statement records nothing from the pots and "from Pots" stays £30.84. A later £63.24 payment from Chase records the £30.84 into Chase on its date.
- [x] **P74-F06-pot-withdrawals-05** Deleting the covering payment, or lowering it so the statement still owes money, removes the recorded investment withdrawal; changing its bank or date changes it to match.
- [x] **P74-F06-pot-withdrawals-06** A purchase dated after the payment, on the same still-open statement, leaves the recorded investment withdrawal in place.
- [x] **P74-F06-pot-withdrawals-07** A statement completed by a refund records nothing until the next payment on the card, which records its withdrawals.
- [x] **P74-F06-pot-withdrawals-08** A paid withdrawal can have its description and category changed; changing anything else, deleting it or moving its charge is rejected with the F06 message.
- [x] **P74-F06-pot-withdrawals-09** Tracking can be turned on for a card with pot withdrawals on unpaid statements, and the next payment that covers one records its investment withdrawal.
- [x] **P74-F06-pot-withdrawals-10** A statement marked paid before tracking started keeps its recorded investment withdrawals. Unmarking it removes them, and the payment that covers it records them again.
- [x] **P74-F06-pot-withdrawals-11** A pot withdrawal that was already on a tracked card before this feature is recorded by the payment that covers it. If it was paid before this feature shipped, the next payment, charge, refund or withdrawal saved on the card records it with the original payment's bank and date.
- [x] **P74-F06-pot-withdrawals-12** Untracked cards still record investment withdrawals only when a statement is marked paid or settled.

### Cross-Feature Integration
- [x] The tracking setting from F02 controls whether the F03 "Record payment" action and minimum payment rule appear on a card.
- [x] The F01 closing day gives each statement's closing date that F03 uses for statement balances and the payment order.
- [x] A 0% offer charge from F02 (amount, purchase date, end date) is owed through its offer in F03's payment order, not through its statement.
- [x] A refund application from F05 reduces its targets in F03 on the refund date; the part left not applied reduces none of F03's statements or offers.
- [x] The F01 due days give each statement's due date in F03, and a typed due date replaces it there and in F04.
- [x] The F03 statement and offer figures are the ones shown in the F04 panel and the payment-due banner, with the same amounts and statuses.
- [x] The payment that covers a statement in F03's payment order, refund applications from F05 included, is the one that records its pot withdrawals in F06.
