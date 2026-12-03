# Shared Default Date and Month

## 1. Executive Summary

Shared Default Date and Month makes every create form in an area open on the same date, and keeps the CashFlow month the user picked while they move between accounts and pages. There is one remembered date for CashFlow, one remembered date for Investment, and one remembered month for CashFlow. Investment and CashFlow never share a value.

Today each form remembers its own last-used date under its own key: an expense saved on 14 November does nothing for the income form, which still opens on its own last date or on today. The month on the account screen and the Accounts overview only lives in the address bar, so the side menu's Accounts link, "Go to Accounts" and the start-page redirect all go back to the current month. Investment snapshots keeps its month in page state and resets every time the page is left.

The change is web only (`Financial.Web`). The remembered values live in the browser tab's session storage, as the per-form dates do today. No API, Domain or data file changes.

## 2. Problem and Opportunity

### The Problem

**Each form opens on a different date**
- Nine CashFlow forms keep nine separate last-used dates (`expense.date`, `income.date`, `transfer.date`, `balanceAdjustment.date`, `externalPayment.date`, `payRecurringBill.date`, `potDeposit.date`, `potWithdrawal.date`, `settlementEntry.date`).
- Three Investment forms keep three more (`investmentTransaction.date`, `investmentCredit.date`, `priceHistory.date`).
- Entering a batch of transactions from one statement means correcting the date in every form type the first time it is used.
- A date left on today by mistake files the transaction in the wrong month, which changes balances, category totals and the tithe base.

**The CashFlow month resets when moving around**
- The side menu's Accounts link, "Go to Accounts" and the start-page redirect open without `?month=`, so the view falls back to the current month.
- Investment snapshots holds its month in page state and opens on the current month every time.
- Reviewing October in December means picking October again after every jump between pages.

### The Opportunity

- **One date per area:** every CashFlow create form reads and writes one CashFlow date; every Investment create form reads and writes one Investment date. Save an expense on 14 November and the income, transfer and pot forms open on 14 November too.
- **One month for CashFlow:** every CashFlow month view remembers the month it shows, and any CashFlow month view opened without a month in its address uses the remembered one. A month in the address still wins, so links and bookmarks keep working.
- **No mixing:** Investment and CashFlow keep separate values, so a date picked for a share purchase never moves a bank expense.

## 3. Target Audience

### Primary Users

**Household finance owner (single user)**
- Enters transactions in batches from a bank or card statement, often for a past month
- Moves between several CashFlow accounts while reviewing one month
- Records Investment transactions, credits and prices in batches from a broker statement

## 4. Objectives

### Product Objectives
- **Share** one remembered create-form date across all CashFlow forms, and one across all Investment forms
- **Keep** the CashFlow month across accounts and CashFlow pages for the browser tab's lifetime
- **Separate** Investment from CashFlow: no value written by one area is read by the other
- **Preserve** the dates that have their own meaning (balance start date, statement payment date, today-only entries)

### Success Metrics

| Objective | Metric | Measurement |
|---|---|---|
| Share | After saving any one of the 10 CashFlow create forms dated 14 Nov 2026 while viewing November 2026, each of the other 9 opens on 14 Nov 2026 in 100% of tested cases | Web hook tests |
| Share | After saving any one of the 3 Investment forms dated 14 Nov 2026, each of the other 2 opens on 14 Nov 2026 | Web hook tests |
| Keep | With October 2026 picked on one account, opening another account, the Accounts overview (via the side menu) and Investment snapshots all show October 2026, with 0 extra month picks | Web tests + one Playwright spec |
| Separate | Saving an Investment transaction never changes the CashFlow date, and vice versa | Web hook tests |
| Preserve | The 5 listed exceptions open on the same date they do today | Existing tests stay green unchanged |

## 5. User Stories

### F01. Shared CashFlow Form Date
- As the user, I want every CashFlow create form to open on the date I last saved in any CashFlow form so that I don't re-enter the date for each transaction type
- As the user, I want a form opened while viewing another month to default inside that month so that a transaction isn't filed in the wrong month
- As the user, I want a cancelled form to leave the remembered date alone so that an abandoned entry doesn't move my default

### F02. Shared Investment Form Date
- As the user, I want the Investment transaction, credit and price-history forms to open on the date I last saved in any of them so that a broker statement can be entered in one pass
- As the user, I want the Investment date to stay the same when I select another holding so that switching holdings doesn't reset it

### F03. Remembered CashFlow Month
- As the user, I want the month I pick on one account to stay when I open another account so that I can review one month across accounts
- As the user, I want the side menu's Accounts link to open on the month I was viewing so that I don't pick it again
- As the user, I want Investment snapshots to open on the same month so that the snapshot I enter matches the month I'm reviewing
- As the user, I want a link that names a month to open on that month so that links and bookmarks still work

## 6. Functionalities

### F01. Shared CashFlow Form Date

