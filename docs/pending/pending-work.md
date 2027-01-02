# Pending work

Written 2027-01-02. This is the one list that says what is still open. Each item can be done in its own session, also at the same time as others. A session with no other context can start here: read down to the end of the overview, then only your item and the text at the top of its group.

## How to work on an item

1. **Check that it is free.** Its `Status` in the table is empty, and `git branch -a --list "*<branch>*"`, with the branch from the table, finds nothing. Otherwise pick a different item.
2. **Take it by creating the branch.** In the repo folder when nobody else works there, otherwise in a worktree: `./scripts/new-worktree.ps1 -Topic <topic> -Branch <branch>`. From the second worktree on, add free ports with `-ApiPort` and `-WebPort`: with the default ones, its web app would talk to the other session's API. All worktrees share the same branches, so the other sessions see it at once. Then write `Implementing` in its `Status` in the table, on that branch.
3. **Check the item against the code first.** "Checked" means the code was read on 2027-01-02. "From notes" means it comes from older notes and may be fixed already.
4. **Answer its open questions with the user** before building.
5. **Close it in its own pull request.** An item that ends with no other file changed is closed in the next pull request of any item. Change its `Status` line to `Done, <date>` or `Dropped, <date>, <reason>`, and its `Status` in the table to `Done` or `Dropped`; the branch name leads to the pull request. Don't touch other items or their rows. If two sessions closed items in neighbouring rows, Git reports a conflict: keep both changes.
6. **Something new turns up?** Add it at the end of its group with the next free number. Numbers are never reused, also not those already moved out of this file.

List what is not finished, including what the table shows as `Implementing`:

```powershell
Select-String -Path docs/pending/pending-work.md -Pattern '^Status: open' -Context 2,0 | ForEach-Object { $_.Context.PreContext[0] }
```

When many items are done, one small pull request moves them out of this file, while no other item is being worked on. Each becomes a row in `docs/completed/pending-work-done.md` (create it the first time): number, item, date, pull request or the reason it was dropped, and where it is described.

The rules in [CLAUDE.md](../../CLAUDE.md) apply to every item, first of all "Live data" and "GIT Policy". This repository is public: no amounts, names, addresses or details of an open weakness in this file.

## Overview

`Status` is `Implementing`, `Done` or `Dropped`. Empty means that nobody has started it.

