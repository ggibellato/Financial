# Savings Account Expenses

## 1. Executive Summary

Savings Account Expenses lets the user record an **expense paid directly from a Savings account** (P64), with a category, exactly as a bank expense is recorded today.

Today a Savings account can only send and receive transfers, take pay-ins and pay-outs, earn interest and have its balance adjusted. Money that leaves a Savings account for a purpose (personal spending, or a payment into Trading 212) has no honest record: it has to go through a transfer to a bank first, or be logged as a pay-out that counts in no category.

The feature gives Savings accounts the same **Add expense** action and the same rules a bank uses: any active category, including investment categories, the same tithe rules and the same category, Monthly and investment totals. Transfers stay as they are, with no category: a transfer moves money between the user's own accounts, and an expense is money leaving cash flow for a purpose. That line is what keeps a plain account-to-account transfer distinct from a payment made to invest.

## 2. Problem and Opportunity

### The Problem

**Money leaving a Savings account for a purpose can't be categorised**
- A Savings account has no `HasCategories` capability, so it can't be an expense's payment source, and its screen has no Add expense action.
- Paying Trading 212 straight from a Savings account must today be recorded as two entries (a transfer to a bank, then an investment expense from the bank) even when the bank never handled the money.
- Spending straight from a Savings account can only be a pay-out (P67), which counts in no category, Monthly total or tithe base.

**The intent of a movement isn't visible**
- Example: £15.45 moved from Barclays Rainy Day Save to the Barclays bank account (a plain transfer), then from the Barclays bank account to Trading 212 (an investment). The second step is already an expense with an investment category. The same payment made from the Save account directly has no matching record.

### The Opportunity

- **Savings pays expenses like a bank:** add the `HasCategories` capability to the Savings template. Expense rules, totals and the tithe base already key off the expense's category, so a Savings expense counts everywhere a bank expense does, with no new transaction type.
- **Keep transfers plain:** the category on an expense is the distinction between "moved between my accounts" and "spent" or "invested". No category on transfers, so no double counting.

## 3. Target Audience

### Primary Users

**Household finance owner (single user)**
- Manages several UK Savings accounts (Barclays Rainy Day Save, Chase Save, round-up savers) alongside bank accounts
- Sometimes pays Trading 212 or spends directly from a Savings account
- Wants category, investment and tithe figures to include every purposeful outgoing, whatever account it left from

## 4. Objectives

### Product Objectives
- **Record** expenses paid from a Savings account, with any active category
- **Count** them exactly as bank expenses count: category totals, Monthly, investment totals and the tithe base
- **Keep** transfers uncategorised, so the transfer/expense distinction stays the only one

### Success Metrics

| Objective | Metric | Measurement |
|---|---|---|
| Record | An expense can be created, edited and deleted with a Savings account as its payment source, and the account's balance follows from its date | Domain, Application, API and web tests |
| Count | A Savings expense of £15.45 in an investment category raises that month's investment and category totals by £15.45, exactly as the same expense paid from a bank does, in 100% of tested cases | Application tests |
| Keep | Transfer requests and responses have no category field after this change | OpenAPI snapshot test |

## 5. User Stories

### F01. Savings Accounts Pay Expenses
- As the user, I want to record an expense paid from a Savings account so that its balance matches the bank
- As the user, I want to give that expense any active category, including an investment one, so that spending and investing are told apart
- As the user, I want a Savings expense counted in category, Monthly, investment and tithe figures like a bank expense so that those figures are complete
- As the user, I want to edit and delete a Savings expense like any other expense so that I can correct mistakes

### F02. Savings Expenses in the Web App
- As the user, I want an **Add expense** action on a Savings account screen so that recording one is the same short form I use on a bank
- As the user, I want the expense form to keep the Savings account as "Paid from" without round-up or cashback so that a Savings expense can't be saved against the wrong account
- As the user, I want Savings expenses listed in the account's transactions, the month's transactions and All transactions so that I see them with everything else

## 6. Functionalities

### F01. Savings Accounts Pay Expenses

**Provides:**
- The Savings account as an allowed expense payment source and its `AddExpense` action (used by F02)

**Capabilities:**
- **Template:** the Savings template gains the `HasCategories` capability. Capabilities are derived from the template in code, so every existing Savings account gains it with no data file change and no data file version change.
- **Payment source:** an expense whose payment source is an active GBP Savings account is accepted, with the same fields and rules as a bank expense: date, description, value, any active category, `CountsAsTithe` and reporting month.
- **Round-up only accounts (P66):** a Round-up only Savings account can pay expenses too, since money going out of it is allowed.
- **Not offered on Savings:**
  - Round-up and cashback: a Savings account has neither `SupportsRoundUp` nor `SupportsCashback`, so a Savings expense carries neither and none is suggested. A round-up or cashback amount sent for one is refused.
  - Bank-only payments: a Savings account can't settle a card charge, pay a card statement or settle its pot withdrawals, pay a recurring bill, fund a pot deposit or pay a pot withdrawal. Recurring bills already resolve the payer among `CanPayBills` accounts; the other paths checked only that the account could pay (`HasCategories`), so they gain a new check that the payer has `CanPayBills`, which Savings doesn't have.