**Capabilities:**
- One session-storage value, `financial.createFormDefault.cashflow.date` (ISO `yyyy-MM-dd`), replaces the 9 per-form CashFlow date keys.
- Forms that read and write it: Add expense (bank, card, Savings), Add income, Transfer, Adjust balance, External payment (Settlement), Pay recurring bill, Pot deposit, Pot withdrawal, Settlement entry, Card credit refund.
- Default date on open keeps today's viewed-month rule, applied to the shared value:
  1. If the shared date falls in the viewed month, use it.
  2. Otherwise, if the viewed month is the current month or later, use today.
  3. Otherwise use the last day of the viewed month.
  4. Forms opened with no viewed month use the shared date, or today when there is none.
- Forms that do not accept future dates (Card credit refund, refund expenses, Settlement entries that don't accept future dates) cap the default at today, as they do now.
- The shared date is written only on a successful save, with the saved date. Cancelling, closing or a failed save leaves it unchanged.
- Saving a date in another month does not change the viewed month.
- The other remembered defaults stay per form and unchanged: payment source, category, bank, income source, transfer counterpart, Mensais area.
- Old per-form keys are no longer read or written. No migration: session storage ends with the tab.
- Unchanged exceptions: account balance start date (today, not after today), card statement payment date (today), UK bill expense prompt from Mensais (today).

**Experience:**
- Viewing November 2026, the user saves an expense dated 14 Nov 2026. Opening Add income shows 14 Nov 2026; opening Transfer shows 14 Nov 2026.
- Switching the account screen to October 2026 and opening Add expense shows 31 Oct 2026 (past month, shared date outside it). After saving on 20 Oct 2026, every CashFlow form opened in October shows 20 Oct 2026.
- An edit form always shows the edited transaction's own date and never writes the shared date.
- The date field stays editable; validation messages are unchanged.

**Error Handling:**
- Session storage unavailable (private mode, quota): forms fall back to the viewed-month rule with no shared date, and saving still succeeds; no message is shown.
- A stored value that is not a valid ISO date is ignored and treated as absent.
- Save fails on the server: the form stays open with its error, and the shared date is not written.

### F02. Shared Investment Form Date

**Capabilities:**
- One session-storage value, `financial.createFormDefault.investment.date` (ISO `yyyy-MM-dd`), replaces `investmentTransaction.date`, `investmentCredit.date` and `priceHistory.date`.
- Forms that read and write it: Add transaction, Add credit, Add price history entry (price mode).
- Default on open: the shared date, or today when there is none. Investment has no month picker, so no viewed-month rule.
- Written only on a successful create, with the saved date.
- Selecting another holding, broker or portfolio in the tree keeps the shared date.
- Unchanged exceptions: price-history balance mode (today), corporate action effective date (today).
- The remembered transaction type and credit type stay per form.
- No CashFlow form reads this value, and no Investment form reads the CashFlow date.

**Experience:**
- The user saves a Buy on 14 Nov 2026 for one share, selects another share and opens Add credit: the date is 14 Nov 2026. Opening Add price history in price mode also shows 14 Nov 2026.
- Opening a CashFlow expense afterwards is unaffected by the Investment date.

**Error Handling:**
- Session storage unavailable: forms open on today and saving still succeeds.
- A stored value that is not a valid ISO date is ignored.
- Save fails: the form stays open with its error and the shared date is not written.

### F03. Remembered CashFlow Month

**Capabilities:**
- One session-storage value, `financial.cashflow.month` (`yyyy-MM`).
- CashFlow month views: Account screen (`/cashflow/accounts/:accountId`), Accounts overview (`/cashflow/accounts`, every tab, including the Tithe tab's month buttons) and Investment snapshots (`/cashflow/investment-snapshots`).
- Whenever one of these views shows a valid month, from its picker or from a `?month=` in the address, that month is written as the remembered month.
- Opening one of these views with no `?month=`, or an invalid one, uses the remembered month; when there is none, the current month, as today. The account screen and Accounts overview put the chosen month into the address (replace, no new history entry), as the account screen already does.
- A valid `?month=` always wins over the remembered month.
- The account selector, account links on the overview and the Monthly grid's account links keep passing the month as they do now.
- The month guard for unsaved changes on the account screen is unchanged: the month only changes (and is only remembered) once the user confirms leaving.
- Saving a form never changes the remembered month (F01).
- Annual summary, Mensais and Investment pages do not read or write it.

**Experience:**
- On Barclays the user picks October 2026, opens Chase from the account selector (October 2026), then clicks Accounts in the side menu: the overview shows October 2026, and the address reads `?month=2026-10`.
- Opening Investment snapshots shows October 2026. Picking September 2026 there and returning to Accounts shows September 2026.
- Opening a bookmark to `/cashflow/accounts/<id>?month=2026-03` shows March 2026, and March 2026 becomes the remembered month.
- A new browser tab starts on the current month.

**Error Handling:**
- Session storage unavailable: views fall back to the current month, as today.
- A stored value that is not a valid `yyyy-MM` is ignored.

## 7. Out of Scope

**Sharing between areas**
- One date or month shared between Investment and CashFlow.

**Persistence**
- Remembering dates or months across browser tabs or restarts (local storage or server-side preferences).

**Other pages and fields**
- Annual summary year, Mensais, Investment period filters (`selectedFilter`) and Dashboard periods.
- The listed exceptions: balance start date, card statement payment date, UK bill expense prompt, price-history balance mode, corporate action effective date.
- Sharing payment source, category, bank or other per-form defaults across forms.

**Behaviour changes**
- Moving the viewed month to match a saved transaction's date.
- A "back to this month" shortcut on the month pickers.

## 8. Dependency Graph

| # | Feature | Priority | Dependencies |
|---|---------|----------|--------------|
| F01 | Shared CashFlow Form Date | 1 | None |
| F02 | Shared Investment Form Date | 1 | None |
| F03 | Remembered CashFlow Month | 1 | None |

### Execution Waves
Features within the same wave can be built in parallel. A wave starts only after every feature in earlier waves is complete.

- **Wave 1**: F01, F02, F03

### Priority levels
- **1** = Essential — product does not work without it
- **2** = Important — significant value addition
- **3** = Desirable — incremental improvement

```mermaid
graph TD
  F01[CashFlow date]
  F02[Investment date]
  F03[CashFlow month]
```

## 9. Acceptance Criteria

### F01. Shared CashFlow Form Date
- [x] **P71-F01-shared-cashflow-form-date-01** Each of the 10 listed CashFlow create forms, opened after another of them saved 14 Nov 2026 while viewing November 2026, opens on 14 Nov 2026
- [x] **P71-F01-shared-cashflow-form-date-02** Viewing a past month that doesn't contain the shared date, a create form opens on that month's last day
- [x] **P71-F01-shared-cashflow-form-date-03** Viewing the current or a future month that doesn't contain the shared date, a create form opens on today
- [x] **P71-F01-shared-cashflow-form-date-04** Card credit refund, refund expenses and Settlement entries that don't accept future dates never default after today
- [x] **P71-F01-shared-cashflow-form-date-05** Cancelling a form or a failed save leaves the shared date unchanged
- [x] **P71-F01-shared-cashflow-form-date-06** Saving an edit does not write the shared date
- [x] **P71-F01-shared-cashflow-form-date-07** Payment source, category, bank, income source and transfer counterpart defaults behave exactly as before
- [x] **P71-F01-shared-cashflow-form-date-08** Balance start date, card statement payment date and the UK bill expense prompt still default to today
- [x] **P71-F01-shared-cashflow-form-date-09** An invalid stored date or unavailable session storage falls back to the viewed-month rule without an error
- [x] **P71-F01-shared-cashflow-form-date-10** No source file reads or writes the 9 old per-form CashFlow date keys

### F02. Shared Investment Form Date
- [x] **P71-F02-shared-investment-form-date-01** Add transaction, Add credit and Add price history (price mode) open on the date last saved by any of them
- [x] **P71-F02-shared-investment-form-date-02** Selecting another holding keeps the shared Investment date
- [x] **P71-F02-shared-investment-form-date-03** Price-history balance mode and corporate action effective date still default to today
- [x] **P71-F02-shared-investment-form-date-04** Cancelling or a failed save leaves the shared date unchanged
- [x] **P71-F02-shared-investment-form-date-05** An invalid stored date or unavailable session storage falls back to today without an error
- [x] **P71-F02-shared-investment-form-date-06** No source file reads or writes the 3 old per-form Investment date keys

### F03. Remembered CashFlow Month
- [ ] **P71-F03-remembered-cashflow-month-01** Picking a month on one account and opening another account from the selector keeps that month
- [ ] **P71-F03-remembered-cashflow-month-02** Opening Accounts from the side menu after picking October 2026 shows October 2026, with `?month=2026-10` in the address
- [ ] **P71-F03-remembered-cashflow-month-03** Investment snapshots opens on the remembered month, and picking a month there is remembered for the account views
- [ ] **P71-F03-remembered-cashflow-month-04** A valid `?month=` in the address wins over the remembered month and becomes the remembered month
- [ ] **P71-F03-remembered-cashflow-month-05** An invalid `?month=`, an invalid stored month or unavailable session storage falls back to the current month when nothing valid is remembered
- [ ] **P71-F03-remembered-cashflow-month-06** Declining the unsaved-changes guard on the account screen leaves both the shown and the remembered month unchanged
- [ ] **P71-F03-remembered-cashflow-month-07** Saving a CashFlow form dated in another month changes neither the shown nor the remembered month
- [ ] **P71-F03-remembered-cashflow-month-08** Annual summary, Mensais and Investment pages behave exactly as before

### Cross-Feature Integration
- [ ] **P71-CF-cross-feature-01** Saving an Investment transaction leaves the CashFlow date and month unchanged, and saving a CashFlow expense leaves the Investment date unchanged
- [ ] **P71-CF-cross-feature-02** With October 2026 remembered (F03) and a shared CashFlow date of 20 Oct 2026 (F01), opening any account from the side menu and then Add expense shows 20 Oct 2026