| # | Item | Who or when | Branch | Status |
|---|---|---|---|---|
| | **Fixes** | | | |
| [W01](#w01-the-app-can-start-before-its-internet-proxy) | The app can start before its internet proxy | Ready | `fix/app-start-order` | Done |
| [W02](#w02-saves-at-the-same-instant-can-answer-with-an-error) | Saves at the same instant can answer with an error | Ready | `fix/parallel-saves` | Done |
| [W03](#w03-two-moderate-warnings-in-the-web-packages) | Two moderate warnings in the web packages | From 24 January 2027 | `build/minimatch-update` | |
| [W04](#w04-dialogs-show-the-browsers-own-text-when-the-connection-fails) | Dialogs show the browser's own text when the connection fails | Ready | `fix/dialog-network-error` | Done |
| [W24](#w24-a-refused-save-can-lose-another-one) | A refused save can lose another one | Ready | `fix/lost-parallel-saves` | |
| [W26](#w26-other-forms-that-show-the-browsers-own-text) | Other forms that show the browser's own text | Ready | `fix/form-network-error` | |
| | **Waiting for the user** | | | |
| [W05](#w05-three-choices-on-the-broker-allocation-tab) | Three choices on the broker Allocation tab | User decides first | `feat/allocation-tab-choices` | |
| [W06](#w06-reminder-for-the-security-check) | Reminder for the security check | User | none | |
| [W07](#w07-bitcoin-price-after-the-yahoo-fallback) | Bitcoin price after the Yahoo fallback | User | none | |
| [W08](#w08-git-sometimes-cant-write-its-files) | Git sometimes can't write its files | User investigates | none | |
| | **Cards** | | | |
| [W09](#w09-calendar-amount-goes-stale-when-a-statement-closes) | Calendar amount goes stale when a statement closes | Ready | `fix/calendar-amount-stale` | |
| [W10](#w10-unmark-the-statement-on-cards-that-track-part-payments) | "Unmark the statement" on cards that track part payments | Ready | `fix/tracked-card-wording` | |
| [W11](#w11-small-things-on-the-card-screens) | Small things on the card screens | After W10 | `fix/card-screen-polish` | |
| [W12](#w12-card-code-clean-up) | Card code clean-up | After W10 and W11 | `refactor/card-code-tidy-up` | |
| [W25](#w25-pot-withdrawals-that-move-the-money) | Pot withdrawals that move the money | Plan with the user first | `docs/pot-withdrawal-plan` | |
| | **Investments** | | | |
| [W13](#w13-small-things-on-the-investment-screens) | Small things on the investment screens | Ready | `fix/investment-screen-polish` | |
| | **Always-on app** | | | |
| [W14](#w14-jaeger-or-tempo-targets-and-memory) | Jaeger or Tempo, targets and memory | 8 January 2027, 10:00 | `chore/one-trace-store` | |
| [W15](#w15-know-when-the-computer-is-off-without-false-alarms) | Know when the computer is off, without false alarms | Ready | `feat/computer-off-alert` | |
| [W16](#w16-wake-the-computer-from-the-phone) | Wake the computer from the phone | User investigates first | `docs/wake-on-lan` | |
| [W17](#w17-flood-test-with-the-real-data) | Flood test with the real data | Needs the user's permission | `test/flood-real-data` | |
| [W18](#w18-a-list-of-allowed-sites-for-the-public-containers) | A list of allowed sites for the public containers | Ready | `feat/public-door-out` | |
| [W19](#w19-an-address-of-its-own-for-grafana) | An address of its own for Grafana | After W18 | `feat/grafana-own-address` | |
| [W20](#w20-look-again-at-the-container-image-alerts) | Look again at the container image alerts | Now and then | `build/image-alerts` | |
| | **Documents and tools** | | | |
| [W21](#w21-faster-local-checks) | Faster local checks | Ready | `chore/faster-checks` | |
| [W22](#w22-the-constitution-says-there-is-no-sign-in) | The constitution says there is no sign-in | Ready | `docs/constitution-sign-in` | Done |
| [W23](#w23-the-old-to-do-list) | The old to-do list | User says yes first | `docs/retire-old-list` | Dropped |
| | **Ideas, not planned** | | | |
| [Ideas](#ideas-not-planned) | Reimbursements, mobile, bank statements, side by side | Only when the user asks | | |

**What can run at the same time:** every item marked Ready, except these, which change the same files:

- W10, W11 and W12: one after the other.
- W05 and W13 both change the broker charts (`BrokerBreakdownCharts.tsx`): one at a time.
- W18 and W19 both change `infra/production`: one at a time.
- W14 changes the same files in `infra/observability` as W15 (alerts) and W19 (Compose file): not at the same time as either.

Suggested start: W24. W26 is small and can run beside it.

---

## Fixes

### W01 The app can start before its internet proxy

Status: Done, 2027-01-02

Checked. On 2026-12-31, during a deploy, the app started before `door-out` (Squid) was ready. It could not load the data from Google Drive, crashed once, and Docker started it again. This can happen in any deploy. The fix was waiting for the two versions side by side, which are postponed.

- **Where:** `infra/production/docker-compose.yml`. `app` has no `depends_on`, and `door-out` has no health check.
- **Ways to fix it:** (a) a health check on `door-out`, and `app` waits for it; (b) the app tries the first load again for a few seconds.
- **Know first:** Compose uses `depends_on` only when it starts the containers itself. When Docker restarts after the computer does, it is not used, so (a) alone covers deploys only.
- **Done when:** on a throwaway copy with test data, the app starts without a crash with `door-out` started late, both in a deploy and after a Docker restart. It reaches the installed app at the next deploy.

### W02 Saves at the same instant can answer with an error

Status: Done, 2027-01-02

From the attack test of 2027-01-01: with eight parallel saves to the same asset, one could answer 500 ("Collection was modified") although it was saved.

- **Where to look:** `InvestmentJsonRepository.ApplyAndSaveAsync` lets one save in at a time, but reads walk the same lists outside that gate. Probably the response is built from a list while the next save changes it. This comes from reading the code and is not proven: reproduce it first.
- **Check too:** `CashFlowJsonRepository` has the same kind of gate.
- **Done when:** a test that fails today passes, and parallel saves to one asset all answer correctly.

### W03 Two moderate warnings in the web packages

Status: open

Checked. `npm audit` shows 2 moderate warnings, in `minimatch` (up to 11.0.24) and `@isaacs/nonrecursive-glob-match` (up to 1.1.10). Both come in through development tools (ESLint, typescript-eslint, Stryker). CI fails only on High.

- **Not before 24 January 2027:** the fixed versions, 11.0.25 and 1.1.11, are from 25 December 2026, and `.npmrc` asks for packages at least 30 days old.
- **How:** raise the `minimatch` overrides in `src/Financial.Web/package.json`. Remove an override when its tool already asks for a fixed version.
- **Done when:** `npm audit` shows 0, lint, build and tests pass, and the next nightly mutation run passes.

### W04 Dialogs show the browser's own text when the connection fails

Status: Done, 2027-01-02, with W02

Checked. When a save fails because there is no connection, the dialogs that use `useDialogSubmit` show the raw browser error. Other forms say "Could not save. Check the connection and try again."

- **Where:** `src/Financial.Web/src/hooks/useDialogSubmit.ts` uses `getErrorMessage`. `getSaveErrorMessage` in `utils/formatters.ts` already has the right text.
- **Done when:** the admin dialogs show the same message as the other forms, with a test.

### W24 A refused save can lose another one

Status: open

Found while doing W02. When a save is refused or fails, the repository goes back to the last saved data and replaces every entity. A save that was waiting, and that looked up its entity before its turn, then changes the old copy: it answers OK but nothing is saved. It needs two saves at the same instant, one of them refused.

- **Fixed in W02:** changes to an asset's credits, transactions and manual prices, in `AssetMutationHelper`.
- **Left in Investment:** `AssetMoveService`, `PortfolioService.DeleteEmptyPortfolioAsync`, `FundQuotaRecalculationService`, and the automatic price in `AssetPriceLookupService`.
- **Left in CashFlow:** most updates and deletes, for example `IncomeService.UpdateIncomeAsync` and `ExpenseService.ConfirmExpenseAsync`. Checked in the code only.
- **How:** look the entity up inside `ApplyAndSaveAsync`. Passing the current data into its delegate would make that hard to forget. Letting the repository refuse a save that waited is smaller, but it also refuses correct saves and misses a lookup made long before.
- **Done when:** a test like `ParallelSavesTests` passes for both contexts.

### W26 Other forms that show the browser's own text

Status: open

Found while doing W04, in the code only. These save with `getErrorMessage`, so without a connection they show the raw browser error too: `useCredits`, `useTransactions`, `useMensais`, `useInvestmentSnapshots`, `usePriceHistory`, `useReportingCurrency`, `useTitheSettings` and `MoveAssetDialog`.

- **How:** use `getSaveErrorMessage` (or `getDeleteErrorMessage`) where they save, not where they load.
- **Done when:** each of them shows "Could not save. Check the connection and try again.", with a test.

---

## Waiting for the user

### W05 Three choices on the broker Allocation tab

Status: open

Left from the Broker Summary redesign ([#1867](https://github.com/ggibellato/financial/pull/1867) to [#1870](https://github.com/ggibellato/financial/pull/1870)). Questions for the user, with the app open:

1. Keep the line inside a line on each ARCA part's tab?
2. "Bucket" or "part"? Checked: the table header says "Bucket" and the text above it says "part" (`ArcaPanel.tsx`).
3. Should the chart choices stay when leaving the tab and coming back? Checked: they are kept in `BrokerAllocation.tsx` only, so they reset.

**Done when:** the three answers are built, or the user says to leave them as they are.

### W06 Reminder for the security check

Status: open

The [security check](../emergency.md#security-check-every-3-months) is due every 3 months, first on 31 March 2027. A link for a calendar reminder was given on 2026-12-31. **Done when:** the user confirms that the reminder is saved.

### W07 Bitcoin price after the Yahoo fallback

Status: open

[#1745](https://github.com/ggibellato/financial/pull/1745) added Yahoo as a second source because Google blocked the price. The notes have no confirmation that it works in the installed app. **Done when:** the user opens Bitcoin there and sees a recent price.

### W08 Git sometimes can't write its files

Status: open

From notes, since 2026-11-20: `git add`, `commit` or `fetch` sometimes fail with "unable to write file .git/objects: Permission denied". Trying again works. Folder permissions are fine. Suspects: the antivirus scanning `.git/objects`, or VS Code's Git running at the same time. The user wants to investigate it. Change no Git or antivirus settings without permission. **Done when:** the cause is fixed, or the user says it no longer happens.

---

## Cards

Left from the promotional offers work (P74). Rules: `docs/baseline/10-domain-cashflow.md`.

### W09 Calendar amount goes stale when a statement closes

Status: open

Checked that nothing on a timer syncs the calendar: it runs only after an edit or a manual sync. So when a statement closes and nobody edits anything, the event keeps the old amount. From notes: a month with only 0% offers and a minimum payment gets no event.

- **Where:** `CreditCardCalendarSyncService` in `Financial.CashFlow.Application`.
- **Question for the user:** sync once a day, at app start, or both?
- **Done when:** the event shows the right amount the day after closing, with no edit, and a month with only a minimum payment has an event.

### W10 "Unmark the statement" on cards that track part payments

Status: open

The texts are checked; where they show is from notes. Cards that track part payments have no unmark action for new statements, but some texts still say "Unmark the statement to change it".

- **Where:** `accountActions.ts`, `PotWithdrawalForm.tsx` and `PotsService.cs`.
- **Done when:** on a tracked card every such text says what the user can really do, and other cards keep today's text.

### W11 Small things on the card screens

Status: open

From notes, not checked again. Look at each one in the app first:

- Refund rows are tall when the status text is long.
- In the refund panel, an amount typed in a row that is not ticked is left out without a word. Question for the user: tick the row by itself?
- A negative amount entered with "New charge" says "Charge added".
- When a save fails after another form was opened, no message shows.
- At 375 px on Mensais, the "UK bills" heading covers rows of "Brasil bills".

**Done when:** each one is fixed or crossed out as no longer true.

### W12 Card code clean-up

Status: open

No change for the user. Checked unless noted:

- `AccountStatementDTO.DueDateEarliest` and `DueDateLatest` can be non-nullable. This changes the API contract: regenerate the snapshot and the types.
- `AccountDetailDTO` has no `StatementClosingDay`, so the web reads it from the accounts list.
- `ChangesPaidStatement` sits in `ExpenseService` and belongs in the `Expense` entity.
- `ChargeDescription` and `SettlementEntryDescription` both build "text with a badge".
- From notes: `CardRefundSuggestion` returns chosen targets that owe nothing.

**Done when:** each one is done or dropped with a reason in the pull request.

### W25 Pot withdrawals that move the money

Status: open

From the user's old list (`docs/app-todo.md`). Parts of it were built and reverted, because it did not work as the user expected. The user wants a better plan first, so that a withdrawal works fully both with a bank and with a card.

- **What the user wants:** the money moves as a transfer from the account that holds the pot money. Paid from a bank or savings account: at the withdrawal. Paid by card: when the card's balance is paid, with the expense itself staying as it is.
- **Today, paid from a bank:** two expenses on that bank, the money taken from the investment (negative) and the spend. There is no transfer.
- **Today, paid by card:** the pot goes down on the expense date. Paying the card moves no pot money. Until 2026-12-29 it wrote the money on the paying bank by itself. The user reverted that because the bank balance became too high: they move the money by hand.
- **Questions for the user:** what was wrong with what was built, with an example; does the app write the transfer by itself, or offer it for the user to confirm with the real date and amount; what happens with a part payment, an unmarked statement or a changed withdrawal; what happens to the entries already there.
- **Where:** `docs/baseline/10-domain-cashflow.md` §Pots, `PotsService`, `PotWithdrawal`, `CardInvestmentWithdrawals`. The earlier designs are in the PRDs P62 and P74 (F06).
- **Done when:** the user has approved a PRD with an example of each case. Building it is a new item.

---

## Investments

### W13 Small things on the investment screens

Status: open

- Checked: the Class list in the asset dialog shows code names ("RealEstate", "PrivateCredit"); the tree already says "Real estate".
- Checked: the broker Holdings note can read "Excludes 1 holdings". The wording comes from the P68 PRD.
- From notes: the price and balance history charts have no message when empty and don't show the currency.
- From notes: the "By segment" chart can spell a segment differently from the table when two portfolios use it.

**Done when:** each one is fixed or crossed out as no longer true.

---

## Always-on app

How the app runs: `infra/production/README.md`. How it is measured: `infra/observability/README.md`. What was finished before: [always-on-next-steps.md](../completed/always-on-next-steps.md).

How the user wants to work on these items:

- This is for learning. The user takes part in each step: a short summary first, then questions with options, pros and cons, and a recommendation.
- The user creates the configuration files and runs the commands, one step at a time. The assistant explains, tests first with test data and checks afterwards. The assistant writes the C#, scripts and documents, and the user reads them before any push.
- **Test before recommending.** Two ideas of 2026-12-25 looked right and failed or cost too much when tried.
- **Closed by default.** The user prefers one mechanism that closes everything and opens what is needed, over a list of things to block.

### W14 Jaeger or Tempo, targets and memory

Status: open

Scheduled in the Claude app as "Jaeger or Tempo, and review the targets" for 8 January 2027 at 10:00. It only reads and reports. Decide with the user and build in that same session, on the branch of this item: its figures are saved nowhere else. If it did not run, do this by hand:

- **Jaeger or Tempo.** Both hold the same traces. Choose one, then remove the other with its button, data source, exporter and volume. Compared so far: Jaeger has its own page and finds a new trace at once. Tempo lives inside Grafana, links to the logs both ways and uses less memory, but a new trace takes up to a minute to show in a search.
- **Targets** (`context.md` §Observability). Compare them with the data. Decide whether price reads stay in "95% of reads under 300 ms": they wait for other websites, and one price check lowers the figure.
- **Memory.** The app used about 230 MiB on 2026-12-25, and its container may use 1 GiB. Check the usual and highest use, then the limit and the memory alert.
- **Don't merge [#1850](https://github.com/ggibellato/financial/pull/1850) before that.** The newer Jaeger breaks its search in Grafana, and CI doesn't notice. If Tempo stays, close the pull request.
- **Done when:** one of the two is removed, the choice is in ADR-003, and the targets and the memory limit are confirmed or changed.

### W15 Know when the computer is off, without false alarms

Status: open

- **Nothing reports that the computer is off or offline.** The alert script could expect a regular signal and email when it stops. An outside monitor was rejected for now, because each planned sleep would be a false alarm: [ADR-005](../technical/adr/ADR-005-alert-emails.md). Building either one changes that decision.
- **"App is down" after the computer sleeps: not tested.** It fires when the health check has no data for 2 minutes, so waking the computer could send a false alarm. If it does, change the rule in `infra/observability/grafana/alerts.yaml`.
- **Question for the user:** is an email for each sleep acceptable?
- **Done when:** a sleep was tried and the alerts do what the user wants.

### W16 Wake the computer from the phone

Status: open

While the computer sleeps, remote access fails. The user will investigate Wake-on-LAN: whether the router or another always-on device at home can send the signal without opening a router port, and whether this computer wakes from it. After a restart, someone must still sign in to Windows before Docker starts.

**Done when:** it works and is described in `infra/production/README.md`, or the user drops it.

### W17 Flood test with the real data

Status: open

The limits on the public address were tried with test data only ([rule 16](../../infra/production/sign-in-rules.md)). This touches the installed app, so it needs the user's permission first, with the addresses that will be called. A copy of the data on a local port may be enough.

**Done when:** the result is in rule 16.

### W18 A list of allowed sites for the public containers

Status: open

Tailscale and the sign-ins can connect to the whole internet and to what this computer offers. A door out with a list of allowed sites, as the app has, would close that. Try first, in the test setup, whether Tailscale Funnel works through one.

**Done when:** the public containers reach only the listed sites, or the test shows it can't work and the reason is written down.

### W19 An address of its own for Grafana

Status: open

A flaw that runs a stranger's script inside Grafana could act in the app as the person signed in, because a browser treats `/grafana` and the app as one website. The way to close it is a public address of its own for Grafana. Question for the user: is a second Tailscale machine and a third sign-in worth it?

**Done when:** Grafana has its own address, or the user drops it.

### W20 Look again at the container image alerts

Status: open

They are Medium and Low, in Ubuntu packages that had no fixed version on 2027-01-01. A new build takes the fixes when Ubuntu has them ([how](../ci-affected-pipeline.md#security-scanning)). Keep what they say out of this public repository.

**Done when:** none is left, or the user accepts the rest.

---

## Documents and tools

### W21 Faster local checks

Status: open

The user asked on 2026-12-18 for quicker checks with the same quality. Part of it is done: the guides were shortened, and the CI run on `main` went from about 13.5 minutes to under 6. What is left is the time of one piece of work on this computer: repeated test runs, the full web test run, and the UI review.

**Done when:** one real change is timed before and after, and no check was dropped.

### W22 The constitution says there is no sign-in

Status: Done, 2027-01-02, with W02

Checked. `.specify/memory/constitution.md` still says "No authentication or authorization", and principle IV forbids it. The app has had a Google sign-in and two roles since December 2026 (ADR-006). Change it only with the `/speckit-constitution` skill. **Done when:** it describes the sign-in and the roles as they are.

### W23 The old to-do list

Status: Dropped, 2027-01-02, the user keeps the file

[docs/app-todo.md](../app-todo.md) is the user's old list. Its open ideas are copied below. Its last point, pot withdrawals through a bank or a card, is W25.

**Done when:** the user says yes and the file is deleted.

---

## Ideas, not planned

Start one only when the user asks. The bigger ones need a PRD first.

- **Two versions side by side**, then Kubernetes: postponed. [Details](#two-versions-side-by-side).
- **A reimbursement transaction:** one type that any account can allow, linked to a category and maybe to the original expense, in place of negative values.
- **A second app in the observability stack:** what must change is in `infra/observability/README.md` §Adding a second app.
- **Mobile:** investigate React Native.
- **Bank and card statements:** download or import them, and check them against what is in the app.
- **Investment statements:** the same check against the brokers.
- **Mutation check on pull requests:** run it only on changed web files. "Not now" on 2026-12-11. Raise it again only if the nightly run fails.

### Two versions side by side

**Postponed by the user on 2027-01-01, with no date.** Nothing depends on it. Work on it as described under [Always-on app](#always-on-app).

**Goal:** learn updates without downtime. Not needed for daily use.

**Decided by the user on 2026-12-29:** a blue-green update, not load balancing. One version serves everything until the other is ready to replace it.

**Why it is hard here:** each running copy holds the whole data in memory and saves whole files. Two copies at once overwrite each other. So the old one must stop accepting changes and save, then the new one loads, and only then does the traffic move. The old one keeps answering reads meanwhile. If the new one fails its check, the old one accepts changes again: nothing changed since it stopped, so nothing is lost.

**What it gains, measured on 2026-12-29:** a normal update costs about 15 seconds, so 40 in 28 days use about 10 of the 27 minutes the 99.9% target allows. The 99.00% shown that day comes mostly from the go-live and the days before it. The 7 minutes of 2026-12-28 were the import of the assets spreadsheet, the last import expected.

**What is missing:**

- a read-only mode in the API, and a message for it in the web app. P79 built the rule that refuses saves; the handover can reuse it;
- proof that the old version's last save reached Google Drive before the new one loads. Today's flush at shutdown gives up after 8 seconds without an error;
- a second app container, and Traefik switching between the two (it already stands in front);
- a deploy script that does these steps in order.

A release that migrates a data file can also keep reads running, but going back then means restoring the backup: [plan](../completed/app-instrumentation-and-always-on.md) §13. The update steps: plan §8 (ladder, step 3).

**The Kubernetes lab (k3d)** comes after it, with test data only. The installed app stays on Docker Compose.

**Done when:** an update during constant reading shows no failed request in Grafana, and no change is lost.
