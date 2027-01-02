# CashFlow Accounts Generalization

> **Partly replaced (noted 2027-01-02).** F13's Monthly overview was replaced by the tabs of the Accounts page (P61). The text below is kept as it was written.

## 1. Executive Summary

CashFlow Accounts Generalization replaces the separate Bank, Credit Card, Reserva and Controle Mãe concepts in the CashFlow bounded context with one generic **Account** model. Each account is a named instance of a built-in **template** (Bank, Credit card, Pots, Settlement), and what it can do is decided only by the template's **capabilities**. Every account's balance comes from one shared calculation, moving money between accounts is one generic transfer, and an operation that touches several accounts writes **linked transactions** in one save. The design was agreed in `docs/pending/cashflow-accounts-generalization.md` (2026-10-08 to 2026-10-17); this PRD fixes its scope, slices and acceptance criteria and records every place where verifying it against the code and the live data changed a statement in that document.

The product is the single-user, self-hosted Financial tool. Its React front end (`Financial.Web`, the only front end since ADR-002) gains an **account-centred UI**: the user picks one account and does everything for it from one screen — pay a card statement from the card, transfer or pay a recurring bill from a bank, deposit to or withdraw from the Reserva pots, add an entry or settle with Mãe — instead of today's tasks spread across Monthly, Reserva, Controle Mãe and the card statement section. Overview screens about time or the whole household (Monthly summary, annual summary, Mensais, investment snapshots) stay.

The core value is one place per account, a new account from an existing template with no code, multiple Pots and Settlement accounts (the user's son's GBP account is expected soon), and a server-side summary in place of browser arithmetic — all while every balance, total and summary on the user's real data stays exactly as it is today. Nothing is deployed in the middle of a feature; a deploy may follow a feature's last stage, the first one after F05. Each stage proves parity by running its data migration chain on a fresh copy of the live data file and comparing a full figures report before and after.

**Stages.** The design document's five slices are delivered as five stages of 14 features:

| Stage | Design doc slice | Features |
|---|---|---|
| 1 — Accounts and banks | F01 | F01 Parity toolkit, F02 Account model and Bank migration, F03 Generic transfer, F04 Default group summary, F05 Bank account screen, F06 Admin accounts page |
| 2 — Credit cards | F02 | F07 Credit card template and migration, F08 Statement payment and card screen, F15 Card refunds and credit (added 2026-11-04) |
| 3 — Pots | F03 | F09 Pots template and Reserva migration, F14 Accounts page by template and card totals (added 2026-10-30), F10 Linked deposit, withdrawal and Pots screen |
| 4 — Settlement | F04 | F11 Settlement template and Mãe migration, F12 Settlement screen |
| 5 — Consolidation | F05 | F16 Month transactions view (added 2026-11-04, built before F11), F13 Consolidated navigation and retirement |

## 2. Problem and Opportunity

### The Problem