- **Balance:** a Savings expense lowers the account's balance by its value from its date. Balances, the Accounts tab and the Savings snapshot suggestion (P64, prior-month-end balance) follow, because they already read every entry's contribution.
- **Totals:** a Savings expense counts in category totals, the Monthly view, investment totals (when its category is an investment category) and the tithe base (per `CountsAsTithe`), exactly as a bank expense does. Interest rules (P64) are unchanged.
- **Allowed actions:** Savings accounts gain `AddExpense`, through the existing `Account.CanPay` rule. Inactive accounts have no actions, as today.
- **Transfers:** unchanged. A transfer has no category, and nothing about transfers changes.
- **Contract:** the account templates response lists `HasCategories` for Savings. No endpoint is added; the OpenAPI snapshot changes only if a description changes, and the generated web types are regenerated if it does.

**Error Handling:**
- An inactive Savings account as payment source: 400 with the existing inactive-account message, nothing saved.
- A round-up amount on a Savings expense: 400 with the existing message for a payment source without round-up, nothing saved.
- A cashback amount on a Savings expense: 400 "Cashback only applies to an expense paid from a bank with cashback on.", nothing saved.
- A Savings account offered to pay a card statement, settle a statement's pot withdrawals, fund a pot deposit or pay a pot withdrawal: 400 "{account} can only pay expenses; choose a bank.", nothing saved. A recurring bill paid from it keeps the existing 400 "Payment source '{id}' is not recognized."

### F02. Savings Expenses in the Web App

**Consumes:**
- F01: the Savings account as an allowed payment source and its `AddExpense` action

**Capabilities:**
- **Action:** **Add expense** on Savings account screens, shown as the server allows (the existing `AddExpense` action), opening the existing expense form with the Savings account locked as "Paid from".
- **Paid from:** the expense form only opens on an account screen, and on a Bank or Savings screen it always locks "Paid from" to that account, for a new expense and for an edit opened from a row. So no "Paid from" list needs Savings accounts, and the web app needs no code change for them. Expenses listed in All transactions are edited the same way, from the row. The bill-payment, statement-payment and pot pickers stay limited to `CanPayBills` accounts.
- **Form:** unchanged fields and behaviour; the round-up and cashback fields stay hidden when the payment source is a Savings account, as they are for a bank with those settings off.
- **Rows:** Savings expenses appear in the Savings account's transactions, the month's transactions (P60 F16) and All transactions with the same kind label, category, signed amount and Edit/Delete actions as bank expenses.
- Every touched view follows `docs/rules/ui.md` and `docs/ui/review-checklist.md`.

## 7. Out of Scope

- Categories on transfers, labelling or counted
- A separate "investment transfer" transaction type; an investment is an expense with an investment category
- Recurring bill payments, card statement payments, card charge settlement and pot withdrawals from a Savings account
- Round-up and cashback on Savings expenses
- Expenses from Pots, Settlement or Credit card accounts beyond what exists today
- Converting existing transfers or pay-outs into Savings expenses

## 8. Dependency Graph

| # | Feature | Priority | Dependencies |
|---|---------|----------|--------------|
| F01 | Savings Accounts Pay Expenses | 1 | None |
| F02 | Savings Expenses in the Web App | 1 | F01 |

### Execution Waves
Features within the same wave can be built in parallel. A wave starts only after every feature in earlier waves is complete.

- **Wave 1**: F01
- **Wave 2**: F02

### Planned pull requests
1. This PRD.
2. Backend: F01.
3. Web: F02.

If the backend or web PR goes over the PR size limit in `docs/rules/design.md`, the spec splits it, and every part still leaves `main` deployable.

### Priority levels
- **1** = Essential — the product doesn't work without it
- **2** = Important — adds significant value
- **3** = Desirable — an incremental improvement

```mermaid
graph TD
  F01[Savings pays] --> F02[Web]
```

## 9. Acceptance Criteria

### F01. Savings Accounts Pay Expenses
- [ ] **P70-F01-savings-expenses-01** An expense can be created, edited and deleted with an active Savings account (including a Round-up only one) as its payment source, and the account's balance follows from its date
- [ ] **P70-F01-savings-expenses-02** A Savings expense in an investment category counts in that month's investment and category totals, the Monthly view and the tithe base (per `CountsAsTithe`) by the same amount as the same expense paid from a bank
- [ ] **P70-F01-savings-expenses-03** A round-up or cashback amount on a Savings expense, or an inactive Savings account as payment source, is refused with 400 and nothing is saved
- [ ] **P70-F01-savings-expenses-04** A Savings account is refused for card charge settlement, statement payment, recurring bill payment, pot deposit funding and pot withdrawal
- [ ] **P70-F01-savings-expenses-05** Savings accounts allow `AddExpense`, and the account templates response lists `HasCategories` for Savings
- [ ] **P70-F01-savings-expenses-06** An existing data file loads and saves unchanged; transfers have no category field; the OpenAPI snapshot and generated web types freshness tests pass

### F02. Savings Expenses in the Web App
- [ ] **P70-F02-savings-expenses-web-01** A Savings account screen shows Add expense as the server allows, opening the expense form with the account locked as Paid from
- [ ] **P70-F02-savings-expenses-web-02** The expense form on a Savings screen keeps the account locked as Paid from and hides round-up and cashback; bill, statement and pot pickers don't list Savings accounts
- [ ] **P70-F02-savings-expenses-web-03** Savings expenses appear in the account's transactions, the month's transactions and All transactions with category and signed amount, and can be edited and deleted there
- [ ] **P70-F02-savings-expenses-web-04** Every touched view passes `docs/ui/review-checklist.md`

### Cross-Feature Integration
- [ ] **P70-CF-cross-feature-01** A £15.45 Trading 212 payment recorded from the Barclays Rainy Day Save screen (F02) with an investment category is saved with that Savings account as payment source (F01), lowers its balance by £15.45 and raises the month's investment total by £15.45
