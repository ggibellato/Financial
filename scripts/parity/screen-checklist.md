# Parity screen checklist

Compare the screens of two builds side by side, for changes that must not alter what they show.

Run `.\scripts\parity\Invoke-Parity.ps1 -Step All -LiveCopy <copy> -KeepRunning`, then open
http://localhost:5291 (**before**) and http://localhost:5292 (**after**). Months:

- **M1:** the current month
- **M2:** the last complete month
- **M3:** one month from 2024

A row passes only when every value matches to the penny. When done, stop both APIs with the `Stop-Process` line
the script printed.

The rows that read Reserva, Controle Mãe or Monthly's Credit Card expenses tab on the before side need
`-BaselineTag p60-deployed-f12` or an earlier deploy: `p60-deployed-f13`, the default, no longer has them. A live file with a
Savings account probably can't be loaded by those versions, and then these rows can't be run (see the [README](README.md)).

## Before against after

| Before | After | Month | Must be the same |
|---|---|---|---|
| Monthly | Accounts → Accounts tab | M1, M2, M3 | Each bank's balance and round-up total, and the sum |
| Monthly | Each card's Statements tab | M1, M2, M3 | Each card's outstanding and paid status; the cards' total |
| Monthly's Credit Card expenses tab | Each card's Transactions tab for that statement month | M1, M2, M3 | Unpaid card charges, count and total |
| Monthly | Accounts → Summary tab | M1, M2, M3 | Category totals and their sum |
| Monthly | Accounts → Summary tab | M1, M2, M3 | Income per source (net and gross) and total incoming |
| Monthly | Accounts → Tithe tab | M1, M2, M3 | Tithe calculated, balance and carry-forward |
| Monthly's card statements | Each card's Statements tab and header | M1, M2 | Outstanding (To pay), accumulated outstanding (Total owed in the header) and paid status. With no statement in the month, the after side shows 0.00 and Nothing due, with no Pay button |
| Reserva | Reserva's Pots tab | — | Each pot's balance and the total |
| Reserva | Reserva's Transactions tab | M1, M2 | The month's movements, count and total |
| Controle Mãe | Mãe screen header | — | BRL and GBP totals |
| Controle Mãe | Mãe screen's Transactions | M3, and a 2022 month with pound entries | Each BRL and GBP value. After, the paid value is in its own currency and the other is Converted; the 5 pound entries show in GBP, which Controle Mãe doesn't show |
| Annual summary | Annual summary | Current year, 2024 | Category totals (annual, average), income summary, result |
| Annual summary | Annual summary | Current year | Investment annual result: monthly net position and full-year change |
| Investment snapshots | Investment snapshots | M1, M2 | Suggested and current value per account; accounts not updated, and why |

## After only

| Id | Screen | Month | Check |
|---|---|---|---|
| B1 | Bank | M1, M2, M3 | The Barclays header balance equals the Accounts tab's for the month |
| B2 | Bank | M1, M2, M3 | The Barclays grid has every expense, income, transfer and adjustment that the before side's Monthly shows for it, with the same amounts and round-ups in their own column |
| B3 | Bank | No records | The grid shows "No transactions in <Month Year>" |
| C1 | Card | M1, M2 | The Statements tab's total and status equal the before side's Monthly card statements (outstanding when unpaid) |
| C2 | Card | M1, M2 | The Transactions tab lists the same charges as the before side's Monthly for that statement month |
| C3 | Card | No charges | The grid shows "No transactions in <Month Year>" |
| C5 | Card | M1, M2 | The header's "<Month yyyy> statement" equals the Statements tab's To pay or paid amount (cards that don't track part payments); "Total owed" equals Monthly's accumulated outstanding |
| P1 | Pots | M1 | Each pot's balance and the total equal the before side's Reserva |
| P2 | Pots | M1, M2 | The Transactions tab lists the same movements as the before side's Reserva, count and total |
| P3 | Pots | No movements | The Transactions tab shows "No transactions in <Month Year>" |
| T1 | All transactions | M1, M2, M3 | Filtered to one category, Spend equals that category's total |
| T2 | All transactions | M1, M3 | Filtered to one account, the rows equal that account's Transactions tab, except a bank's old settled card charges, which appear only on their card |
| S1 | Accounts page | M1 | The Settlement grid's "Mãe owes you" amounts equal the before side's Controle Mãe totals |
| S2 | Accounts page (after side's copy only) | M1 | Admin → Accounts → New account → Settlement → GBP, "Samuel": the Accounts page lists "Samuel · Settled". Delete it afterwards |
| S4 | Mãe | M1, M3 | The header's "Mãe owes you" amounts equal the before side's Controle Mãe totals, in both months alike |
| S5 | Mãe | M3, and a 2022 month with pound entries | Transactions list the same entries as Controle Mãe, each in its own currency, Converted "—" where Controle Mãe shows no value |
| S6 | All transactions | M1, M3 | Filtered to Mãe: one row per entry in its own currency, footer totals per currency; Spend unchanged for every category |
| S8 | Mãe (after side's copy only) | M1 | Settle → BRL pre-fills paid by Mãe, both totals and the rate. Save settlement → "Both totals become zero." → header "Settled", Settle disabled with "Nothing to settle." |
| N1 | Card → Statements (after side's copy only) | M1 | Amex, set the due date of one statement: the column and Settings → Integrations show that date. Clearing the next statement's due date leaves the first |
| N2 | Landing and Accounts tabs | M1, M3 | With CashFlow last used, `/` opens Accounts, with the tabs Accounts, Summary, Income, Tithe and All transactions. Summary shows the before side's category and income figures and a Result equal to total incoming minus the category totals, with no bank or card grid. Each name opens its account at the picked month. `/cashflow/monthly?month=<M2>` opens Summary for that month |
| N3 | Menus | — | CashFlow: Accounts, Annual summary, Mensais, Investment snapshots. Admin CashFlow: Accounts, Categories, Income sources, Investment accounts, Recurring bills |
| N4 | Old links | — | `/admin/cashflow/reserve-buckets` and `/cashflow/reserva` open Reserva's Pots tab; `/cashflow/controle-mae` opens the Mãe screen; `/admin/cashflow/banks` and `/admin/cashflow/credit-cards` open Admin → Accounts, with no notice |

## Narrow and keyboard (after only, M1)

At 320 px wide, no screen scrolls horizontally and every grid stacks. On a wide screen, Tab reaches every control with visible
focus. Sort and filters exist only on a wide screen.

| Id | Screen | Tab reaches |
|---|---|---|
| B4, C4, P4 | Bank; both card tabs; both pots tabs | Only the 320 px check |
| T3 | All transactions | Every sort button, filter, link and Clear filters |
| S3 | Accounts page, Settlement grid | The sort buttons. The Mãe account is in the account picker under Settlement |
| S7 | Mãe | The picker, month, Add entry, Settle, the row actions and every form field |
| N5 | Accounts page, every tab | Wide: the month picker, tabs, sort buttons, filters and row links. At 320 px: the month picker, tabs and row links |
| N6 | Card → Statements, due-date form open | Due date, the field, Save due date, Cancel and Clear due date |

The feature that builds an account screen adds its rows here.