**Tasks for one account are spread across pages and levels**
- Paying a card statement happens in a section of Monthly, depositing into the pots on the Reserva page plus a manual "Reserva" expense on Monthly, and settling with Mãe on Controle Mãe.
- A Reserva deposit needs 2 separate entries today: the pot credit, then a hand-typed "Reserva" expense on the sending bank; forgetting the second understates the category total and overstates the bank balance.
- Monthly fires 12 + one-per-bank API calls (15 with today's 3 banks) and computes bank totals, card outstanding, category totals sum and income totals in the browser.

**Four balance calculations and name-based joins**
- Bank, card, pot and Mãe balances are computed by 4 different pieces of code (`BankService.ComputeBalance`, `CardStatementService`, `ReserveService` / `ReserveBucketAsOfDateResolver`, `ControleMaeService.GetTotals`).
- Bank balances are matched to banks by **name string** in the browser (`useMonthly.ts`), and category totals are grouped by category name on the server.
- The "Reserva" category is found by its exact name in the server (`Category.ReservaName`) and in the web (`withdrawalExpenseCategories.ts`); renaming it breaks withdrawals via bank.
- The card/period charge filter is copied 4 times across `CardStatementService` and `InvestmentSnapshotService`, and the copies differ (the snapshot copy includes paid charges).

**Single fixed instances**
- Mãe and Reserva are hard-wired single instances; a second Settlement account (the user's son, GBP only) cannot be created.
- A second set of pots cannot exist; the snapshot source "sum of reserve buckets" adds every bucket there is.

**Writes and records that hide what happened**
- Paying a statement rewrites every charge (re-points it to the bank and re-dates it to today) instead of recording a payment.
- Card statements are created inside a GET request.
- Deleting a manual pot deposit finds its siblings by matching date and description text.

### The Opportunity

- **One account screen** per account with only the actions its capabilities allow (served by the API) puts every task for that account in one place; actions that span two accounts can be started from either.
- **Linked operations** write all transactions of one action in one save (a deposit writes its bank expense(s) and pot credits together; a statement payment is one bank → card transfer), so nothing is typed twice and editing or deleting the operation changes all its parts.
- **One balance calculation and Id-based references** remove the 4 calculations, the name joins and the fixed-name Reserva lookup; a Pots account carries its own category setting.
- **Templates and capabilities** make a new bank, card, Pots or Settlement account a data entry in Admin → Accounts, with no code.
- **One server-side summary query** for the default account group replaces the browser arithmetic on Monthly.
- **A parity toolkit** proves, on the user's real data, that every figure is unchanged at every stage.

## 3. Target Audience

### Primary Users

**Household finance owner (single user)**
- Records daily expenses, incomes, card charges, transfers, Reserva deposits and withdrawals and Mãe entries across UK banks (Barclays, Chase, Trading 212 cash), 5 credit cards (2 Barclays, Chase, BA Amex, PayPal) and a BRL/GBP running balance with their mother.
- Wants each account's tasks in one place, and wants to add a new account (e.g. a GBP Settlement account with their son) without waiting for code.
- Relies on the balances, category totals, tithe and annual summaries being exactly right; brings copies of the live data file to validate each stage before each deploy.

## 4. Objectives

### Product Objectives

1. **Preserve** every figure the user sees today, on the real data, through the whole migration chain.
2. **Enable** a new account from any built-in template with no code change.
3. **Centralise** every per-account task on one account screen.
4. **Unify** balance computation and account references into one calculation and Id-based links.
5. **Replace** browser-side summary arithmetic with one server-side summary query.

### Success Metrics

| Objective | Metric | Measurement condition |
|---|---|---|
| Preserve figures | 0 differences in the figures report, for every month in the data | Parity run on the latest live copy, through every migration step the copy still needs (up to V5), before each deploy |
| Preserve figures | 0 differences at the end of each of the 13 features | Parity run on the latest live copy available when the feature finishes |
| No-code accounts | 4 of 4 templates create a working account through Admin → Accounts with 0 code changes | Manual check after F11: create one account per template, see it in the account list and use one action on it |
| Centralise tasks | 14 of 14 per-account tasks reachable from the account screen (bank: add expense, add income, transfer, pay recurring bill, reconcile; card: add charge, pay statement, move charge, unmark paid; Pots: deposit, withdraw, manage pots; Settlement: add entry, settle) | Task checklist ticked before F13 retires the old pages |
| Unify | 4 old balance calculations deleted; 0 template-name checks in production code | Code review at F12; architecture test green |
| Unify | 0 name-string joins between balances, accounts and the Reserva category | Grep at F13 of `useMonthly.ts`, `withdrawalExpenseCategories.ts` and production code: no name-string join left in them, and no `Category.ReservaName` or `RESERVA_CATEGORY_NAME` (the files stay: Monthly's overview and pot withdrawals use them) |
| Server summary | Monthly summary area served by 1 call; 0 browser-side sums of balances, outstanding, category totals or income totals | F04 code review and network panel check (bank balances, round-ups, category and income totals); F07 for card outstanding |

## 5. User Stories

### F01. Parity Toolkit
- As the user, I want to give a copy of my live `data-cashflow.json` to one command and get a report of every figure from today's released version, so that I have a baseline to compare against
- As the user, I want one command that migrates a second copy and exports the same report from the feature branch, so that I can compare like with like
- As the user, I want a compare command that lists every figure that differs and fails when any does, so that a difference cannot go unnoticed
- As the user, I want a short screen checklist and both versions running side by side, so that I can confirm the screens show the same values
- As the system, I want the toolkit to refuse the live data file and the live port 8080, so that a parity run can never change the live system

### F02. Account Model and Bank Migration
- As the system, I want banks to become accounts made from the Bank template, keeping their Ids, so that every existing reference keeps working
- As the system, I want one balance calculation for every account, honouring the bank's balance start date, so that balances stay exactly as today
- As the user, I want a `migrate` command that upgrades a copy of my data file to the new format, so that I can validate each stage and run the same command at deploy
- As the system, I want the API to refuse to start on a data file older than it expects, so that a deploy that forgot to migrate fails clearly instead of misreading data
- As the user, I want today's Monthly, bank and transfer screens to keep working unchanged, so that nothing breaks while the new screens are built

### F03. Generic Account-to-Account Transfer
- As the user, I want to transfer between any two accounts the pair rules allow, so that one mechanism covers every move between accounts
- As the user, I want to record both amounts when the accounts have different currencies, so that each side shows its real value
- As the user, I want to start a transfer from the sending or the receiving account, so that I can record it from wherever I am

### F04. Default Account Group and Summary Query
- As the user, I want the default group to reproduce today's main figures (banks and cards), so that Monthly shows the same numbers from one server call
- As the user, I want group totals per currency, never silently converted, so that totals are unambiguous
- As the user, I want a new bank or card to join the default group automatically, so that I never have to maintain the group by hand

### F05. Bank Account Screen
- As the user, I want an Accounts page listing my accounts with their balances, so that I can open any account from one place
- As the user, I want to switch accounts with a picker on the account screen, so that I move between accounts without leaving it
- As the user, I want a bank's header to show its name, template and balance for the selected month, so that I see where it stands
- As the user, I want every transaction that touched the bank in the month in one list, so that I can review it without visiting other pages
- As the user, I want to add an expense or income, transfer, pay a recurring bill or reconcile from the bank's screen, so that the bank's tasks are in one place
- As the user, I want to edit and delete the bank's transactions from the list, so that I can correct mistakes where I see them

### F06. Admin Accounts Page
- As the user, I want to create an account by choosing a template, name and currency, so that a new account needs no code
- As the user, I want to edit an account's name and template-specific settings, and deactivate or delete it, so that I can maintain my accounts in one admin page

### F07. Credit Card Template and Card Migration
- As the system, I want credit cards to become accounts made from the Credit card template, keeping their Ids, so that charges, statements, snapshot sources and calendar events keep working
- As the system, I want one charge filter for a card and statement month that keeps today's paid/unpaid behaviour per use, so that statements and snapshot suggestions stay identical
- As the user, I want my cards to appear in the default group like today, so that the main figures are unchanged

### F08. Statement Payment and Card Screen
- As the user, I want paying a statement to record one bank → card payment for the statement total, so that my charges keep their own dates and categories
- As the user, I want to pay a statement from the card or from the bank, so that I can do it from wherever I am
- As the user, I want the card's Statements tab to show each statement's total and status, so that I know what is owed and what is paid
- As the user, I want to move an unpaid charge to a later statement from the card screen, so that Pay-in-4 and late postings land in the right month
- As the user, I want to unmark a statement I paid by mistake, so that I can fix a payment from the wrong bank
- As the user, I want the bank to show one "card payment" line that opens the statement, so that the bank list stays readable

### F09. Pots Template and Reserva Migration
- As the system, I want the Reserva buckets to become pots inside a "Reserva" Pots account, keeping their Ids, so that all movements and balances stay identical
- As the user, I want each Pots account to have its own category setting, so that renaming the "Reserva" category never breaks deposits or withdrawals
- As the user, I want the investment snapshot "pots total" source to name a specific Pots account, so that a second Pots account does not change my snapshot suggestions
- As the user, I want an income source to optionally name the Pots account its incomes split to, and to choose another Pots account or skip the split on a single income, so that a second Pots account never receives a split by accident

### F10. Linked Deposit, Withdrawal and Pots Screen
- As the user, I want an income marked split-to-reserve to write the pot credits and the bank expense in one save, so that I no longer type the "Reserva" expense by hand
- As the user, I want to fund a deposit from one or more banks, or from outside CashFlow with no bank, so that the record matches where the money came from
- As the user, I want editing or deleting the income to update or remove its whole deposit, so that the records never drift apart
- As the user, I want to withdraw from a pot, optionally through a bank, from the Pots account or from the bank, so that the bank-side expenses are written with it
- As the user, I want to see each pot's balance and the account total on the Pots tab, so that I know what is set aside
- As the user, I want to manage pots (add, rename, change split, deactivate) in one save that must total 100%, so that the split stays valid
- As the user, I want to deposit into a single pot, even an inactive one, so that a reimbursement goes back to the pot that paid

### F11. Settlement Template and Mãe Migration
- As the system, I want Controle Mãe to become a Settlement account with participants and BRL + GBP, keeping both totals exactly, so that the running balance is unchanged
- As the user, I want each entry to say who paid, explicitly, so that the balance does not depend on remembering a sign convention
- As the user, I want to create a GBP-only Settlement account for my son from Admin → Accounts, so that a second settlement needs no code

### F12. Settlement Screen
- As the user, I want the Settlement header to show the balance in each of its currencies and who owes whom, so that the debt is clear
- As the user, I want to add an entry choosing who paid and, when the account has two currencies, the currency, so that conversion uses that day's rate as today
- As the user, I want a Settle action that pre-fills an entry zeroing every total in one go, so that a settlement leaves no leftover pennies

### F13. Consolidated Navigation and Retirement
- As the user, I want Accounts to be the CashFlow entry point and Monthly to become an overview, so that entry happens only on the account screen
- As the user, I want the old Reserva, Controle Mãe and per-type admin pages removed once the account screen covers them, so that each task has exactly one place
- As the user, I want old links to land on the matching account screen, so that bookmarks still work
- As the system, I want the E2E journeys, `context.md`, README and example data updated, so that the documentation and tests describe the new model

### F14. Accounts Page by Template and Card Totals
- As the user, I want the Accounts page to show one grid per template, so that banks, cards and pots are each easy to scan
- As the user, I want each card row to show the next statement to pay and the total owed, so that I see what is due next and what I owe overall
- As the user, I want a card's account screen to show the owed balance at the end of the viewed month and the total owed now, so that changing month never hides what I owe today

### F15. Card Refunds and Credit
- As the user, I want to record a refund on a card as a positive amount, so that it lowers what I owe without typing a negative charge
- As the user, I want a credit left by refunds to lower the next statement, as the card issuer does, so that the amount to pay matches the real card
- As the user, I want to record the card issuer paying a credit back to my bank, so that both balances match the real accounts
- As the user, I want a statement for every month, and a month with nothing to pay to count as settled, so that no empty statement stays unpaid or reminds me to pay

### F16. Month Transactions View
- As the user, I want to see every transaction of a month, whatever the account, in one grid, so that I can review the month without opening each account
- As the user, I want to filter that grid by category, account and type, so that I can see where the money for one category went

## 6. Functionalities

Rules that apply to every feature:

- **DDD placement.** Everything lives in the CashFlow bounded context; the Investment context is untouched. Domain owns `Account`, templates, capabilities, value objects, the balance rule, the transfer pair rules and the linked-operation rules (pure, no I/O). Application owns use cases and DTOs. Infrastructure owns JSON persistence and the migration steps. `Financial.Api` exposes controllers only. Domain never references Infrastructure; the repository interface stays declared in Application (`ICashFlowRepository`). *Why:* the CLAUDE.md architecture invariants, enforced by the architecture-reviewer agent.
- **Account lists are ordered by name.** Every list of accounts a P60 feature returns or shows (group members, pickers, transfer destination and source lists, the Accounts page, Admin → Accounts) is ordered by account name, ordinal and ignoring case, as F03's transfer lists already are; equal names keep file order. *Why:* a stable order the user can scan, independent of when an account was created or migrated. `/banks` and the screens that still read it keep their current order until F13 retires them.
- **Capabilities are the only thing code checks.** Services, validation and the allowed-actions API ask "does this account have `CanPayBills`?", never "is this a Bank?". *Why:* a new template made of existing capabilities then needs no behaviour code.
- **Definition of Done for every feature:** (1) the parity check passes with 0 differences on the latest live copy, (2) `/simplify` has been run on the feature's diff and its findings applied or explicitly declined, (3) tests follow the `testing-guide-Financial` skill — Unit per capability rule and handler, Integration (`ApiEndpointTests`) for endpoints and AC-traced tests tagged `[Trait("AC", "P60-Fxx-...")]`, negative paths at every layer, (4) the architecture-reviewer agent has reviewed it, and the ui-reviewer agent for features with UI, (5) a changed API updates the OpenAPI snapshot and `Financial.Web/src/api/generated/openapi.ts`, (6) every PR stays within 8 non-test code files unless it is one change repeated, (7) no code comments beyond genuine non-obvious WHYs.
- **Testing capabilities** (design doc, unchanged): each capability is its own unit tested against a minimal test account with only that capability; the balance calculation is tested once; linked operations and transfer pair rules have contract tests every capability plugs into; one combination test per built-in template; an architecture test forbids template-name checks.
- **Forward-only migrations.** Each step makes the data correct for the new model from now on; past records keep working as they are today and are not rebuilt.
- **Deploys only after a feature's last stage.** Never between a feature's stages. A deploy may follow a feature's last stage once its parity run on that day's live copy passes; the first follows F05 (user decision 2026-10-24, to use the account screen on real data while F06–F13 are designed). Each deploy follows the steps in F13's final parity run. After a deploy, parity's before side is the deployed commit, tagged `p60-deployed-<feature>` (the first is `p60-deployed-f05`): fresh live copies are then in the deployed format, which the `p60-baseline` build can't read. Every later run proves no figure changed against the version in use, and each deployed version was proven against the one before it, back to `p60-baseline`.

### F01. Parity Toolkit

**Provides:**
- Parity commands (baseline, migrate, after, compare, all), the figures report format and the screen checklist (used by F02; every later feature runs them through the Definition of Done)

**Capabilities:**
- Lives in `scripts/parity/` as PowerShell (like `scripts/deploy.ps1`); no production code. *Why:* the design doc allows scripts, the report must read what the screens read (the API), and a script adds nothing to deploy.
- One entry point `scripts/parity/Invoke-Parity.ps1 -Step Baseline|Migrate|After|Compare|All -LiveCopy <path>`; `All` runs the 4 steps in order. Each run gets a fresh work folder `%TEMP%\financial-parity\<yyyyMMdd-HHmmss>\`.
- **Baseline:** git tag `p60-baseline` is created on `main` when F01 starts (today's released behaviour). The step checks the tag out in a temp git worktree, builds `Financial.Api` in Release, copies the live copy to `before\data-cashflow.json`, starts the API with `CashFlow__Repository__Provider=LocalJson`, `CashFlow__DataJsonFile=<that copy>` and the Investment file pointed at a temp copy of `data/data-investment.example.json`, on port 5291, and exports `before-report.json`. After a deploy, `-BaselineTag` defaults to that deploy's tag (see "Deploys only after a feature's last stage").
- **Migrate:** copies the live copy to `after\data-cashflow.json` and runs the migration chain (`migrate` command, from F02 on) on it. In F01 the step is a plain copy, because no migration exists yet.
- **After:** builds the current working tree and runs it against the migrated copy on port 5292, exporting `after-report.json`.
- **Compare:** compares both reports key by key; amounts are compared as exact decimals; prints `path | before | after` for every difference and exits with code 1 if there is at least one.
- **Safety:** refuses a `-LiveCopy` that resolves to `data/data-cashflow.json`; records the SHA-256 of the live copy before and after the run and fails if it changed; refuses port 8080 and any port already in use (checked with `Get-NetTCPConnection`); stops both API processes and removes the worktree at the end, also on failure.
- **Figures report** (sorted keys, one JSON file), for every month from the first month with any record up to the later of the current month and the last month with any record (future card invoices and snapshots are included; the current month is fixed once per run):
  - each bank's balance (`banks/month/{y}/{m}/balances`) and round-up total;
  - each card's statement total, outstanding and paid status (`card-statements/{y}/{m}`), unpaid card charges total;
  - category totals per category (`expenses/month/{y}/{m}/category-totals`);
  - income totals per income source (net and gross) and total incoming (`incomes/month/{y}/{m}`);
  - tithe summary (`tithe/month/{y}/{m}`);
  - investment snapshot suggestions (`investment-snapshots/{y}/{m}/suggestions`);
  - Monthly's browser-computed figures (bank totals sum, card outstanding total, category totals sum), computed by the script from the same endpoint responses exactly as `useMonthly.ts` does, so F04's server summary can be compared to them;
  - each pot's balance and the pots total at month end, from `reserve/movements` (the API has no as-of balance endpoint);
  - current pot balances (`reserve/balances`), Mãe BRL and GBP totals (`controle-mae/entries/totals`);
  - per year: annual category totals, historic summary averages and investment annual result (`annual-summary/{y}/...`).
- **Mapping:** when a feature changes where a figure comes from (e.g. F04's summary, F07's card statement figures), it adds a mapping entry in `scripts/parity/figure-map.json` (after-path → before-path, optional sign flip) and extends the report; the compare uses the mapping. A mapping never allows a value to differ.
- **Writes during GET:** today the first tithe read saves the tithe start month and card statement GETs create statements. Both reports are taken from fresh copies of the same input, so these writes happen identically; the report records whether each copy changed during the read as information.
- **Screen checklist:** `scripts/parity/screen-checklist.md` lists page, month and value to compare (Monthly, card statements, Reserva, Controle Mãe, Annual summary, Investment snapshots); `-Step All -KeepRunning` also builds each version's web app into its API and leaves both running on 5291 and 5292 for the check; runs without it build the API only. Each UI feature adds its account-screen rows.
- `scripts/parity/README.md` documents the commands, the figure catalogue (figure → endpoint) and how to extend it.

**Experience:**
- The user runs `.\scripts\parity\Invoke-Parity.ps1 -Step All -LiveCopy D:\copies\data-cashflow-2026-10-20.json`.
- Progress lines name each step (`[1/4] Baseline: building <baseline tag>…`, `[2/4] Migrate…`, `[3/4] After…`, `[4/4] Compare…`).
- Success ends with `Parity OK: 0 differences in 1,234 figures across 117 months` and exit code 0.
- Failure lists each difference (`2026-09 / banks / Barclays / balance | 130.83 | 131.83`) and ends with `Parity FAILED: 1 difference`, exit code 1, and keeps the work folder for inspection.

**Error Handling:**
- Live file passed: `Refusing to run on the live data file data/data-cashflow.json. Pass a copy.` — nothing runs.
- Port busy or 8080: `Port 5291 is in use (or is the live port 8080). Free it or pass -BeforePort/-AfterPort.` — nothing runs.
- Build or start failure: the step prints the build/API output path, stops any started process, removes the worktree and exits 1.
- Live copy changed during the run (hash differs): `The input copy changed during the run; results discarded.` exit 1.
- Missing baseline tag: `Tag <baseline tag> not found. Create it on main before the first run.` exit 1.

### F02. Account Model and Bank Migration

**Consumes:**
- F01: parity commands and figures report

**Provides:**
- `Account` aggregate with template, currency, active flag and capability check; Bank template; account references on expenses, incomes, transfers and balance adjustments (used by F03, F04, F06, F07)
- Shared balance calculation per account and currency up to a date (used by F03, F04, F05, F07, F09, F11)
- Versioned `migrate` command and the API version guard (used by F07, F09, F11)
- Template-name architecture test (used by F07, F09, F11)

**Capabilities:**
- **`Account` aggregate (Domain):** `Id`, `Name`, `Template`, `Currency`, `IsActive`, plus capability-specific value objects. Capability check `account.Has(Capability.X)` reads the template's fixed capability set every time; the account stores which template it was made from, not its own capability list. *Why:* a template change in code applies at once to every account made from it (design doc).
- **Templates in code:** a table of named, fixed capability sets. **Bank** = `HasOpeningBalance`, `ReceivesIncome`, `HasCategories`, `CanSendTransfers`, `CanReceiveTransfers`, `CanReconcile`, `CanPayBills`, `SupportsRoundUp`. Credit card, Pots and Settlement templates are added by F07, F09, F11.
- **Value objects:** `OpeningBalance` (amount ≥ 0, start date) behind `HasOpeningBalance`; `RoundUpSetting` (enabled yes/no) behind `SupportsRoundUp`. No inheritance tree, no type switches.
- **Banks become accounts with the same Ids.** Expense (payment source), Income (bank), Transfer (source, destination) and BalanceAdjustment (bank) keep their own entities; their bank reference becomes an account reference. *Why:* a small migration (no record is rewritten except its reference), category reporting untouched, parity easy to keep. Rejected: one generic Transaction table (rewrites ~14,000 expenses; effectively double-entry, which the design rejected).
- **One balance calculation (Domain rule, pure):** balance(account, as of D) = opening amount + the sum of every record's signed contribution to that account dated from the balance start date up to D; an account without `HasOpeningBalance` counts every record up to D. Each record type declares its own contribution (expense −(value + round-up) on its payment-source account, income +net, transfer −amount on source / +amount on destination, adjustment +delta). *Why it keeps a start date (deviation from the design doc):* the doc said the opening balance becomes the first transaction and the date window disappears, but the live data has about 14,185 bank records dated before the banks' 2026-09-01 opening date (Barclays 10,375, Chase 2,457, Trading 212 1,353) that count in category totals and history but not in balances; dropping the window would change every bank balance. The window survives as one rule inside the one calculation, not as a bank special case. *Currency:* F02's calculation takes no currency; F11 adds the per-currency variant together with Settlement, its first caller, so F02 ships no unused parameter.
- `BankService.ComputeBalance` is replaced by the shared calculation; the other 3 calculations are replaced by F07, F09, F11.
- **Migration step V1 → V2** (Infrastructure, in `Tools/CashFlowSpreadsheetImport`): `Banks` → `Accounts` with template Bank, currency GBP (all 3 banks are UK), `IsActive` true, opening balance and start date and round-up setting copied; record references hold the same Ids; `Version` becomes 2. Idempotent: a V2 file is left unchanged.
- **`migrate` command:** `CashFlowSpreadsheetImport migrate --input <path> --output <path>` runs every step the file still needs, in order, with no spreadsheet, and always writes a separate output file; reuses `LiveDataFileGuard` (refuses `data/data-cashflow.json` as input or output, with no override) and `MigrationBackup`. *Why:* explicit and repeatable, reuses the existing guard, backup and `Version` field; restarting the app never migrates. *Why no migrate-on-load (unlike Investment's `InvestmentDataMigrations`):* these steps restructure the data, and each one must pass a parity run on a copy before the live file changes. *Why no live-file override:* production reads the file from Google Drive, so the deploy downloads it, migrates the download to a new file and uploads that; the repo's local file is never the migration target.
- **Spreadsheet import keeps working:** the import (`CashFlowSpreadsheetImport` without `migrate`) builds the domain model and saves it through `CashFlowSerializerAdapter`, so it always writes the current version. Its bank step creates Bank-template accounts directly, and a fresh import loads under the version guard. *Why:* a day-one reset from the Google spreadsheet must stay possible; the V1 → V2 step is only for files written before F02.
- **Version guard:** `CashFlowSerializerAdapter` knows the current version; loading a file with a lower `Version` stops the API at startup with `data-cashflow.json is version 1; this build needs version 2. Run the migrate command first.` A higher version is refused the same way.
- **Compatibility boundary:** `/banks` (including `opening-balance`, `balances`, `adjustments`), `/transfers` and `/expenses` keep their routes and DTO shapes, served by Account-backed services, so Monthly, the Admin Banks page and every existing screen work unchanged until F13. `RecurringBillPaymentExpenseDTO.PaymentSourceBankId` now carries an account Id (same value).
- **Test and example data:** `Tests/Financial.Api.Tests/TestData/data-cashflow.test.json` and `data/data-cashflow.example.json` are migrated to V2 in the same feature (the version guard would otherwise refuse them).
- **Architecture test:** a test in `Tests/Financial.Architecture.Tests` fails if any production type outside an allow-list reads an account's template (calls the `Account.Template` getter). Naming a template when creating an account is allowed anywhere. The F02 allow-list is `Account` itself, `BankService` (which lists Bank-template accounts for `/banks`; removed in F13 together with `/banks`) and the account JSON converter if it reads the getter. *Why the getter, not any use of the template type:* it targets exactly "checking the template", and the allow-list stays at 1–3 types instead of growing with every creation site. It uses ArchUnitNET (`TngTech.ArchUnitNET`), referenced by the test project only; every library call sits in one adapter class behind a narrow interface, so replacing the library touches one file. *Why:* the existing architecture tests only check project references; reading compiled type dependencies is sturdier than scanning source text. ArchUnitNET over NetArchTest: NetArchTest.Rules has had no release since 2021 and its eNhancedEdition fork has a single maintainer, while ArchUnitNET is actively released.

**Experience:**
- No visible change: every screen shows the same values. The only new user-facing step is the `migrate` command, documented in `scripts/parity/README.md` and README's deploy section.

**Error Handling:**
- API started on a V1 file: startup fails with the version message above; nothing is read or written.
- `migrate` given `data/data-cashflow.json` as input or output: `Refusing to migrate the live data file. Pass a copy.` exit 1, nothing written.
- Migration failure mid-way: the output file is not written; the backup and input are untouched; exit 1 with the step name.
- A record referencing an unknown bank Id during migration: migration stops with `Expense <id> references unknown bank <id>` and writes nothing.
- Deleting a bank account that has records: 409 `EntityInUse`, as today.

### F03. Generic Account-to-Account Transfer

**Consumes:**
- F02: account model and references, shared balance calculation

**Provides:**
- Transfer operation and transfer pair rules (allowed source → destination by capability) (used by F05)

**Capabilities:**
- A transfer moves money from a source account with `CanSendTransfers` to a destination account the **pair rules** allow; it has no category. In this stage the only pair is `CanSendTransfers` → `CanReceiveTransfers` (bank → bank, as today). F08 adds bank → card for statement payments only.
- Fields: date (not in the future), source account, destination account (different from source), amount > 0 in the source currency, destination amount > 0 in the destination currency (required and editable only when the currencies differ; equal to the amount otherwise), optional FX rate shown as destination amount ÷ amount, note (optional, up to 200 characters).
- Stored as one Transfer record contributing −amount to the source and +destination amount to the destination. The destination amount is stored only when the currencies differ; when it is absent it equals the amount. *Why:* it is fully derivable for same-currency transfers, so existing transfers need no migration and the data file version stays 2 (F07 keeps the V2 → V3 step).
- The pair rules are a Domain table with their own contract tests; a newly allowed pair is one entry plus a test, and the destination list in the UI follows it with no front-end change.
- New endpoints under `accounts`: `POST accounts/transfers`, `PUT accounts/transfers/{id}`, `DELETE accounts/transfers/{id}`, `GET accounts/{id}/transfer-destinations`, `GET accounts/{id}/transfer-sources`. `/transfers` keeps working (same records) until F13, and follows the same rules and error messages, because they live in the Transfer entity.
- Can be started from either side: from the sending account ("Transfer to…", destination list from `transfer-destinations`) or the receiving account ("Transfer from…", source list from `transfer-sources`). *Why:* the user decided that actions spanning accounts start from both accounts.

**Experience:**
- API in this feature; the account screen form arrives in F05. Monthly's existing transfer form keeps working.

**Error Handling:**
- Pair not allowed (e.g. card → bank): 400 `Transfers from <source> to <destination> are not allowed.` nothing saved.
- Same account on both sides: 400 `Source and destination must be different accounts.`
- Different currencies without a destination amount: 400 `Enter the amount received in <currency>.`
- Same currency with a destination amount: 400 `Destination amount only applies when the currencies differ.`
- Inactive destination or source: 400 `<account> is inactive.` When editing, this applies only to an account the edit moves the transfer onto, so an older transfer on an account deactivated later can still be corrected.
- Save failure: nothing persisted (single save).

### F04. Default Account Group and Summary Query

**Consumes:**
- F02: account model, shared balance calculation

**Provides:**
- Default account group (members derived from template and active flag, ordered by name) and the group summary for a month (used by F05, F07)

**Capabilities:**
- **Default group** (Domain rule, derived, not stored): "Main" holds the accounts whose template joins the default group (Bank now, Credit card from F07), ordered by account name. Pots and Settlement accounts never join it. For a given month the members are the active accounts, plus an inactive account only when it has a non-zero balance at month end or any record in that month, so a closed bank with a zero balance drops out while past months keep their totals. A new bank or card joins with no extra step. *Why:* nothing edits the group until the future group screens, so storing a member list would need a migration change, hand-edited V2 data and append logic in every create path for no behaviour; stored, user-chosen groups come with those screens. Group management screens are out of scope.
- **Summary query** `GET accounts/groups/default/summary/{year}/{month}` returns:
  - members, in order: account Id, name, template name, currency, balance at month end (same as today's `banks/month/{y}/{m}/balances`), the month's round-up total for accounts with `SupportsRoundUp`, and from F07 the card's outstanding and statement status;
  - totals per currency (bank balances sum, round-up total sum, and from F07 card outstanding sum), never converted;
  - Monthly's totals: category totals sum, income totals per income source (grouped by income source Id, in order of each source's first income that month; Id, name, net, gross or empty), total incoming.
- **Monthly** switches its summary area (bank totals, round-up totals, category totals sum, income totals) to this one call; the browser no longer sums those, and bank balances are matched by account Id, not name. The card outstanding total stays a browser sum until F07 makes cards accounts and moves it into the summary. Lists (expenses, incomes) and reference data keep their own endpoints. *Why:* removes the client-side arithmetic and name joins the design calls out without building one page-shaped endpoint.
- **Tithe** keeps its own endpoint (`tithe/month/{y}/{m}`) and is not part of the summary: it is already computed on the server, its first read saves the tithe start month, and its carry-forward toggle refreshes it on its own.
- Parity: the report gains the summary figures, mapped to the script-computed Monthly figures from F01; they must match exactly.
- Delivered in two stages: (1) the summary endpoint and its parity mapping, (2) Monthly switching to it.

**Experience:**
- Monthly looks and behaves the same, except that its bank rows are listed by name; the summary area loads from one request with the page's existing loading, error (with Retry) and empty states.

### F05. Bank Account Screen

**Consumes:**
- F02: shared balance calculation
- F03: transfer operation and pair rules
- F04: default account group and the group summary for a month

**Provides:**
- Account screen shell — accounts list, picker, header, month selector, transactions grid, allowed-actions rendering and inline action area (used by F08, F10, F12)

**Capabilities:**
- **Accounts page** `/cashflow/accounts` (new CashFlow menu entry above Monthly): the default group's members with balance per row and totals per currency (from F04); each row opens the account screen. F09 adds an "Other accounts" section (Pots, then Settlement from F11) when the first account outside the default group exists. *Why not now:* in F05 the section would always be empty. F14 replaces both sections with one grid per template.
- **Account screen** `/cashflow/accounts/:accountId?month=YYYY-MM`:
  - **Picker** (Fluent `Dropdown`: a short, known list, and focus stays on it across an account switch) listing active accounts grouped by template; changing it keeps the selected month.
  - **Header:** name, template name, balance at the end of the selected month (the current month included, as on Monthly; records can be dated later in the month), currency.
  - **No tab bar in F05:** the screen shows the Transactions grid only. F08 adds the tab bar (Fluent `TabList`, Transactions as the default tab) with Statements, and F10 adds Pots. *Why:* a tab bar with a single tab adds a control with nothing to choose.
  - **Month selector:** one month at a time, as on Monthly; defaults to the current month.
  - **Transactions grid:** every record that touched the account in the month (on a card, charges by statement month from F08) — expenses (with round-up shown in its own column), incomes, transfers in and out (counterpart account named), balance adjustments; later card payments (F08) and pot deposit/withdrawal expenses (F10). Columns: Date, Description, Type, Category (empty where none), Counterpart, Amount (signed, right-aligned). Row actions: Edit, Delete (trailing, per the grid row-action standard). Card charges that a statement paid before V3 moved onto the bank show as read-only "Card charge" rows (Counterpart = the card); they are still managed through card statements.
- **Account endpoint:** `GET accounts/{id}/{year}/{month}` returns name, template name, currency, active, balance for a month, and **allowed actions** derived from the capabilities; `GET accounts/{id}/transactions/{year}/{month}` returns the grid rows, each with its source record for editing; `GET accounts` lists every account by name with its active flag (the picker's source). An inactive account allows no actions, so its screen is read-only. The front end renders only the actions the API returns. *Why:* the rule "what can a bank do" stays in the back end, as the rule "which bills may record an expense" already does for Mensais, and future clients get it for free.
- **Bank actions:** Add expense, Add income, Transfer to…, Transfer from…, Pay recurring bill, Reconcile (labelled **Adjust balance**: the button, the form, its confirmation, the toast, the grid type and the delete prompt all say "Adjust balance" / "balance adjustment", as Monthly already calls the record; decided in stage 4).
  - Add expense / Add income / Reconcile reuse `ExpenseForm`, `IncomeForm`, `BalanceAdjustmentForm` with the bank locked to the account: each form gains an optional locked-bank setting that shows the bank as read-only text; Monthly does not pass it and is unchanged. Add expense offers bank expenses only (card charges arrive with F08).
  - Transfer to / from reuse `TransferForm` the same way (this account locked on its side), and use the F03 endpoints and the destination or source list from the API.
  - Reconcile and editing or deleting an adjustment use `/banks/{id}/adjustments` until F13 moves them to an account route.
  - **Pay recurring bill:** lists all unpaid UK recurring bills (a bill has no fixed bank), the user picks one and confirms the expense fields (pre-filled from the bill), and the app calls the existing `POST mensais/{id}/paid` with this bank as the payment source. Mensais keeps paying by due date with its own bank choice. `POST mensais/{id}/status` with Paid is left as it is.
- **Default date in the viewed month:** every account-screen form (Add expense, Add income, Reconcile, Transfer to, Transfer from, Pay recurring bill) opens with a date inside the viewed month: the last-used date when it falls in that month; otherwise today when viewing the current month; otherwise the last day of the viewed month (today when viewing a future month, since future dates are rejected). Keep open after Save still keeps the date just used, and a row Edit uses the record's own date. Monthly is unchanged. *Why:* an entry made while looking at a past month lands in that month, not in today's.
- **Inline forms, not dialogs:** each action opens one inline form between the header/actions row and the grid; only one form is open at a time; opening another asks to discard unsaved changes. Dialogs only for confirmations (delete). *Why:* Fluent v9 says modal dialogs should be used very sparingly and never nested (a delete or overdraft confirmation inside a dialog form would nest); the component-selection guide (`.claude/skills/fluent-ui/references/component-selection.md`) and `docs/ui/decisions/ADR-003-inline-dialog-drawer.md` put short, repeated entry inline next to the totals and grid it changes. No new ADR needed.
- **Feedback building blocks (first use):** the web app has no toast and no unsaved-changes prompt today. F05 adds one Fluent `Toaster` at the app root with a small success-toast hook, and a small discard-prompt hook backed by a Fluent confirmation dialog for switching account, month or action inside the account screen (leaving through the sidebar or closing the browser tab is not intercepted, as on every other page). Delete confirmations use the existing `ConfirmDeleteDialog`.
- **Narrow screens:** browser first; the layout meets the existing UI rules at narrow widths (header and actions stack, grid scrolls inside its container), with no mobile-specific design.
- The old pages (Monthly entry sections, Reserva, Controle Mãe) stay reachable until F13.

**Experience:**
- Accounts page → click "Barclays" → account screen opens on Transactions for the current month; header shows "Barclays · Bank · £1,234.56".
- Click "Add expense": the inline form opens above the grid with Date (today on the current month; see "Default date in the viewed month"), Description, Category, Value, Round-up (only when the account's round-up is on), Counts as tithe; Save adds the row, refreshes header balance and grid, and keeps the form open for the next entry with the same date and category and an empty description, value and round-up (unlike Monthly, which closes the form and remembers the date for the next open); Add income behaves the same way; Adjust balance keeps its "Balance adjusted" confirmation; Cancel closes the form.
- States: loading skeleton for header and grid; empty grid "No transactions in October 2026"; validation messages inline per field; server error as a MessageBar above the form keeping the entered values; saving disables the form and shows a spinner on Save; success toast "Expense added"; unsaved-changes prompt when switching account, month or action with a dirty form (F08 adds switching tab).
- Keyboard: picker, month selector, actions and grid row actions reachable by Tab with visible focus; the inline form receives focus on its first field when opened and returns it to the action button when closed.

**Error Handling:**
- Account not found (bad link): "This account does not exist." with a link to the Accounts page.
- Save rejected (400): field messages from the server shown inline; nothing changes in the grid.
- Pay recurring bill on a bill already Paid (409/400 from Mensais): "This bill is already paid." and the bill list refreshes.
- Network failure on save: MessageBar "Could not save. Check the connection and try again." values kept.
- Delete confirmation dialog: "Delete this expense? This cannot be undone." Cancel / Delete.

### F06. Admin Accounts Page

**Consumes:**
- F02: account model and Bank template

**Provides:**
- Account create/edit/deactivate flow per template (used by F07, F09, F11)

**Capabilities:**
- New page Admin → **Accounts** (`/admin/cashflow/accounts`): grid with Name, Template, Currency, Active, and row actions Edit, Delete.
- **New account** (Fluent `Dialog`, allowed for admin CRUD by ADR-006): Template (only templates available so far), Name (required, up to 60 characters, unique across all accounts, case-insensitive; the limit lives in `Account`, so `/banks` enforces it too), Currency (each template lists the currencies it allows: Bank is GBP only, shown read-only; Settlement picks GBP, BRL or both from F11), then the template's fields — Bank: opening balance (≥ 0), balance start date, round-up enabled. *Why GBP only:* the summary's category and income totals, and the annual and tithe summaries, are single GBP figures, so a BRL bank's expenses and incomes would be added into them (user decision 2026-10-24).
- **Edit:** name, active, template fields; template and currency are read-only once the account has any record.
- **Delete:** only when the account has no records; otherwise 409 and the message suggests deactivating. **Deactivate:** the account disappears from pickers, destination lists and new-entry forms; its history, balance and figures stay unchanged.
- **Inactive accounts in the old pickers:** `/banks` gains `isActive`. The new-entry pickers that still read it (Monthly, Mensais, Reserva and the account screen's form options) hide inactive banks; editing a record still shows its own bank, even when inactive. Admin Banks keeps listing every bank.
- **Inactive accounts in the API:** expenses, incomes and balance adjustments follow F03's transfer rule. Creating one on an inactive account, or an edit that moves one onto an inactive account, is rejected, and so is paying a card statement from an inactive bank; deleting, unmarking a paid statement, and editing without changing the account, still work. *Why:* the API already refuses inactive accounts for transfers and inactive credit cards for expenses; one rule for every record.
- Admin Banks keeps working (same accounts) until F13. Each later stage adds its template to this page: Credit card (F07), Pots (F09), Settlement (F11). *Why:* one generic place matches the model, so a new template needs no new admin page.

**Experience:**
- "New account" opens the dialog with Template first; the template's fields appear below it once chosen; Save closes the dialog, shows "Account created" and the account appears in the grid, in the Accounts page and (for a bank) in the default group.
- States: loading, empty ("No accounts yet"), validation inline, server error MessageBar inside the dialog, saving spinner, unsaved-changes prompt on close.

**Error Handling:**
- Duplicate name: 409 `An account named "Barclays" already exists.` shown under Name.
- Delete of an account with records: 409 "Barclays has transactions and cannot be deleted. Deactivate it instead."
- Changing template or currency on an account with records: 400 (the fields are read-only in the UI).
- A currency the template doesn't allow: 400 "Bank accounts must be GBP."
- A name over 60 characters: 400 "Account name must be 60 characters or fewer." on every route.
- A new expense, income or balance adjustment on an inactive account, or an edit moving one onto it: 400 `Barclays is inactive.`
- `/banks` keeps its own duplicate-name and delete messages until F13; only the new account endpoints use the messages above.
- Save failure: nothing persisted; dialog stays open with values.

### F07. Credit Card Template and Card Migration

**Consumes:**
- F02: `Account` aggregate and account references, shared balance calculation, versioned `migrate` command and version guard, template-name architecture test
- F04: default account group (cards join it)
- F06: account create/edit flow

**Provides:**
- Credit card accounts, card charge references and the single charge filter (used by F08)
- A statement for every card and month with charges, created when a charge lands in its month, each with its own optional due date (used by F08)
- Migration step V2 → V3, which the V3 → V4 step follows in the chain (used by F09)

**Capabilities:**
- **Credit card template** = `HasStatements`, `HasCategories`, `ReceivesPayments`. *Deviation from the design doc:* the doc also listed `CanPayBills` for cards; recurring bills are paid only from a bank today (`POST mensais/{id}/paid` takes a bank) and the card action list has no "pay bill", so the capability is left out.
- **Statement due date:** the payment due date belongs to the statement (`CardStatement.DueDate`, optional), not the card. A card's current due date is the due date of its latest statement that has one; the calendar sync, the payments-due banner and `/credit-cards` read it, so they behave as today. Until F13, setting the date on Admin Credit cards or Monthly's Card tab writes it on the statement of that month, creating the statement if missing. *Why (deviation from the design doc's card terms):* every reader already maps the card's single date to that month's statement (calendar total, banner paid check), and keeping it on the statement keeps each month's date instead of overwriting it (user decision 2026-10-25).
- **Migration step V2 → V3:** `CreditCards` → accounts with template Credit card, same Ids, currency GBP, `IsActive` copied; each card's due date written on the statement of its month (created when missing); `Expense.CreditCard`, `CardStatement.CreditCard` and `InvestmentAccount.CreditCard` reference the card account; any (card, month) that has charges but no statement record gets one, paid when all its charges are already settled to a bank, unpaid otherwise; `Version` 3.
- **Card balance** through the shared calculation: unpaid charges contribute −value to the card; charges settled the old way (re-pointed to a bank) contribute to the bank as today; F08 payments contribute +amount. Shown as "owed" (positive) in the UI. *Parity:* each card's statement-month outstanding and paid status map to today's per-statement figures in every month, and the card outstanding total per currency maps to Monthly's card total. Today's accumulated outstanding counts every unpaid charge of the card whatever month is viewed, so it matches the month-end card balance only in the current month: parity checks the balance (negated) against it there only (user decision 2026-10-25).
- **One charge filter** (Domain rule): charges of a card for a statement month, with a parameter for whether paid charges count. Statements use unpaid only; snapshot suggestions keep paid + unpaid. *Why (deviation):* the doc called the copies duplicates, but they differ; merging them must keep both behaviours or the snapshot suggestions change.
- `CardStatementService` outstanding logic is replaced by the shared calculation and the filter (second of the 4 calculations removed).
- Cards join the default group through the Credit card template (F04's derived group); the group summary gains each card's statement-month outstanding (its unpaid charges for that statement month, today's per-statement outstanding) and statement status, and the card outstanding total per currency (the sum Monthly shows today), and Monthly reads its card outstanding total from the summary instead of summing statements in the browser.
- **A charge creates its statement:** adding a card charge, or editing a charge onto a card or into another statement month, creates that card and month's statement when it has none. With the V2 → V3 backfill, every month with charges has a statement from F07's deploy on. *Why here and not in F08:* today statements are created only when a month's statements are read, and only for active cards, so a month nobody opens between the F07 and F08 deploys would have charges and no statement (user decision 2026-10-25). F08 adds creation on move and pay, and removes the write inside the GET.
- **Card accounts have no actions until F08:** Add expense applies only to accounts without `HasStatements` (F08 adds Add charge), and an account with `HasStatements` cannot pay an expense, a recurring bill or a card statement (user decision 2026-10-25).
- **In use:** an account also counts as used when charges, statements or investment accounts reference it. This guards Admin → Accounts and `/credit-cards` deletes; the latter ignores investment-account links today. Creating, editing or deleting a card through Admin → Accounts triggers the calendar due-date sync, as the Admin Credit cards page does.
- Calendar due-date sync, the payments-due banner and the Admin Credit cards page keep working against card accounts (same Ids); `/credit-cards` endpoints keep their shapes until F13.
- Admin → Accounts gains the Credit card template (fields: active; the due date lives on statements).
- Test and example data migrated to V3.
- The spreadsheet import creates the cards as Credit card accounts directly and its output loads under the version guard (the F02 import rule).

**Experience:**
- No visible change on existing screens; the Accounts page lists cards with their owed balance; card accounts open on the account screen with Transactions only and no actions until F08.

**Error Handling:**
- A charge referencing an unknown card during migration: migration stops naming the record; nothing written.
- Calendar sync failure after migration: same error states as today (sync status Error) — no new behaviour.
- A card account chosen to pay an expense, a recurring bill or a card statement: 400 "Platinum Visa 8003 is a card account and can't pay."; nothing saved.
- Deleting a card that charges, statements or investment accounts use: 409, as for any account with records.

### F08. Statement Payment and Card Screen

**Consumes:**
- F05: account screen shell
- F07: card accounts, card charge references, charge filter, statements created with their charges

**Provides:**
- Statement payments as transfers linked to their statement, card payment transactions on banks, and the card screen (Statements tab, pay, move charge, unmark) (used by F13)

**Capabilities:**
- **Paying a statement** = one transfer bank → card (new pair rule `CanPayBills`-holding bank → `ReceivesPayments` account, allowed only through this action) for the statement's total, with no category; the statement stores the transfer's id and becomes paid. Paid in full in one payment; no partial payments (as today). An inactive card's statement can still be paid from a bank; adding or moving charges onto it stays refused (user decision 2026-10-26). *Why no operation id:* the payment writes one record plus the statement's link, so the linked-transactions contract arrives with F10, the first operation that writes several records (user decision 2026-10-26).
- **Paid status comes from the statement:** a charge is paid when it was settled the old way (re-pointed to a bank) or when its statement is paid. Every charge contributes −value to the card and the payment +total, so the card balance needs no per-charge link. On a paid statement, adding a charge, moving a charge into it, deleting one, or changing anything but a charge's description, category and counts-as-tithe (its date, value, card, statement month or round-up) is refused. Monthly shows charges of a statement paid by transfer as it shows settled ones: in the month's expense list, with the card in place of the bank (user decision 2026-10-26). *Why:* charges paid by transfer keep no bank, and the live data has no paid statement with unpaid charges (user decision 2026-10-26).
- Payment date defaults to today, editable, not in the future. Charges keep their own date, category and statement month.
- **Category reporting by statement month:** a charge counts in its statement month for category totals and tithe, paid or not (`Expense.ReportingDate`); paying a statement never moves it. *Why:* the spreadsheet kept charges in the invoice month when the payment fell in the next month (user decision 2026-10-25).
- **Pay from both sides:** from the card (Statements tab → Pay on an unpaid statement → choose bank) and from the bank ("Pay card statement" → choose card → choose unpaid statement). *Why:* user decision, actions spanning accounts start from both.
- **Unmark paid, two paths:** a statement paid through a transfer → the linked transfer is deleted and the statement is unpaid; a statement paid before V3 (charges re-pointed, no transfer) → today's reversal (bank cleared, date back to charge date). *Why:* keeps the undo for both new and the 6 legacy paid statements (55 charges), as the forward-only rule promises.
- **Statements created on write:** a statement record is created when a charge is moved to it or it is paid (a charge landing in its month creates it from F07); reads never write: the statements GET returns stored statements only, and a missing statement counts as unpaid with no charges (Monthly's card grid already fills the gap from the card list; parity's after side emits 0 and unpaid for an active card without one). *Why:* removes a write inside a GET (design doc weak spot) and makes parity reads side-effect free. Snapshot and tithe GET writes are unchanged.
- **Card screen:** adds the account screen's tab bar (Fluent `TabList`: Transactions as the default tab, then Statements), which F05 ships without; Statements tab (one row per month with charges, every month from F15, newest first, the viewed month highlighted: month, total, status with the paid date and bank (from F15, also the amount paid), due date read-only, Pay / Unmark actions; due dates are still edited on Admin Credit cards and Monthly's Card tab until F13); actions Add charge (ExpenseForm with the card pre-selected), and on a charge of an unpaid statement Edit, Delete and Move to a later statement (target month later than the current one and unpaid), Pay statement. Monthly's expense edit keeps moving an unpaid charge's statement month either way, except into or out of a paid statement.
- **Card Transactions tab by statement month:** on a card, the month picks charges by statement month, as Monthly and the category totals do, and lists every charge of that statement, paid or not (charges paid before V3 included, read-only), with the purchase date in its own column; payments into the card show on their payment date. The header's owed balance is unchanged. *Why:* since F07 the tab picked unpaid charges by purchase date, so a statement's charges showed under the month before it and its own month looked empty (user decision 2026-10-26).
- **Bank screen:** one "Card payment" row per payment (Description "<card name> payment – <Mon yyyy> statement", e.g. "Platinum Visa 6007 payment – Nov 2026 statement"; Counterpart = card; Amount −total); the payment's row on the card reads the same. The description names the statement the payment paid; it is worked out when the row is read, never stored, and falls back to the transfer's note when no statement links the payment. Selecting the description opens the card's Statements tab on that statement's month (user decision 2026-10-27).
- **Payment transfers stay with their statement:** they are left out of the `/transfers` month list (Monthly looks the same), and `/transfers` and `/accounts/transfers` refuse to edit or delete them; the bank screen shows them only as the read-only "Card payment" row. *Why:* changing one outside its statement would leave the statement paid with the wrong payment (user decision 2026-10-26).
- `card-statements/{id}/mark-paid` and `unmark-paid` keep their routes until F13, now writing/deleting the transfer. They return the Error Handling codes below: today's 200 with a warning for an already paid or empty statement goes, and Monthly's Card tab shows them as errors (user decision 2026-10-26).

**Experience:**
- Card screen → Statements → "October 2026 · £512.30 · Unpaid · Pay" → inline form with Bank (required), Date (today), Amount (read-only £512.30) → Save → status "Paid", card balance owed drops by £512.30, the bank gains a "Card payment" row "<card name> payment – Oct 2026 statement −£512.30" that opens this statement.
- States as in F05, plus: Pay disabled with tooltip "Nothing to pay" on a £0.00 statement (from F15 such a statement reads "Nothing due" with no Pay).

**Error Handling:**
- Paying an already paid statement: 409 "This statement is already paid." list refreshes.
- Paying a statement with no charges: 400 "There is nothing to pay on this statement."
- Paying from an account in another currency: 400 "The paying account must be in the card's currency (GBP)." (GBP is the card's currency).
- Moving a charge to a paid or earlier statement: 400 "Charges can only move to a later, unpaid statement."
- Adding a charge to a paid statement, deleting one, or changing anything but its description, category and counts-as-tithe while its statement is paid: 400 "This charge's statement is paid; unmark it first."
- Unmarking a statement that is not paid: 409 "This statement is not paid."
- Editing or deleting a payment transfer through `/transfers` or `/accounts/transfers`: 409 "This transfer pays a card statement; unmark the statement instead."
- Unmark when the linked transfer cannot be found: 409 "The payment for this statement was changed elsewhere. Reload and try again." nothing changed.
- Save failure: transfer, statement status and link saved together or not at all.

### F09. Pots Template and Reserva Migration

**Consumes:**
- F02: shared balance calculation, versioned `migrate` command, template-name architecture test
- F06: account create/edit flow
- F07: migration step V2 → V3 (the V3 → V4 step follows it in the chain)

**Provides:**
- Pots accounts with pots, split percentages and category setting (used by F10)
- Income split target: each income source's optional Pots account and each income's chosen Pots account (used by F10)
- Migration step V3 → V4, which the V4 → V5 step follows in the chain (used by F11)

**Capabilities:**
- **Pots template** = `HasPots`, `ReceivesIncomeSplit`, `CanWithdraw`. Several Pots accounts allowed.
- **Pots inside the Pots account aggregate:** a pot is an entity (Id, name, split %, active) owned by its Pots account; pot movements reference the pot. *Deviation from the design doc's wording, not its behaviour:* the doc described pots as child Accounts with a parent; owning them inside the aggregate lets the account guard "active split percentages total 100" and "negative only with confirmation" itself, and pots never appear on their own in pickers or groups. In F09 the 100% rule stays the warning it is today, because the reserve-buckets admin page (retired in F10) edits one bucket at a time; F10's Manage pots saves all pots together and enforces it (user decision 2026-10-27). Pot balance = sum of its movements; Pots account balance = sum of its pots. Both come from the F02 shared balance calculation: pot movements count toward their Pots account, and the same rule gives the per-pot sum (third calculation removed: `ReserveService`, `ReserveBucketAsOfDateResolver` and the snapshot's own sum).
- **Category setting** on each Pots account (Id of a category); deposits and withdrawals write their bank expenses in the category the account has at that moment; a change applies from the next operation; past expenses keep theirs. Replaces `Category.ReservaName` in the server **and** `RESERVA_CATEGORY_NAME` in the web (`withdrawalExpenseCategories.ts`). *Why (deviation):* the doc named only the server lookup; the web has the same name dependency. The withdrawal's default category, the category named like the pot, stays (it is a suggestion the user can change, not a lookup the operation depends on).
- **Income split target** (user decision 2026-10-27): `IncomeSource.AutoSplitToReserve` is replaced by an optional Pots account on the income source; the flag goes, since the account says it all. A source with a Pots account offers the split on the income form, ticked by default, with a Pots account picker that defaults to the source's account and can be changed; the split can be unticked for one income. A source without one offers no split. The income stores the Pots account it split to, so an edit recalculates into the same account. Admin income sources shows a Pots account picker (empty = no split) in place of the auto-split checkbox.
- **Migration step V3 → V4:** creates Pots account "Reserva" (new Id, GBP, category = the category named "Reserva", looked up once by name in the migration only); `ReserveBuckets` become its pots with the same Ids, names, split % and active flags; movements keep their pot Id; investment snapshot source "sum of reserve buckets" becomes "Pots account total" naming Reserva; income sources with `AutoSplitToReserve` get Reserva as their Pots account and the flag is removed, and incomes that split name Reserva as their Pots account; `Version` 4.
- **Snapshot source:** investment accounts with the pots source name a Pots account; Admin investment accounts offers "Pots account total" plus the account; the suggestion text names the account ("Reserva total — as of Oct 2026"). *Why (deviation):* today the source adds every bucket; with a second Pots account it would silently include it.
- Admin → Accounts gains the Pots template (fields: category). Pots themselves are managed from the Pots screen (F10).
- **Accounts page:** adds the "Other accounts" section below the default group, listing each account outside the default group (Pots now, Settlement from F11) with its balance. In F09 the rows are not links, because the account screen has nothing to show for a Pots account until F10's Pots tab (user decision 2026-10-27). F14 replaces the section with the Pots grid.
- `reserve` and `reserve-buckets` endpoints keep their shapes until F13 (except the `reserve-buckets` write endpoints, removed in F10 with Admin → Reserve buckets), against Reserva: the first Pots account in the file (user decision 2026-10-27), so a second Pots account never appears on the Reserva page and renaming Reserva breaks nothing.
- Test and example data migrated to V4.
- The spreadsheet import creates the Reserva Pots account with its pots directly and its output loads under the version guard (the F02 import rule).

**Experience:**
- No visible change on Reserva or Monthly; the Accounts page lists "Reserva" under Other accounts with its total.

**Error Handling:**
- Migration finds no category named "Reserva": stops with `No category named "Reserva" to assign to the Reserva Pots account.` nothing written.
- Creating a Pots account without a category: 400 "Choose the category for this account's bank expenses."
- Deleting the category used by a Pots account: 409 `EntityInUse`, as for other references.
- An income that names a Pots account when its source has none: 400 "Ariana doesn't split income to pots." An account that can't receive an income split: 400 "Barclays can't receive an income split."

### F10. Linked Deposit, Withdrawal and Pots Screen

**Consumes:**
- F05: account screen shell
- F09: Pots accounts, pots, split percentages, category setting
- F14: the Accounts page Pots grid

**Provides:**
- Linked deposit and withdrawal operations, the pot expense rows on banks, and the Pots screen (used by F13)
- Linked transactions: the operation id and the edit/delete-all-in-one-save contract (used by later operations that write several records)

**Capabilities:**
- **Linked transactions:** records written by one operation carry the same operation id; editing or deleting the operation edits or deletes all of them in one save. Deposits and withdrawals are the first operations to use it. *Why here and not in F02 or F08:* no F02 operation writes more than one record (a transfer is one record that contributes to two accounts), and F08's statement payment writes one transfer that its statement links directly, so the contract arrives with its first user (user decision 2026-10-26). The link fields are optional and left out of the file when empty, so the data file stays V4 (user decision 2026-10-31).
- **Deposit (linked, new):** one operation writes the funding bank expense(s) in the Pots account's category and the pot credits, split once across the active pots by percentage (rounding residual to the pot with the largest percentage, as today), in one save.
  - **From an income marked split-to-pot** (only for income sources that name a Pots account; into the Pots account the income chose, F09): amount = 90% of net (`round(net − 10%, 2)`, as today) and date = the income's date, neither editable. A bank is required for an income that splits; an income without a split keeps the bank optional.
  - **Funding lines:** by default one line from the income's bank for the full amount; the user can split it into up to 5 lines on different banks (e.g. Barclays £85 + Trading 212 cash £5); lines must add up exactly to the deposit amount. Splitting the pots once, not per line, avoids per-pot rounding differences.
  - **Manual deposit** (no income): the user chooses amount (> 0), date (not in the future) and description; funding lines 0 to 5; **Into**: the active pots by split (default) or one pot, any pot including an inactive one, e.g. a reimbursement back into the pot that paid (user decision 2026-10-31). With **no lines** (money from outside CashFlow, e.g. an investment) only the pots are credited and no bank expense is written, so it does not count in the category total.
  - Editing the income recalculates the deposit, the pot split and a single default line; hand-split lines that no longer add up are rejected and the user adjusts them. Deleting the income deletes the whole deposit.
  - Funding expense description: "Deposit to <Pots account>" plus the income source name when from an income; counts-as-tithe off; no round-up.
- **Withdrawal (linked):** pot −X; with a bank, also bank expense −X in the Pots account's category and +X in the chosen real category (default: the category named like the pot, as today; excluded: inactive, investment and any account's category, on the server and the web alike (user decision 2026-10-31)). The bank nets to zero and the category total stays deposits − withdrawals. Without a bank, only the pot changes. A pot goes negative only with confirmation (409, as today).
- **Both sides:** income with split from the bank (Add income) or from the Pots account (Deposit from income: the same income form with the bank chosen there); withdraw via bank from the Pots account (Withdraw) or from the bank (Withdraw from pots → choose Pots account and pot).
- **Legacy records** (forward-only): old deposits, withdrawal pairs and manual deposits stay unlinked and keep today's edit/delete behaviour; new ones use the operation link.
  - A split income saved before F10 keeps today's edit and delete: its pot movements are rebuilt or removed, and no bank expense or link is added. The hand-typed "Reserva" lines stay ordinary expenses (user decision 2026-10-31).
  - Deleting an old manual split removes only its own lines: the positive, unlinked movements with that date and description, never a withdrawal; the warning shows the real number of lines (user decision 2026-10-31).
- **Reserva page until F13:** its income split and withdrawal keep their endpoints and screens but run through the linked operations: a manual split is a manual deposit with no bank into the active pots, and a withdrawal is the linked withdrawal, so every new record is linked whichever page writes it (user decision 2026-10-31).
- **Pots screen:** two tabs: Pots, the default (each pot: name, split %, balance; account total; actions Deposit, Withdraw, Manage pots), and Transactions (the month's pot movements: date, pot, description, amount; a deposit or withdrawal row opens its operation; legacy rows keep today's edit and delete) (user decision 2026-10-31).
- **Manage pots** (Dialog, admin CRUD per ADR-006): add, rename, change split, deactivate; all pots saved together; active split percentages must total exactly 100.00. *Deviation:* today the 100% rule is a warning because buckets are edited one at a time; saving them together makes the rule enforceable, and the live data already satisfies it (four active pots: 33.33 + 33.33 + 16.67 + 16.67). Manage pots replaces Admin → Reserve buckets in F10: that page, its menu entry and the `reserve-buckets` write endpoints go, and its route opens the Reserva account's Pots tab (user decision 2026-10-31).
  - *Deviation:* the old address opens the first active Pots account by name; with one Pots account that is Reserva (user decision 2026-11-04).
- **Accounts page:** the Pots grid rows (F14) become links that open the account screen on its Pots tab.
- **Bank screen:** deposit and withdrawal expense rows appear like other expenses; their row opens the operation (Edit/Delete apply to the whole operation).

**Experience:**
- Pots screen → Deposit → inline form: Source (From an income / Manual), Into (Active pots by split / One pot; manual only), Amount (read-only for an income), Date, Description, Funding lines (Bank + Amount, "Add line", "No bank — money from outside CashFlow"), live preview of the pot split; Save → toast "Deposit saved", pots and total refresh.
- Withdraw → Pot, Date, Description, Amount, Through bank (optional), Category (shown when a bank is chosen); overdraft → confirmation dialog "This takes Ariana below zero (−£12.40). Continue?".
- States as in F05; a funding-line mismatch shows "Lines add up to £88.00; the deposit is £90.00." under the lines and disables Save.

**Error Handling:**
- Funding lines not adding up: 400 "Funding lines must add up to £90.00." nothing saved.
- Split-to-reserve income without a bank: 400 "Choose the bank this income landed in."
- Pot overdraft without confirmation: 409, nothing saved; with confirmation, saved.
- Manage pots total ≠ 100: 400 "Active pots must total 100% (now 95%)." nothing saved.
- One-pot deposit naming a pot that isn't in the Pots account: 400 (message fixed in the spec).
- Save failure: all parts of the deposit or withdrawal saved together or none.
- Editing or deleting one linked expense or pot movement on its own (Monthly, the bank screen, the Reserva page): 409 "This expense belongs to a pot deposit or withdrawal; edit it from the Pots account." (pot transactions: "This pot transaction …"); Monthly keeps listing these expenses (user decision 2026-10-31).
- Editing or deleting an income's deposit as an operation: 409 "This deposit belongs to an income; edit the income."

### F11. Settlement Template and Mãe Migration

**Consumes:**
- F02: shared balance calculation, versioned `migrate` command, template-name architecture test
- F06: account create/edit flow
- F09: migration step V3 → V4 (the V4 → V5 step follows it in the chain)
- F14: Accounts page grids per template (F11 adds the Settlement grid)

**Provides:**
- Settlement accounts with participants, currencies and entries with "paid by" (used by F12)

**Capabilities:**
- **Settlement template** = `HasParticipants`, `MultiCurrency`, `CanSettle`. Each account lists its currencies (Mãe: BRL + GBP; son: GBP) and stores the other participant's name; the user is always the fixed participant "You" (user decision 2026-11-06). No categories, no bank link, no transfers (no pair rule allows it). The new fields are written only when set, so a V4 file without Settlement accounts loads and saves unchanged.
- **Entry:** date (not in the future), description (required), note (optional), paid by (You or the other participant, explicit), currency (asked only when the account has 2 currencies), amount > 0. Multi-currency accounts store the original amount plus the converted value in the other currency at the entry date's historical rate (existing exchange-rate provider); if no rate is found, the converted value stays empty, as today. Single-currency accounts store only the amount. From 2026-11-07 the amount and the converted value are saved rounded to 2 decimal places (half away from zero, as the rest of CashFlow), also when an entry's values are edited; entries saved before keep their stored values, so their totals don't change (user decision 2026-11-07).
- **Balance** through the shared calculation, per currency: entries paid by the user add, entries paid by the other participant subtract; an entry counts in its paid currency and, when it has one, its converted value in the other currency (fourth calculation removed: `ControleMaeService.GetTotals`). Totals are kept at stored precision (live: R$167.8768 / £7.94214099, shown as R$167.88 / £7.94).
- **Migration step V4 → V5:** creates Settlement account "Mãe" (BRL + GBP, participants: the user and Mãe); the 36 entries move into it with "paid by" from their sign — **positive = the user paid for Mãe**, negative = Mãe paid for the user (user's answer) — and amounts stored as positive values; empty converted values stay empty; `Version` 5. The BRL and GBP totals must stay exactly as they are, compared at stored precision. Five entries tagged BRL were paid in pounds (18 May 2022 £80, 25 Nov 2022 £100, 23 Nov 2023 £100, 3 Jan 2024 £10, 11 Oct 2024 £80): the migration records them as paid in GBP with the BRL value as the converted value; both stored values are unchanged, so the totals are too (user decision 2026-11-06). The step refuses a file that already has a Settlement account or an account named "Mãe", as F09's step does for Reserva. *Deviation:* the doc said the totals are currently zero; the live totals are R$167.88 / £7.94 (Mãe owes the user), and 22 of the 36 entries have no converted value, so history is not one debt in both currencies — the migration keeps both figures exactly.
- **Son account:** created from Admin → Accounts (Settlement, GBP only, participants); no migration.
- Admin → Accounts gains the Settlement template (fields: currencies, other participant's name).
- `controle-mae` endpoints keep their shapes (against Mãe) until F13. The values edit keeps taking signed BRL and GBP values: the value in the entry's paid currency sets who paid (positive = You, negative = Mãe), the amount is stored positive and the other value becomes the converted value (may be empty); a missing or zero paid-currency value, or BRL and GBP with opposite signs, is refused with 400 (user decision 2026-11-06).
- **Accounts page:** F14's grids gain a Settlement grid: "Mãe · Mãe owes you R$167.88 / £7.94" (one figure per currency, 2 decimals; "You owe Mãe …" when negative; "Settled" at zero), no grid totals (debts to different people don't add up), and no link until F12's screen (user decision 2026-11-06).
- **Transaction lists:** Settlement entries stay out of the account transaction rows and F16's All transactions until F12, which adds them with a per-row currency (user decision 2026-11-06).
- Test and example data migrated to V5: the inline `"Version": 4` fixtures move to 5 as one repeated change, and the "newer version" refusal tests move to 6.
- The spreadsheet import creates the Mãe Settlement account with its entries directly and its output loads under the version guard (the F02 import rule).

**Experience:**
- No visible change on Controle Mãe; the Accounts page lists "Mãe" in its Settlement grid with "Mãe owes you R$167.88 / £7.94".
- Admin → Accounts → New account → Settlement → currencies GBP, other participant "Samuel" → the Accounts page lists "Samuel · Settled".

**Error Handling:**
- Migration total mismatch (BRL or GBP total after ≠ before): migration stops and writes nothing.
- Settlement account with a currency outside GBP/BRL: 400 with the account's existing currency message (`Account.EnsureCurrencyIsAllowed`; the spec fixes the wording).
- Entry dated in the future: 400 "Date must not be in the future." (today's Controle Mãe message).
- Values edit with a missing or zero paid-currency value, or opposite signs: 400 (message fixed in the spec).

### F12. Settlement Screen

**Consumes:**
- F05: account screen shell
- F11: Settlement accounts, participants, currencies, entries
- F16: the All transactions rows, which gain Settlement entries with a per-row currency

**Provides:**
- Settlement screen with entries, balance per currency and Settle (used by F13)

**Capabilities:**
- **Header:** the **current** balance (every entry, not the viewed month) in each currency and the direction ("Mãe owes you R$167.88 / £7.94", "You owe Samuel £15.00", or "Settled"); the month picker only picks the entries the grid lists (user decision 2026-11-07). A currency counts as settled when its balance rounds to 0.00; sub-penny remainders from entries saved before 2026-11-07 are accepted (user decision 2026-11-07).
- **Routes:** the screen uses new account-scoped Settlement routes (add, edit, delete, Settle), so any Settlement account (Mãe, the son's) works; the `controle-mae` routes and the Controle Mãe page stay unchanged until F13. Settlement accounts appear in the account-screen picker and the Accounts page Settlement rows become links (user decision 2026-11-07).
- **Transactions:** entries of the viewed month with Date, Description, Paid by, Amount (in the entry's currency, e.g. "R$150.00" or "£80.00"), Converted (in the other currency, "—" when empty; the column is shown only when the account has two currencies, user decision 2026-11-08), Note; row actions Edit and Delete (user decision 2026-11-07). Edit changes description, note, date, paid by, amount and converted value; the converted value is a field of its own, so changing the amount or date does not recalculate it; the currency cannot change (delete and add again); values are saved with 2 decimals (user decision 2026-11-07).
- **Settlement rows elsewhere:** the account transaction rows and F16's All transactions gain one row per entry: the paid amount in the entry's own currency, positive when you paid and negative when the other participant paid (a GBP-paid Mãe entry shows in GBP although Mãe's main currency is BRL); All transactions' footer totals add these per currency, converted values are not counted, and entries carry no category, so the Category filter and Spend ignore them (user decision 2026-11-07; moved from F11, user decision 2026-11-06).
- **Add entry:** inline form (Date, Description, Paid by, Currency when 2, Amount, Note); the converted value is computed on save at the date's historical rate and saved with 2 decimals. When it rounds to 0.00 the entry is saved without one and the form says "The GBP value rounds to 0.00, so it was left empty." (user decision 2026-11-07).
- **Settle** (at any time on an active account; an inactive account has no actions, so it is reactivated first, user decision 2026-11-07): the user picks the currency the money moved in; the form is pre-filled with paid by = the participant who owes in that currency, amount = its outstanding balance rounded to 2 decimals, and, when the other currency's balance points the same way, the converted value = that outstanding, so both totals reach zero in one entry. When the other currency points the other way or is already settled, the converted value is left empty and the confirmation says what remains; the user settles that currency with a second Settle (user decision 2026-11-07). The implied rate is shown as "1 GBP = R$21.14" (2 decimals) whichever currency is settled (user decision 2026-11-07); both values stay editable. Single-currency accounts pre-fill the one amount. Confirmation dialog: "Save this settlement? Both totals become zero." — or, if edited so they do not, "This leaves R$3.20 / £0.00 outstanding."

**Experience:**
- Mãe screen → Settle → Currency BRL → pre-filled "Paid by: Mãe · R$167.88 · £7.94 · implied rate 21.14" → Save → confirm → header "Settled".
- States as in F05.

**Error Handling:**
- Settle on a settled account (every currency rounds to 0.00): action disabled with "Nothing to settle."
- Exchange-rate provider failure (no rate for the date) when adding an entry: the entry saves with the converted value empty (as today) and the response carries a warning shown by the form, naming the other currency: "No exchange rate found for 17 Oct 2026; the GBP value is empty." (or "the BRL value" for a GBP entry) (user decision 2026-11-07).
- Save failure: nothing persisted; values kept.

### F13. Consolidated Navigation and Retirement

**Consumes:**
- F08: statement payments, card payment transactions and the card screen (replaces the card statement section)
- F10: linked deposit and withdrawal operations and the Pots screen (replaces the Reserva page)
- F12: Settlement screen with entries, balance per currency and Settle (replaces Controle Mãe)

**Capabilities:**
- **Navigation:** CashFlow menu = Accounts (the CashFlow entry point), Monthly, Annual summary, Mensais, Investment snapshots. Admin CashFlow menu = Accounts, Categories, Income sources, Investment accounts, Recurring bills.
- **Monthly becomes an overview:** month picker, default group summary (F04), category totals, income totals per source, tithe, the banks and cards grids and F16's All transactions grid. All entry (expense, income, transfer, reconcile, card statements) lives on the account screen: the Bank expenses, Credit card expenses, Income and Bank tabs go, the cards grid loses Mark paid, Unmark and due-date and Active editing, and Monthly's list of every bank's adjustments goes (the account screen shows them per bank). Each bank and card row links to its account screen at the viewed month. The tithe carry-forward checkbox stays, since it is a monthly tithe setting, not account entry (user decision 2026-11-08).
- **Retired:** Reserva page, Controle Mãe page, Monthly's entry and bank/card sections, Admin Banks, Admin Credit cards (Admin Reserve buckets already went in F10), and the API endpoints only they used (exact list fixed by grep in the spec; the OpenAPI snapshot and generated types updated). Routes the account screen still uses stay as they are: `/expenses` writes and move-to-statement, `card-statements/{id}/mark-paid` and `unmark-paid`, `reserve/movements` edit and delete, and `/incomes` (user decision 2026-11-08). Balance adjustments move from `/banks/{id}/adjustments` to an account route first, since the account screen's Reconcile and adjustment edits use them. The readers of `GET /banks` and `GET /credit-cards` that stay (the account screen's pickers, the statement payer list, Mensais, Integrations and Investment accounts) read `/accounts` before those routes go. Old routes redirect: `/cashflow/reserva` → the first Pots account in file order, `/cashflow/controle-mae` → the first Settlement account in file order, active or not, as the API's single-account rules pick them (the Reserve-buckets redirect follows the same rule); admin routes → Admin → Accounts (user decision 2026-11-08).
- **Due dates per statement:** due-date editing moves onto the card's Statements tab before Admin Credit cards and Monthly's Card tab retire: a "Due date" action on each unpaid statement row sets or clears that statement's date through an account route, and the calendar sync runs on every save as today. Clearing a date clears only that statement, replacing F07's rule that clearing a card's due date clears every statement's date; setting a date still clears later statements' dates (user decision 2026-11-08).
- **Not carried over:** Controle Mãe's list from a chosen date across months and its all-time totals row (the Settlement header shows the balance; the month picker browses entries), and the Reserva page's split percentage warning, "Total split" rows and all-time movement list (F10's operations group a split, Manage pots refuses a split that doesn't total 100%, and the month picker browses) (user decision 2026-11-08).
- **Removed code (design doc's list):** the 4 old balance calculations (already replaced), name-string joins, the fixed-name Reserva lookups, the duplicated card filter, client-side summary maths, single-instance Mãe/Reserva code, and the per-type pages.
- **E2E journeys** (Playwright, `Financial.Web/tests/e2e`): add-expense moves to the account screen; new smoke journeys: pay a card statement, deposit into pots from a manual deposit, settle a Settlement account. Test seed data contains one account per template: the existing seed (`Tests/Financial.Api.Tests/TestData/data-cashflow.test.json`) gains a card with an unpaid statement and a Settlement account with entries (user decision 2026-11-08).
- **Parity while routes retire:** parity reads several routes F13 retires; the baseline build keeps them, and each PR that retires one gives parity's current side a reader on its replacement, mapped to the same figure names, so every run stays at 0 differences (user decision 2026-11-08).
- **Delivery:** 4 stages, about 10 PRs: moves first (adjustments route, per-statement due dates, readers off `/banks` and `/credit-cards`), then Monthly as an overview with the menus, then one retired area per PR (Controle Mãe, Reserva, Admin Banks with `/banks`, Admin Credit cards with `/credit-cards`, `/transfers` and Monthly's reads), then E2E, docs and the final parity run. Files a PR deletes don't count toward the PR size limit (user decision 2026-11-08).
- **Docs:** `context.md`, README, `data/data-cashflow.example.json`, `docs/ui/` references to retired pages, and the design document's status updated.
- **Final parity run** on the latest live copy, through every migration step the copy still needs (up to V5), is the go-ahead for the final deploy. Every deploy, this one and the earlier ones after a feature's last stage, follows the same steps, run by the user: stop the running app, so it can't save its copy back to Drive; download `data-cashflow.json` from Google Drive and keep it as the backup; `migrate --input <download> --output <new>`; upload `<new>` to Drive; `scripts/deploy.ps1` and start the app; tag the deployed commit `p60-deployed-<feature>`.

**Experience:**
- Opening CashFlow lands on Accounts; Monthly shows the overview with a link per account row to its account screen; bookmarks to retired pages land on the matching account screen.

**Error Handling:**
- Redirect target account missing (no Pots or no Settlement account): the redirect lands on the Accounts page with "That page moved to the account screen."
- Deploy run on an un-migrated file: the F02 version guard stops the API with its message.

### F14. Accounts Page by Template and Card Totals

Added 2026-10-30 at the user's request, after F09's deploy; built before F10 and F11, which extend its grids.

**Consumes:**
- F05: Accounts page and account screen header
- F07: card accounts and their owed balance
- F08: stored statements and their paid status
- F09: Pots accounts and the Other accounts endpoint

**Provides:**
- Accounts page grids per template (used by F10, which makes the Pots rows links, and F11, which adds the Settlement grid)
- Each card's next statement to pay and total owed, on the Accounts page and the card screen

**Capabilities:**
- **One grid per template:** the Accounts page shows one grid per template in a fixed order (Banks, Credit cards, Pots, then Settlement from F11), replacing the "Default group" and "Other accounts" sections. A template with no listed account this month gets no grid. Each grid keeps the membership rule (active accounts, plus an inactive one with a non-zero month-end balance or a record that month), name order and the Inactive badge; the Template column goes, since the heading names it. The page stays on the current month with no month picker (user decision 2026-10-30). The page reads one grouped endpoint, and F09's Other accounts endpoint is removed.
- **Columns and totals per currency:** Banks: Account, Currency, Balance (with Round-up and Cashback from P64/P65); footer row "Bank total". Credit cards: Account, Currency, "<Mon yyyy> statement" (the chosen month's statement, "Paid" once paid), Next statement, Total owed; footer row "Card total" with the month's open statements and the net owed (credit on one card nets against what another owes, F15). Pots: Account, Currency, Balance; footer row "Pots total". Each total sits in a footer row under its own column, one row per currency. Groups list alphabetically by account type and accounts by name, as in the account screen's picker (2026-11-24). Bank and card rows open the account screen; Pots rows stay plain text until F10. A card row no longer shows the month-end owed balance: in the current month it repeats the total owed.
- **Next statement:** the card's oldest statement month that still has an unpaid charge (from F15, the oldest with an amount to pay above £0, refunds and carried credit included), shown as its month and unpaid total ("Oct 2026 · £512.30"), or "—" when the card has no unpaid charge. Empty unpaid statements are skipped (user decision 2026-10-30). *Why:* it is the amount due next; the current month's statement is usually still collecting charges (user decision 2026-10-30).
- **Total owed:** every unpaid charge on the card, whatever its date or statement month (today's accumulated outstanding on Monthly's Card tab). It doesn't depend on the viewed month.
- **Card screen header:** "Owed at end of <Month yyyy>" (the month-end owed balance from F07, which changes with the month) and "Total owed now" (which doesn't), each labelled (from F15, "<Month yyyy> statement" and "Total owed").
- **Parity:** the new card figures are mapped to today's card figures in the figure map (mapping fixed in the spec). Monthly and its summary are unchanged.

**Experience:**
- Accounts → "Banks" (Barclays · GBP · £1,234.56 … Bank total GBP), "Credit cards" (BA Amex · GBP · Oct 2026 · £512.30 · £740.12 … Total owed GBP, "Net owed GBP" from F15), "Pots" (Reserva · GBP · £704.08 … Pots total GBP).
- BA Amex screen on September 2026 → header "Owed at end of September 2026 £154.04 · Total owed now £740.12"; switching to October changes only the first figure.
- States as today: one loading state and one error with Try again for the whole page.

**Error Handling:**
- A card with no unpaid charge: Next statement "—".
- Load failure: the page's error with Try again; no grid shows partial data.

### F15. Card Refunds and Credit

Added 2026-11-04 at the user's request, after F10's deploy, from cases met on real cards: a refund after its statement was paid, a refund larger than its statement's charges, the issuer paying a credit back to the bank, and months with no card use whose statement is £0. Built before F11.

**Consumes:**
- F05: account screen shell and its action forms
- F07: card accounts and card charges
- F08: statements, statement payments as linked transfers, the Statements tab, the pair rule bank → card
- F14: each card's next statement to pay and total owed

**Provides:**
- Card refunds, credit carried between statements, credit refunded to a bank, and settled £0 statements on the card screen, Monthly's Card tab, the Accounts page and the due reminders (used by F13)

**Capabilities:**
- **Add refund:** a card action next to Add charge, for accounts with `HasStatements`. The user enters a positive amount, date (not in the future), description and category; it is saved as a card charge with a negative value, so there is no new record type and the data file stays V4. It follows Add charge's statement-month rules, so a paid statement stays locked and a refund for a purchase on a paid statement lands on an open one, as on the real card. It lowers its category's spend in its statement month and the card's owed balance. The card's grids show it as a refund with a positive amount (user decision 2026-11-04).
- **Amount to pay and credit:** a statement's amount to pay is its charges (refunds counting negative) less any credit carried from earlier statements. When that is £0 or below, nothing is due, and anything below £0 is credit that carries to the next statement and lowers its amount to pay, continuing while the credit is larger. The credit ends when later charges use it up or when it is refunded to a bank. The exact rule is fixed in the spec (user decision 2026-11-04).
- **Settled £0 statements:** a statement whose amount to pay is £0 or less counts as settled: status "Nothing due", no Pay action, no payment-due banner and no calendar reminder. Nothing is stored; adding a charge that brings it above £0 makes it Unpaid again. Monthly's Card tab shows the same status until F13 (user decision 2026-11-04).
- **A statement for every month:** the card's Statements tab lists every month from the card's first statement to the current month (and any later month with charges), months without charges shown as £0 "Nothing due". These rows are worked out when read, not stored (user decision 2026-11-04).
- **Refund credit to bank:** a card action for a card in credit: amount (defaults to the credit, at most the credit), date (not in the future) and the bank that received it. It is saved as one transfer card → bank, linked to the card's credit like a statement payment is to its statement, through a new pair rule (`ReceivesPayments` card → bank that can receive transfers) allowed only through this action. It lowers the credit and the card's balance, and the bank shows a read-only "Card credit refund" row. It starts from the card, and from the bank as "Receive card credit", per the both-sides rule (user decision 2026-11-04).
- **Card totals:** F14's next statement becomes the oldest statement with an amount to pay above £0, and its total owed counts refunds and credit; a card in credit shows "Credit £x" instead of an owed amount.
- **Card header:** on a card, F14's "Owed at end of <Month yyyy>" becomes "<Month yyyy> statement": that month's amount to pay, with its status under it ("Unpaid"; "Paid 12 Nov 2026" with the amount paid; "Nothing due", with any credit carried). "Total owed now" becomes "Total owed": every unpaid amount, or "Credit £x" when the card is in credit. Bank headers are unchanged. *Why:* the month-end owed balance counts charges by purchase date, so on a card it equalled the total owed (BA Amex: 3,394.25 in both) (user decision 2026-11-05).
- **Parity:** the live data has no statement at or below £0 with charges and no refunded credit, so parity expects 0 differences; the spec maps any new figure.

**Experience:**
- BA Amex → Add refund → £40.00, 3 Nov 2026, "Shoes returned", Clothing → Save → the November statement drops by £40.00 and Clothing's November spend drops by £40.00.
- A £60.00 refund on a statement with £25.00 of charges → that statement shows "Nothing due" and December's amount to pay is £35.00 lower.
- Card in credit £35.00 → Refund credit to bank → Barclays, £35.00 → the card shows no credit and Barclays shows "Card credit refund +£35.00".
- Statements tab in a month without card use → that month's row reads "£0.00 · Nothing due" with no Pay.
- BA Amex screen on November 2026 → header "November 2026 statement £3,012.31 · Unpaid" and "Total owed £3,394.25"; switching to December shows December's statement and the same total owed.

**Error Handling:**
- Refund amount not above £0: the form shows "Amount must be greater than zero." and does not submit; a zero value that reaches the server gets the existing 400 "Value must not be zero." (spec decision, user 2026-11-05)
- A refund into a paid statement: F08's 400 "This charge's statement is paid; unmark it first."
- Refunding more credit than the card has: 400 "The card's credit is £35.00." (message fixed in the spec); with no credit the action is not offered.
- Editing or deleting a credit refund transfer through `/transfers` or `/accounts/transfers`: 409 (message fixed in the spec), as for payment transfers.
- Paying a statement that is settled: F08's 400 "There is nothing to pay on this statement."

### F16. Month Transactions View

Added 2026-11-04 at the user's request: a view of every transaction in a month across all accounts, filtered by category, which F13's read-only Monthly would otherwise lose with Monthly's Expenses section. Built after F15 and before F11.

**Consumes:**
- F05: the account-transactions reader behind every account screen's Transactions grid, and the account screen links
- F08: card charges by statement month and statement payment rows
- F10: pot transaction rows and operation links
- F15: refund rows on cards

**Provides:**
- The All transactions grid on Monthly (kept by F13 when Monthly becomes an overview)

**Capabilities:**
- **All transactions grid:** Monthly gains an "All transactions" tab, second after Summary, using Monthly's month picker and loading only when opened (user decision 2026-11-05). It lists the picked month's rows from every account (any template, active or inactive, an inactive one marked Inactive), as the account screens show them: a transfer, card payment or credit refund shows once on each side; a pot deposit shows its funding banks' expense rows and one pot transaction row per pot on the Pots account. One route returns the rows of all accounts, each with its account's id, name and currency, built from F05's account-transactions rows, so Settlement rows join when F12 ships (it adds a per-row currency for two-currency accounts) (user decision 2026-11-04; one route, spec decision).
- **Old settled card charges:** a card charge settled the pre-F08 way (moved to a bank) shows on both the bank and the card screens; the grid lists it once, on the card in its statement month, so category totals still match (user decision 2026-11-05).
- **Which month:** a row belongs to the month the category totals use: card charges and refunds by statement month, with the purchase date shown; every other record by its own date. Only expense-type rows (expenses, card charges and refunds, pot operations' bank expenses) carry a category, so a Category filter shows only those; filtered to one category, the grid's spend equals that category's line in Category totals (user decision 2026-11-04).
- **Columns:** Date, Account, Type, Description, Category, Amount (signed for that account, right-aligned); newest first; sortable.
- **Filters:** Category (the main one), Account and Type, with the column filter menus Monthly's Bank expenses and Credit Card expenses tabs use today. A footer shows the number of filtered rows and their total per currency (the sum of the Amount column, spending negative), and, when a Category filter is on, "Spend" with that total as a positive figure, the one Category totals shows (user decision 2026-11-05).
- **Read-only:** a row links to its account screen at that month (a Pots account on its Transactions tab), and a linked deposit or withdrawal row opens its operation there, which is its edit form as on the account screen (F10). Entry stays where it is today: Monthly's expense tabs and forms stay until F13 retires them, and from F13 the account screen is the only place to enter or edit.
- **Parity:** a new figure family reports, for every month, the grid's spend per category, mapped to the existing Category totals figure; parity expects 0 differences (user decision 2026-11-05).

**Experience:**
- Monthly → October 2026 → All transactions: "28 Oct · Barclays · Expense · Tesco · Groceries · −45.20 GBP", "2 Oct · BA Amex · Card charge · Amazon · Clothing · −39.99 GBP" (a charge on the October statement, dated by its purchase), "10 Oct · Barclays · Expense · Deposit to Reserva · Reserva · −90.00 GBP" and "10 Oct · Reserva · Pot transaction · October savings · — · +90.00 GBP" …
- Filter Category = Groceries → only Groceries rows, footer "12 rows · Total −412.37 GBP · Spend 412.37 GBP"; Spend is the same figure as Groceries in Category totals.
- States: loading, empty month ("No transactions in October 2026."), load error with Try again; a filter with no match says so and offers to clear the filters.

**Error Handling:**
- Load failure: the grid's error with Try again; the rest of Monthly still shows.
- A row whose account was deleted cannot occur (accounts in use cannot be deleted); an inactive account's rows still show, with the account marked Inactive.

## 7. Out of Scope

- **Card features:** partial payments, interest, fees, carry-over between statements and proper instalment purchases (Pay in 4 stays as 4 charges moved to their months).
- **Group features:** group management screens (create, edit, reorder groups) and group settlements (shared trip expenses across several people and currencies).
- **Templates:** user-defined templates and per-account capability lists.
- **Recurring bills:** remembering the bank and category used for a bill; changing `POST mensais/{id}/status` to refuse Paid.
- **Records history:** rebuilding past records into the new model (old paid charges stay bank expenses on their payment date; old deposits, withdrawal pairs and transfers stay unlinked).
- **Other contexts and controls:** the Investment bounded context, investment accounts as accounts, income sources, categories and recurring bills as accounts, Tithe as an account; lazy writes in the tithe and investment snapshot GETs.
- **Client and platform:** Web UI telemetry, a mobile or React Native client, mobile-specific layouts, a second front end.
- **Parity automation:** running the parity check in CI or as Playwright tests; parity uses scripts and a manual checklist.
- **Deployment:** deploying between a feature's stages, or before that feature's last parity run passes.
- **Currencies:** currencies other than GBP and BRL; automatic conversion of group totals across currencies; BRL banks, until category and income totals are per currency.
- **Warnings:** a warning when the Reserva total exceeds the Trading 212 snapshot.

## 8. Dependency Graph

### Part 1: Dependency Table

| # | Feature | Priority | Dependencies |
|---|---------|----------|--------------|
| F01 | Parity Toolkit | 1 | None |
| F02 | Account Model and Bank Migration | 1 | F01 |
| F03 | Generic Account-to-Account Transfer | 1 | F02 |
| F04 | Default Account Group and Summary Query | 1 | F02 |
| F05 | Bank Account Screen | 1 | F02, F03, F04 |
| F06 | Admin Accounts Page | 1 | F02 |
| F07 | Credit Card Template and Card Migration | 1 | F02, F04, F06 |
| F08 | Statement Payment and Card Screen | 1 | F05, F07 |
| F09 | Pots Template and Reserva Migration | 1 | F02, F06, F07 |
| F10 | Linked Deposit, Withdrawal and Pots Screen | 1 | F05, F09, F14 |
| F11 | Settlement Template and Mãe Migration | 1 | F02, F06, F09, F14 |
| F12 | Settlement Screen | 1 | F05, F11, F16 |
| F13 | Consolidated Navigation and Retirement | 1 | F08, F10, F12, F15, F16 |
| F14 | Accounts Page by Template and Card Totals | 2 | F08, F09 |
| F15 | Card Refunds and Credit | 2 | F08, F14 |
| F16 | Month Transactions View | 2 | F05, F08, F10, F15 |

F07 → F09 → F11 is a real ordering: their migration steps are sequential versions (V3, V4, V5) of one chain.

### Part 2: Foundation Features
These features set up shared project infrastructure. In a greenfield project they must be implemented sequentially before or alongside any feature that depends on them:
- **F01 Parity Toolkit** — the figures report, compare and screen checklist every later feature's Definition of Done runs
- **F02 Account Model and Bank Migration** — the `Account` aggregate, templates and capabilities, the shared balance calculation, the versioned `migrate` command, the version guard and the template-name architecture test every later feature builds on

### Part 3: Execution Waves
Features within the same wave can be built in parallel. A wave starts only after every feature in earlier waves is complete.

**Note:** When the "Foundation Features" part is present, foundation features cannot run in parallel in a greenfield project even if they appear together in a wave — they share scaffolding files and must be implemented sequentially until the base is in place.

- **Wave 1**: F01
- **Wave 2**: F02
- **Wave 3**: F03, F04, F06
- **Wave 4**: F05, F07
- **Wave 5**: F08, F09
- **Wave 6**: F14
- **Wave 7**: F10, F11, F15 (F15 is built before F11, at the user's request)
- **Wave 8**: F12, F16 (F16 is built before F11, at the user's request)
- **Wave 9**: F13

### Part 4: Priority levels
- **1** = Essential — product does not work without it
- **2** = Important — significant value addition
- **3** = Desirable — incremental improvement

### Part 5: Diagram

```mermaid
graph TD
  F01[F01 Parity] --> F02[F02 Accounts]
  F02 --> F03[F03 Transfer]
  F02 --> F04[F04 Summary]
  F02 --> F06[F06 Admin]
  F02 --> F05[F05 Bank screen]
  F03 --> F05
  F04 --> F05
  F02 --> F07[F07 Cards]
  F04 --> F07
  F06 --> F07
  F05 --> F08[F08 Card screen]
  F07 --> F08
  F02 --> F09[F09 Pots]
  F06 --> F09
  F07 --> F09
  F05 --> F10[F10 Pots screen]
  F09 --> F10
  F02 --> F11[F11 Settlement]
  F06 --> F11
  F09 --> F11
  F05 --> F12[F12 Settle screen]
  F11 --> F12
  F16 --> F12
  F08 --> F14[F14 Accounts by template]
  F09 --> F14
  F14 --> F10
  F14 --> F11
  F08 --> F15[F15 Card refunds]
  F14 --> F15
  F15 --> F13
  F05 --> F16[F16 Month transactions]
  F08 --> F16
  F10 --> F16
  F15 --> F16
  F16 --> F13
  F08 --> F13[F13 Consolidation]
  F10 --> F13
  F12 --> F13
```

## 9. Acceptance Criteria

### F01. Parity Toolkit
- [x] Tag `p60-baseline` exists on the `main` commit where F01 starts
- [x] `Invoke-Parity.ps1 -Step All -LiveCopy <copy>` runs Baseline, Migrate, After and Compare and ends with 0 differences when the working tree has no behaviour change
- [x] Changing one figure in the after copy by hand makes Compare print that figure's path, before and after values and exit with code 1
- [x] The report contains every figure family listed in F01 Capabilities for every month from the first month with a record to the later of the current month and the last month with a record
- [x] Passing `data/data-cashflow.json` as `-LiveCopy` is refused before anything runs
- [x] Port 8080 or a busy port is refused before anything runs
- [x] The live copy's SHA-256 is identical before and after a run
- [x] Both API processes are stopped and the temp worktree removed after success and after a failed build
- [x] `scripts/parity/README.md` and `screen-checklist.md` exist and describe every command and figure

### F02. Account Model and Bank Migration
- [x] **P60-F02-account-model-and-bank-migration-01** `migrate` upgrades a V1 copy of the live data to V2: 3 bank accounts with the same Ids, names, opening balances, start dates and round-up settings; `Version` = 2
- [x] **P60-F02-account-model-and-bank-migration-02** Running `migrate` on a V2 file leaves it byte-for-byte unchanged
- [x] **P60-F02-account-model-and-bank-migration-03** `migrate` refuses `data/data-cashflow.json` as input or output and writes nothing
- [x] **P60-F02-account-model-and-bank-migration-04** A fresh spreadsheet import writes the current version with the banks as Bank-template accounts (same names and opening balances as before F02), and the API starts on it
- [x] **P60-F02-account-model-and-bank-migration-05** The API refuses to start on a V1 file with the version message; it starts on a V2 file
- [x] **P60-F02-account-model-and-bank-migration-06** The shared balance calculation returns the same balance as today for every bank and month, including months before the 2026-09-01 start date (opening amount only)
- [x] **P60-F02-account-model-and-bank-migration-07** Records dated before the balance start date still count in category totals and history
- [x] **P60-F02-account-model-and-bank-migration-08** A Unit test per Bank capability runs against a minimal account with only that capability; one combination test covers the Bank template
- [x] **P60-F02-account-model-and-bank-migration-09** The architecture test fails when a production type outside the allow-list reads `Account.Template`, and passes on the feature's code; only its adapter class references ArchUnitNET
- [x] **P60-F02-account-model-and-bank-migration-10** `/banks`, `/transfers` and `/expenses` return the same shapes and values as before (OpenAPI diff limited to intended additions)
- [x] **P60-F02-account-model-and-bank-migration-11** Test seed and example data are V2 and the full test suite passes
- [x] **P60-F02-account-model-and-bank-migration-12** Parity run on the latest live copy: 0 differences; `/simplify` run; architecture-reviewer passed

### F03. Generic Account-to-Account Transfer
- [x] **P60-F03-generic-account-to-account-transfer-01** A bank → bank transfer through `POST accounts/transfers` lowers the source and raises the destination balance by the amount on its date
- [x] **P60-F03-generic-account-to-account-transfer-02** An account the pair rules don't allow as source or destination (a test account without the capability in F03; Card, Pots and Settlement once F07, F09 and F11 add them) is rejected with 400 and nothing saved
- [x] **P60-F03-generic-account-to-account-transfer-03** Same account on both sides is rejected with 400
- [x] **P60-F03-generic-account-to-account-transfer-04** Different currencies without a destination amount are rejected with 400; with it, each side moves by its own amount
- [x] **P60-F03-generic-account-to-account-transfer-05** `transfer-destinations` for a bank lists the other active banks only; `transfer-sources` the same for the receiving side
- [x] **P60-F03-generic-account-to-account-transfer-06** Existing transfers keep their amounts; `/transfers` returns the same data as before
- [x] **P60-F03-generic-account-to-account-transfer-07** A same-currency transfer stores no destination amount; loading and saving a file with only such transfers leaves it byte-for-byte unchanged
- [x] **P60-F03-generic-account-to-account-transfer-08** `/transfers` rejects a future date, a note over 200 characters, an inactive account and a pair not allowed, with the same messages as `accounts/transfers`
- [x] **P60-F03-generic-account-to-account-transfer-09** Contract tests cover the pair rules table; adding a pair in a test changes the destination list with no other code change
- [x] **P60-F03-generic-account-to-account-transfer-10** Parity: 0 differences; `/simplify` run; architecture-reviewer passed

### F04. Default Account Group and Summary Query
- [x] **P60-F04-default-account-group-and-summary-query-01** The default group lists the active Bank accounts ordered by name, plus an inactive one only for a month where it has a non-zero month-end balance or a record in that month
- [x] **P60-F04-default-account-group-and-summary-query-02** A newly created bank joins the default group with no other change; a Pots or Settlement account (from F09/F11) never does
- [x] **P60-F04-default-account-group-and-summary-query-03** The summary for any month returns each member's balance and round-up total equal to today's values
- [x] **P60-F04-default-account-group-and-summary-query-04** Totals are per currency; no figure in a different currency is added into another
- [x] **P60-F04-default-account-group-and-summary-query-05** Category totals sum, round-up total, income totals per source (grouped by income source Id) and total incoming equal the values Monthly computes today
- [x] **P60-F04-default-account-group-and-summary-query-06** Monthly's summary area loads from one summary request and performs no client-side sums of bank balances, round-ups, category totals or income totals (card outstanding moves in F07); bank rows match by account Id
- [x] **P60-F04-default-account-group-and-summary-query-07** Monthly's summary area shows loading, error with Retry and empty states
- [x] **P60-F04-default-account-group-and-summary-query-08** Parity: summary figures mapped to the F01 browser-computed figures, 0 differences; `/simplify` run; architecture-reviewer and ui-reviewer passed

### F05. Bank Account Screen
- [x] **P60-F05-bank-account-screen-01** The Accounts page lists the default group members with balances and per-currency totals; selecting one opens its account screen
- [x] **P60-F05-bank-account-screen-02** The picker switches account and keeps the selected month
- [x] **P60-F05-bank-account-screen-03** The header shows name, template, currency and the month-end balance equal to Monthly's value
- [x] **P60-F05-bank-account-screen-04** The Transactions grid lists every expense, income, transfer and adjustment of the account in the month, amounts signed and right-aligned
- [x] **P60-F05-bank-account-screen-05** The rendered actions are exactly the API's allowed actions for the account; a bank shows Add expense, Add income, Transfer to, Transfer from, Pay recurring bill, Reconcile (labelled Adjust balance)
- [x] **P60-F05-bank-account-screen-06** Each action opens one inline form above the grid; opening another with unsaved changes asks to discard
- [x] **P60-F05-bank-account-screen-07** Add expense saves, refreshes header and grid, and keeps the form open with the last date
- [x] **P60-F05-bank-account-screen-08** Pay recurring bill lists all unpaid UK bills and pays the chosen one through `POST mensais/{id}/paid` with this bank; the bill shows Paid on Mensais
- [x] **P60-F05-bank-account-screen-09** Edit and Delete on a row work; Delete asks for confirmation
- [x] **P60-F05-bank-account-screen-10** Loading, empty, validation, server error, saving, success and unsaved-changes states behave as specified
- [x] **P60-F05-bank-account-screen-11** Keyboard-only use reaches every control with visible focus; focus moves into an opened form and back to its action button on close
- [x] **P60-F05-bank-account-screen-12** At 320 px width the layout has no horizontal page scroll and meets `docs/ui/review-checklist.md`
- [x] **P60-F05-bank-account-screen-13** Old pages still work unchanged
- [x] **P60-F05-bank-account-screen-14** Parity: 0 differences and screen checklist rows for the bank screen ticked; `/simplify` run; architecture-reviewer and ui-reviewer passed

### F06. Admin Accounts Page
- [x] **P60-F06-admin-accounts-page-01** Creating a Bank account with name, opening balance, start date and round-up makes it appear in Admin → Accounts, the Accounts page and the default group, with no code change; its currency is GBP and any other currency is rejected with 400
- [x] **P60-F06-admin-accounts-page-02** A duplicate name (any case) is rejected with 409 shown under Name
- [x] **P60-F06-admin-accounts-page-03** Template and currency are read-only for an account with records; the API rejects a change with 400
- [x] **P60-F06-admin-accounts-page-04** Deleting an account with records returns 409 with the deactivate suggestion; deleting an unused account removes it
- [x] **P60-F06-admin-accounts-page-05** A deactivated account disappears from pickers, destination lists and new-entry forms (including Monthly's, Mensais's and Reserva's bank pickers) while its history and figures stay unchanged; editing a record keeps showing its own account
- [x] **P60-F06-admin-accounts-page-06** A new expense, income or balance adjustment on an inactive account, or an edit moving one onto it, is rejected with 400; deleting and same-account edits still work
- [x] **P60-F06-admin-accounts-page-07** Dialog states (loading, validation, server error, saving, unsaved changes) behave as specified and pass the review checklist
- [x] **P60-F06-admin-accounts-page-08** Parity: 0 differences; `/simplify` run; architecture-reviewer and ui-reviewer passed

### F07. Credit Card Template and Card Migration
- [x] **P60-F07-credit-card-template-and-card-migration-01** `migrate` upgrades V2 to V3: 5 card accounts with the same Ids and active flags; each card's due date on the statement of its month; charges, statements and investment accounts reference them; cards appear in the default group
- [x] **P60-F07-credit-card-template-and-card-migration-02** Missing statements for months with charges are created, paid only when all their charges are settled
- [x] **P60-F07-credit-card-template-and-card-migration-03** Adding a card charge, or editing a charge onto a card or into another month, creates that statement when it is missing
- [x] **P60-F07-credit-card-template-and-card-migration-04** A card account shows no actions and is refused with 400 as the payer of an expense, a recurring bill or a card statement
- [x] **P60-F07-credit-card-template-and-card-migration-05** A card used by charges, statements or an investment account cannot be deleted (Admin → Accounts and `/credit-cards`); card changes in Admin → Accounts update the calendar event
- [x] **P60-F07-credit-card-template-and-card-migration-06** Statement totals, outstanding and paid status are identical to today for every card and month
- [x] **P60-F07-credit-card-template-and-card-migration-07** Snapshot suggestions for card sources are identical (paid + unpaid charges of the month) *(since 2027-01-01 they are the card's total owed at the end of the previous month, see P44-F02)*
- [x] **P60-F07-credit-card-template-and-card-migration-08** The default group summary includes each card's statement-month outstanding and status, and the card outstanding total per currency; card balance shown as owed
- [x] **P60-F07-credit-card-template-and-card-migration-09** Monthly's card outstanding total comes from the summary; the browser no longer sums card statements
- [x] **P60-F07-credit-card-template-and-card-migration-10** Calendar due-date sync and the payments-due banner work against card accounts
- [x] **P60-F07-credit-card-template-and-card-migration-11** Creating a card in Admin → Accounts needs no code and adds it to the default group
- [x] **P60-F07-credit-card-template-and-card-migration-12** `/credit-cards` and `/card-statements` return the same shapes and values
- [x] **P60-F07-credit-card-template-and-card-migration-13** A fresh spreadsheet import writes the cards as Credit card accounts and the API starts on it
- [x] **P60-F07-credit-card-template-and-card-migration-14** Parity: 0 differences (each card's statement outstanding and status mapped to today's per-statement figures; the card balance, negated, equals accumulated outstanding in the current month); `/simplify` run; architecture-reviewer passed

### F08. Statement Payment and Card Screen
- [x] **P60-F08-statement-payment-and-card-screen-01** Paying a statement writes one bank → card transfer for its total, linked to the statement, with no category; charges keep their date, category and statement month
- [x] **P60-F08-statement-payment-and-card-screen-02** After payment the card's owed balance drops by the total and the bank shows one "Card payment" row that opens the statement
- [x] **P60-F08-statement-payment-and-card-screen-03** Category totals and tithe count every charge in its statement month, paid or not
- [x] **P60-F08-statement-payment-and-card-screen-04** Paying from the bank ("Pay card statement") produces the same records as paying from the card
- [x] **P60-F08-statement-payment-and-card-screen-05** Paying an already paid or empty statement is rejected and nothing is saved
- [x] **P60-F08-statement-payment-and-card-screen-06** Unmark on a transfer-paid statement deletes the transfer and sets it unpaid; on a legacy paid statement it restores today's reversal
- [x] **P60-F08-statement-payment-and-card-screen-07** Moving an unpaid charge to a later unpaid statement works; to a paid or earlier one returns 400
- [x] **P60-F08-statement-payment-and-card-screen-08** Card statement GETs write nothing to the data file and return stored statements only
- [x] **P60-F08-statement-payment-and-card-screen-09** Charges on a paid statement count as paid; adding a charge to it, moving one into it, deleting one, or changing a charge's date, value, card or statement month returns 400, while description, category and counts-as-tithe stay editable
- [x] **P60-F08-statement-payment-and-card-screen-10** Payment transfers are absent from the `/transfers` month list, and editing or deleting one through `/transfers` or `/accounts/transfers` returns 409
- [x] **P60-F08-statement-payment-and-card-screen-11** The Statements tab shows each statement's due date
- [x] **P60-F08-statement-payment-and-card-screen-12** A card's Transactions tab lists every charge of the viewed statement month, paid or not, with its purchase date
- [x] **P60-F08-statement-payment-and-card-screen-13** Card screen states, keyboard use and narrow layout pass the review checklist
- [x] **P60-F08-statement-payment-and-card-screen-14** Paying a statement stores the transfer's id on the statement with its paid status in one save; unmarking deletes that transfer and sets the statement unpaid in one save
- [x] **P60-F08-statement-payment-and-card-screen-15** Parity: 0 differences and card screen checklist rows ticked; `/simplify` run; architecture-reviewer and ui-reviewer passed

### F09. Pots Template and Reserva Migration
- [x] **P60-F09-pots-template-and-reserva-migration-01** `migrate` upgrades V3 to V4: Pots account "Reserva" with 5 pots keeping the bucket Ids, names, split % and active flags; category = "Reserva"; movements unchanged; auto-split income sources and split incomes name Reserva
- [x] **P60-F09-pots-template-and-reserva-migration-02** Each pot balance and the Reserva total are identical to today for every month
- [x] **P60-F09-pots-template-and-reserva-migration-03** The snapshot source names the Reserva Pots account and its suggestions are identical
- [x] **P60-F09-pots-template-and-reserva-migration-04** Renaming the "Reserva" category does not break deposits or withdrawals (no lookup of the "Reserva" category by name remains in server or web)
- [x] **P60-F09-pots-template-and-reserva-migration-05** An income from a source with a Pots account starts with the split ticked into that account; unticking it or choosing another Pots account is saved with the income, editing it recalculates into the same account, and a source without one offers no split
- [x] **P60-F09-pots-template-and-reserva-migration-06** Creating a second Pots account in Admin → Accounts needs no code and does not change Reserva's figures or snapshot suggestions
- [x] **P60-F09-pots-template-and-reserva-migration-07** A fresh spreadsheet import writes the Reserva Pots account with its pots and the API starts on it
- [x] **P60-F09-pots-template-and-reserva-migration-08** Parity: 0 differences apart from each month's snapshot source text, which now names the Pots account (values identical); `/simplify` run; architecture-reviewer passed

### F10. Linked Deposit, Withdrawal and Pots Screen
- [x] **P60-F10-linked-deposit-withdrawal-and-pots-screen-01** Saving a split-to-reserve income writes the income, the pot credits (90% of net, split by percentage) and one bank expense in the Pots account's category, in one save
- [x] **P60-F10-linked-deposit-withdrawal-and-pots-screen-02** Hand-split funding lines (up to 5) that add up are saved as one expense per bank; lines that do not add up are rejected with 400
- [x] **P60-F10-linked-deposit-withdrawal-and-pots-screen-03** A manual deposit with no funding lines credits the pots and writes no bank expense
- [x] **P60-F10-linked-deposit-withdrawal-and-pots-screen-04** Editing the income recalculates the deposit; deleting it removes every linked record
- [x] **P60-F10-linked-deposit-withdrawal-and-pots-screen-05** A withdrawal through a bank writes pot −X, bank −X in the Pots account's category and +X in the chosen category, linked; without a bank only the pot changes
- [x] **P60-F10-linked-deposit-withdrawal-and-pots-screen-06** A pot overdraft needs confirmation (409 without it)
- [x] **P60-F10-linked-deposit-withdrawal-and-pots-screen-07** Deposit and withdrawal can be started from both the bank and the Pots account and produce the same records
- [x] **P60-F10-linked-deposit-withdrawal-and-pots-screen-08** Legacy deposits and withdrawals keep today's edit and delete behaviour
- [x] **P60-F10-linked-deposit-withdrawal-and-pots-screen-09** A manual deposit into one pot, active or inactive, credits only that pot
- [x] **P60-F10-linked-deposit-withdrawal-and-pots-screen-10** Editing a split income saved before F10 rebuilds its pot movements and adds no bank expense
- [x] **P60-F10-linked-deposit-withdrawal-and-pots-screen-11** Deleting an old manual split removes only its own lines
- [x] **P60-F10-linked-deposit-withdrawal-and-pots-screen-12** The Reserva page's income split and withdrawal write linked records
- [x] **P60-F10-linked-deposit-withdrawal-and-pots-screen-13** Admin → Reserve buckets is retired; its route opens the Reserva account's Pots tab
- [x] **P60-F10-linked-deposit-withdrawal-and-pots-screen-14** Manage pots saves all pots together and rejects active splits that do not total 100.00
- [x] **P60-F10-linked-deposit-withdrawal-and-pots-screen-15** Pots screen states, keyboard use and narrow layout pass the review checklist
- [x] **P60-F10-linked-deposit-withdrawal-and-pots-screen-16** Parity: 0 differences and Pots screen checklist rows ticked; `/simplify` run; architecture-reviewer and ui-reviewer passed

### F11. Settlement Template and Mãe Migration
- [x] **P60-F11-settlement-template-and-mae-migration-01** `migrate` upgrades V4 to V5: Settlement account "Mãe" (BRL + GBP, 2 participants) with the 36 entries; positive entries paid by the user, negative by Mãe; amounts stored positive
- [x] **P60-F11-settlement-template-and-mae-migration-02** The Mãe BRL and GBP totals are exactly the same at stored precision before and after (live: R$167.8768 / £7.94214099); the 5 pound entries are recorded as paid in GBP
- [x] **P60-F11-settlement-template-and-mae-migration-03** Entries without a converted value keep it empty
- [x] **P60-F11-settlement-template-and-mae-migration-04** A new entry stores who paid, the original amount and, on a 2-currency account, the converted value at the entry date's rate
- [x] **P60-F11-settlement-template-and-mae-migration-05** Creating a GBP-only son account in Admin → Accounts needs no code and asks no currency per entry
- [x] **P60-F11-settlement-template-and-mae-migration-06** `controle-mae` endpoints return the same shapes and values; a values edit sets who paid from the sign and refuses missing, zero or opposite-signed values
- [x] **P60-F11-settlement-template-and-mae-migration-07** The Accounts page shows a Settlement grid with who owes whom per currency and no totals
- [x] **P60-F11-settlement-template-and-mae-migration-08** A fresh spreadsheet import writes the Mãe Settlement account with its entries and the API starts on it
- [x] **P60-F11-settlement-template-and-mae-migration-09** Parity: 0 differences; `/simplify` run; architecture-reviewer passed

### F12. Settlement Screen
- [x] **P60-F12-settlement-screen-01** The header shows the current balance in each currency with its direction (owes you / you owe / settled), a currency counting as settled when it rounds to 0.00 (test: `SettlementScreenAcceptanceTests.AccountDetail_Settlement_ReturnsCurrentBalancesPerCurrencyWhateverTheMonth`, `AccountHeader.test.tsx` "[AC P60-F12-settlement-screen-01] shows the current balance per currency with who owes whom, Settled when it rounds to 0.00")
- [x] **P60-F12-settlement-screen-02** Edit changes description, note, date, paid by, amount and converted value without recalculating it; the currency cannot change (test: `SettlementScreenAcceptanceTests.EditEntry_ChangesDetailsAndValues_KeepsCurrencyAndDoesNotRecalculateTheConvertedValue`, `SettlementEntryForm.test.tsx` "[AC P60-F12-settlement-screen-02] edits every field but the currency, which reads as text")
- [x] **P60-F12-settlement-screen-03** Settlement entries appear in the account transaction rows and F16's All transactions with their own currency; the footer totals them per currency (test: `SettlementScreenAcceptanceTests.Transactions_SettlementEntries_AreOneRowEachInTheirOwnCurrency_OnTheAccountAndInMonthTransactions`, `MonthTransactionsGrid.test.tsx`, `monthTransactionTotals.test.ts` and `AccountTransactionsGrid.test.tsx` [AC P60-F12-settlement-screen-03] cases)
- [x] **P60-F12-settlement-screen-04** Add entry asks for currency only on a 2-currency account and saves with the converted value at 2 decimals; a converted value rounding to 0.00 or a missing rate saves it empty with a warning naming the currency (test: `SettlementScreenAcceptanceTests.AddEntry_TwoCurrencies_StoresConvertedValueAtTheDateRateToTwoDecimals`, `…AddEntry_OneCurrency_NeedsNoCurrencyAndStoresNoConvertedValue`, `…AddEntry_ConvertedRoundsToZero_SavesItEmptyWithWarning`, `…AddEntry_NoRate_SavesItEmptyWithWarningNamingTheOtherCurrency`, `SettlementEntryForm.test.tsx` [AC P60-F12-settlement-screen-04] cases)
- [x] **P60-F12-settlement-screen-05** Settle pre-fills paid by, amount and, when the other currency points the same way, the converted value, so both totals round to zero after saving; it shows the implied rate as "1 GBP = R$x"; with opposite directions the confirmation states what remains (test: `SettlementScreenAcceptanceTests.Settle_PrefilledValues_LeaveEveryCurrencySettled`, `useSettlementEntryForm.test.ts` and `AccountScreenPage.test.tsx` [AC P60-F12-settlement-screen-05] cases)
- [x] **P60-F12-settlement-screen-06** Editing a Settle value so totals do not reach zero shows the leftover in the confirmation (test: `SettlementScreenAcceptanceTests.Settle_EditedValues_SaveAndLeaveTheRemainder`, `useSettlementEntryForm.test.ts` and `AccountScreenPage.test.tsx` [AC P60-F12-settlement-screen-06] cases)
- [x] **P60-F12-settlement-screen-07** Settle is disabled on a settled account (test: `SettlementScreenAcceptanceTests.AccountDetail_SettledAccount_DisablesSettleWithNothingToSettle`, `…Settle_SettledAccount_Returns400NothingToSettle`, `AccountActionBar.test.tsx` and `AccountScreenPage.test.tsx` [AC P60-F12-settlement-screen-07] cases)
- [x] **P60-F12-settlement-screen-08** Settlement screen states, keyboard use and narrow layout pass the review checklist (test: `SettlementEntryForm.test.tsx` and `AccountScreenPage.test.tsx` [AC P60-F12-settlement-screen-08] cases; ui-reviewer; browser check at 320 px)
- [x] **P60-F12-settlement-screen-09** Parity: 0 differences and Settlement screen checklist rows ticked; `/simplify` run; architecture-reviewer and ui-reviewer passed

### F13. Consolidated Navigation and Retirement
- [x] **P60-F13-consolidated-navigation-and-retirement-01** Opening CashFlow lands on Accounts; the menus match the F13 lists (test: `RootRedirect.test.tsx` "[AC P60-F13-consolidated-navigation-and-retirement-01] lands CashFlow on Accounts", `Sidebar.test.tsx` "[AC P60-F13-consolidated-navigation-and-retirement-01] shows the F13 CashFlow and Admin CashFlow menus")
- [x] **P60-F13-consolidated-navigation-and-retirement-02** Monthly shows only the overview (group summary, category totals, income totals, tithe, banks and cards grids, All transactions) with no entry forms; each bank and card row links to its account screen at the viewed month (test: `MonthlyPage.test.tsx` "[AC P60-F13-consolidated-navigation-and-retirement-02] shows Summary and All transactions with no entry forms", `CardsGrid.test.tsx` and `BanksGrid.test.tsx` "[AC P60-F13-consolidated-navigation-and-retirement-02] links each row to its account screen at the viewed month", `useMonthly.test.ts`)
- [x] **P60-F13-consolidated-navigation-and-retirement-03** A card statement's due date is set and cleared from the card's Statements tab; clearing one statement's date leaves the others, and the calendar sync runs on each save (test: `StatementDueDateAcceptanceTests.SetAndClear_OneStatement_LeavesTheOthersAndSyncsTheCalendarEachTime`, `StatementDueDateAcceptanceTests.Set_MonthWithoutAStatement_CreatesItWithTheDate`, `CardStatementsTab.test.tsx` "[AC P60-F13-consolidated-navigation-and-retirement-03] sets and clears a statement's due date")
- [x] **P60-F13-consolidated-navigation-and-retirement-04** Reserva, Controle Mãe, Admin Banks and Admin Credit cards pages are removed (Admin Reserve buckets in F10); their old routes redirect as specified (test: `routes.test.ts` "[AC P60-F13-consolidated-navigation-and-retirement-04] redirects every retired page address", `MovedPageRedirect.test.tsx` "[AC P60-F13-consolidated-navigation-and-retirement-04]" cases, `NavigationRetirementAcceptanceTests.Accounts_ReplacesPage_FirstPotsAndSettlementInFileOrder`)
- [x] **P60-F13-consolidated-navigation-and-retirement-05** The API endpoints only those pages used are removed, while the routes the account screen uses stay; the OpenAPI snapshot and generated types are updated (test: `RetiredRoutesAcceptanceTests.RetiredRoute_Returns404`, `RetiredRoutesAcceptanceTests.KeptRoute_StillAnswers`, `OpenApiContractTests`, `openapiFreshness.test.ts`)
- [x] **P60-F13-consolidated-navigation-and-retirement-06** No production code contains `Category.ReservaName`, `RESERVA_CATEGORY_NAME` or bank-name joins (test: `FixedNameLookupTests.Production_Source_Has_No_Fixed_Name_Lookups`; bank-name joins: the grep for `.bank ===` / `bankName ===` in `Financial.Web/src` finds only `useIncomeForm.ts`, which compares ids)
- [x] **P60-F13-consolidated-navigation-and-retirement-07** The E2E smoke journeys (add expense on the account screen, pay a card statement, manual pots deposit, settle) pass in the `web-e2e` job (test: `add-expense.spec.ts`, `pay-card-statement.spec.ts`, `pots-deposit.spec.ts`, `settle.spec.ts` in the `web-e2e` job)
- [x] **P60-F13-consolidated-navigation-and-retirement-08** `context.md`, README, example data and `docs/ui/` describe the account model (test: `AccountModelBankMigrationAcceptanceTests.ExampleData_HasOneAccountPerTemplate`; doc review in PR 4)
- [x] **P60-F13-consolidated-navigation-and-retirement-09** Final parity run on the latest live copy, through any migration step it still needs (none once it is V5): 0 differences and the full screen checklist ticked (test: final `Invoke-Parity.ps1 -Step All -LiveCopy …` run on the 2026-11-10 Drive download, V5: "Parity OK: 0 differences in 13,551 figures across 122 months", SHA-256 unchanged; screen checklist: rows browsed in #1218, B2, C2 and S5 browsed in the final-ticks PR, T1, T2 and S6 by `MonthTransactionsViewAcceptanceTests` and `monthTransactionTotals.test.ts`, N1 by AC 03's tests and #1207's browse, S2 by the Admin tests, C1 by the "Card statements" row)
- [x] **P60-F13-consolidated-navigation-and-retirement-10** `/simplify` run; architecture-reviewer and ui-reviewer passed (Definition of Done of every F13 PR)

### F14. Accounts Page by Template and Card Totals
- [x] **P60-F14-accounts-page-by-template-and-card-totals-01** The Accounts page shows one grid per template in the order Banks, Credit cards, Pots, with no grid for a template without listed accounts; each grid lists its accounts by name with the Inactive badge and its per-currency footer
- [x] **P60-F14-accounts-page-by-template-and-card-totals-02** Each credit card row shows its next statement to pay (oldest statement month with an unpaid charge: month and unpaid total, "—" when none) and its total owed
- [x] **P60-F14-accounts-page-by-template-and-card-totals-03** The card screen header shows "Owed at end of <month>" and "Total owed now"; changing the month changes the first and not the second
- [x] **P60-F14-accounts-page-by-template-and-card-totals-04** Bank and card rows open the account screen; Pots rows are plain text until F10
- [x] **P60-F14-accounts-page-by-template-and-card-totals-05** Parity: 0 differences with the new card figures mapped; `/simplify` run; architecture-reviewer and ui-reviewer passed

### F15. Card Refunds and Credit
- [x] **P60-F15-card-refunds-and-credit-01** Add refund saves a negative charge on the statement for its date; the card's owed balance and the category's spend in that statement month drop by the amount (test: `CardRefundsAndCreditAcceptanceTests.AddRefund_SavesNegativeCharge_LowersOwedAndCategorySpendInStatementMonth`)
- [x] **P60-F15-card-refunds-and-credit-02** A statement whose amount to pay is £0 or less shows "Nothing due", offers no Pay, and raises no payment-due banner or calendar reminder; a charge that brings it above £0 makes it Unpaid (test: `CardRefundsAndCreditAcceptanceTests.StatementAtOrBelowZero_IsNothingDueAndNotPayable_UntilAChargeRaisesIt`, `CardRefundsAndCreditAcceptanceTests.PaymentsDue_NothingDueMonthHasNoReminder_UntilAChargeRaisesIt`)
- [x] **P60-F15-card-refunds-and-credit-03** The Statements tab lists every month from the card's first statement to the current month, months without charges as £0 "Nothing due" (test: `CardRefundsAndCreditAcceptanceTests.AccountStatements_ListEveryMonthFromFirstChargeToCurrent_EmptyMonthsNothingDue`)
- [x] **P60-F15-card-refunds-and-credit-04** A credit from refunds lowers the next statement's amount to pay and keeps carrying while it is larger (test: `CardRefundsAndCreditAcceptanceTests.Credit_LowersNextAmountToPay_AndCarriesWhileLarger`)
- [x] **P60-F15-card-refunds-and-credit-05** Refund credit to bank writes one linked transfer card → bank, lowers the credit and shows on both accounts; it cannot exceed the credit, and the transfer cannot be edited or deleted through the transfer routes (test: `CardRefundsAndCreditAcceptanceTests.CreditRefund_WritesOneTransfer_LowersCredit_CappedAtCredit_TransferRoutesReturn409`, `CardRefundsAndCreditAcceptanceTests.CreditRefund_ShowsOnCardAndBankAsReadOnlyRows`, `CardRefundsAndCreditAcceptanceTests.ReceiveCardCredit_ListsCardsInCredit_AndWritesTheSameTransfer`)
- [x] **P60-F15-card-refunds-and-credit-06** F14's next statement and total owed account for refunds and credit; a card in credit shows "Credit £x" (test: `CardRefundsAndCreditAcceptanceTests.TemplateGroups_Card_NextStatementSkipsNothingDue_TotalOwedNetsCredit`)
- [x] **P60-F15-card-refunds-and-credit-07** The card screen header shows "<Month yyyy> statement" (that month's amount to pay with its status: Unpaid, the paid date and amount, or Nothing due with any credit carried) and "Total owed" (or "Credit £x"); bank headers are unchanged (test: `CardRefundsAndCreditAcceptanceTests.AccountDetail_Card_ReturnsViewedStatementFromTheLedger_AndKeepsBalance`)
- [x] **P60-F15-card-refunds-and-credit-08** Parity: 0 differences; `/simplify` run; architecture-reviewer and ui-reviewer passed

### F16. Month Transactions View
- [x] **P60-F16-month-transactions-view-01** Monthly's All transactions tab lists, for the picked month, the rows of every account as the account screens show them, card charges and refunds by statement month and every other record by its own date; an old settled card charge appears once, on its card (test: `MonthTransactionsViewAcceptanceTests.MonthTransactions_ListEveryAccountsRowsAsTheAccountScreens_SettledChargeOnceOnItsCard`, `MonthTransactionsGrid.test.tsx` "[AC P60-F16-month-transactions-view-01] lists every account's rows with account, type, category and signed amount")
- [x] **P60-F16-month-transactions-view-02** Filtering by category, account or type narrows the rows; the footer shows the row count and total per currency, and filtered to one category its Spend equals that category's Category totals figure (test: `MonthTransactionsViewAcceptanceTests.MonthTransactions_SpendPerCategory_EqualsCategoryTotals`, `MonthTransactionsGrid.test.tsx` "[AC P60-F16-month-transactions-view-02] filters by category, account and type, with count, total per currency and Spend", `monthTransactionTotals.test.ts` "[AC P60-F16-month-transactions-view-02] sums each currency into a Total and a Spend, currencies in code order")
- [x] **P60-F16-month-transactions-view-03** Each row links to its account screen at that month; a linked deposit or withdrawal row opens its operation (test: `MonthTransactionsViewAcceptanceTests.MonthTransactions_RowsCarryTheirAccountAndOperation`, `MonthTransactionsGrid.test.tsx` "[AC P60-F16-month-transactions-view-03] links rows to the account screen and operation rows to their operation")
- [x] **P60-F16-month-transactions-view-04** Loading, empty month, no filter match and load error states pass the review checklist; keyboard use and narrow layout too (narrow: rows stack and the grid adds no horizontal scroll; sort and filters are wide-screen only, as on every grid, user 2026-11-06) (test: `MonthTransactionsGrid.test.tsx` and `MonthlyPage.test.tsx` "[AC P60-F16-month-transactions-view-04] …"; screen checklist T3; ui-reviewer)
- [x] **P60-F16-month-transactions-view-05** Parity: 0 differences, including the new per-category spend figure for every month; `/simplify` run; architecture-reviewer and ui-reviewer passed (test: `Parity.test.ps1` monthTransactions cases; parity run 0 differences in 14,452 figures across 122 months)

### Cross-Feature Integration
- [x] **P60-CF-cross-feature-01** The parity commands and report from F01 run unchanged at the end of every later feature, extended only through the report and figure map (test: every feature's Definition-of-Done run of `Invoke-Parity.ps1 -Step All -LiveCopy …` with the same command line; figures added only through `Parity.psm1` and `figure-map.json`, pinned by `Parity.test.ps1`)
- [x] **P60-CF-cross-feature-02** Bank accounts and references created by F02 are the ones F03 transfers between, F04 summarises, F06 edits and F07 extends
- [x] **P60-CF-cross-feature-03** The shared balance calculation from F02 gives the balances shown by F04's summary and F05's header for the same account and month
- [x] **P60-CF-cross-feature-04** Records written by F03's transfer appear in F05's Transactions grid for both accounts and move both balances
- [x] **P60-CF-cross-feature-05** The `migrate` command from F02 runs the F07, F09 and F11 steps in one chain from V1 on a fresh live copy, and refuses to skip a step
- [x] **P60-CF-cross-feature-06** Card (F07), pot and Pots account (F09) and Settlement (F11) balances come from the F02 shared balance calculation; no other balance code remains
- [x] **P60-CF-cross-feature-07** The F02 architecture test passes with the Credit card, Pots and Settlement templates added by F07, F09 and F11
- [x] **P60-CF-cross-feature-08** The default group from F04 appears on F05's Accounts page and includes F07's cards after migration
- [x] **P60-CF-cross-feature-09** An account created through F06 appears in F05's picker and Accounts page; F07, F09 and F11 accounts are created through the same dialog (test: `AccountHeader.test.tsx` "lists an active Settlement account under Settlement in the picker", F11's Admin tests)
- [x] **P60-CF-cross-feature-10** F05's account screen shell hosts F08's Statements tab, F10's Pots tab and F12's Settlement header, with the shell's allowed-actions rendering extended only to show an action the API returns as disabled, with the API's reason (F12's Settle: "Nothing to settle.") (test: `AccountScreenPage.test.tsx`, `AccountActionBar.test.tsx` "[AC P60-F12-settlement-screen-07] keeps a disabled action focusable, does not run it, and describes it with its visible reason")
- [x] **P60-CF-cross-feature-11** F07's card accounts and charge filter give the statement totals F08 pays
- [x] **P60-CF-cross-feature-12** F09's Pots account category is the category F10's deposit and withdrawal expenses are written in
- [x] **P60-CF-cross-feature-13** F10's deposits and withdrawals carry one operation id each: editing or deleting one edits or deletes all its records in one save
- [x] **P60-CF-cross-feature-14** The V4 → V5 step from F11 runs only after F09's V3 → V4 step, which runs only after F07's V2 → V3 step
- [x] **P60-CF-cross-feature-15** F11's participants and currencies drive F12's paid-by choice, currency prompt and Settle pre-fill (test: `SettlementEntryForm.test.tsx`, `useSettlementEntryForm.test.ts`)
- [x] **P60-CF-cross-feature-16** After F13, every task that F08, F10 and F12 moved onto the account screen is no longer reachable from a retired page, and the old links redirect to it (test: `routes.test.ts`, `RetiredRoutesAcceptanceTests`, the E2E journeys `pay-card-statement.spec.ts`, `pots-deposit.spec.ts`, `settle.spec.ts`, checklist row N4)
