# Pending work

Written 2027-01-02. This is the one list that says what is still open. Each item can be done in its own session, also at the same time as others. A session with no other context can start here.

## How to work on an item

1. **Check that it is free.** Its `Status` line says open; the table doesn't change when an item is done. Its branch name is in the table. If `git branch -a --list "*<branch>*"` shows it, another session has it: pick a different item.
2. **Take it by creating the branch.** In the repo folder when nobody else works there, otherwise in a worktree: `./scripts/new-worktree.ps1 -Topic <topic> -Branch <branch>`. From the second worktree on, add free ports with `-ApiPort` and `-WebPort`: with the default ones, its web app would talk to the other session's API. All worktrees share the same branches, so the other sessions see it at once.
3. **Check the item against the code first.** "Checked" means the code was read on 2027-01-02. "From notes" means it comes from older notes and may be fixed already.
4. **Answer its open questions with the user** before building.
5. **Close it in its own pull request** (an item with no branch: in any small one). Change only that item's `Status` line, to `Done, <date>`; the branch name leads to the pull request. Don't touch the table or other items: two sessions that change the same lines get a merge conflict.
6. **Something new turns up?** Add it at the end of its group with the next free number. Numbers are never reused.

List what is open:

```powershell
Select-String -Path docs/pending/pending-work.md -Pattern '^### W|^Status:'
```

When many items are done, one small pull request removes them from this file, while no other item is being worked on.

The usual rules apply to every item: live data is never touched, both reviews run before a push, and the user merges. This repository is public: no amounts, names, addresses or details of an open weakness in this file.

## Overview

| # | Item | Who or when | Branch |
|---|---|---|---|
| | **Fixes** | | |
| [W01](#w01-the-app-can-start-before-its-internet-proxy) | The app can start before its internet proxy | Ready | `fix/app-start-order` |
| [W02](#w02-saves-at-the-same-instant-can-answer-with-an-error) | Saves at the same instant can answer with an error | Ready | `fix/parallel-saves` |
| [W03](#w03-two-moderate-warnings-in-the-web-packages) | Two moderate warnings in the web packages | From 24 January 2027 | `build/minimatch-update` |
| [W04](#w04-dialogs-show-the-browsers-own-text-when-the-connection-fails) | Dialogs show the browser's own text when the connection fails | Ready | `fix/dialog-network-error` |
| | **Waiting for the user** | | |
| [W05](#w05-three-choices-on-the-broker-allocation-tab) | Three choices on the broker Allocation tab | User decides first | `feat/allocation-tab-choices` |
| [W06](#w06-reminder-for-the-security-check) | Reminder for the security check | User | none |
| [W07](#w07-bitcoin-price-after-the-yahoo-fallback) | Bitcoin price after the Yahoo fallback | User | none |
| [W08](#w08-git-sometimes-cant-write-its-files) | Git sometimes can't write its files | User investigates | none |
| | **Cards** | | |
| [W09](#w09-calendar-amount-goes-stale-when-a-statement-closes) | Calendar amount goes stale when a statement closes | Ready | `fix/calendar-amount-stale` |
| [W10](#w10-unmark-the-statement-on-cards-that-track-part-payments) | "Unmark the statement" on cards that track part payments | Ready | `fix/tracked-card-wording` |
| [W11](#w11-small-things-on-the-card-screens) | Small things on the card screens | After W10 | `fix/card-screen-polish` |
| [W12](#w12-card-code-clean-up) | Card code clean-up | After W09 to W11 | `refactor/card-code-tidy-up` |
| | **Investments** | | |
| [W13](#w13-small-things-on-the-investment-screens) | Small things on the investment screens | Ready | `fix/investment-screen-polish` |
| | **Always-on app** | | |
| [W14](#w14-jaeger-or-tempo-targets-and-memory) | Jaeger or Tempo, targets and memory | 8 January 2027, 10:00 | `chore/one-trace-store` |
| [W15](#w15-know-when-the-computer-is-off-without-false-alarms) | Know when the computer is off, without false alarms | Ready | `feat/computer-off-alert` |
| [W16](#w16-wake-the-computer-from-the-phone) | Wake the computer from the phone | User investigates first | `docs/wake-on-lan` |
| [W17](#w17-flood-test-with-the-real-data) | Flood test with the real data | Needs the user's permission | `test/flood-real-data` |
| [W18](#w18-a-list-of-allowed-sites-for-the-public-containers) | A list of allowed sites for the public containers | Ready | `feat/public-door-out` |
| [W19](#w19-an-address-of-its-own-for-grafana) | An address of its own for Grafana | After W18 | `feat/grafana-own-address` |
| [W20](#w20-look-again-at-the-container-image-alerts) | Look again at the container image alerts | Now and then | `build/image-alerts` |
| | **Documents and tools** | | |
| [W21](#w21-faster-local-checks) | Faster local checks | Ready | `chore/faster-checks` |
| [W22](#w22-the-constitution-says-there-is-no-sign-in) | The constitution says there is no sign-in | Ready | `docs/constitution-sign-in` |
| [W23](#w23-two-old-files-to-retire) | Two old files to retire | User says yes first | `docs/retire-old-lists` |
| | **Ideas, not planned** | | |
| [Ideas](#ideas-not-planned) | Reimbursements, mobile, bank statements, side by side | Only when the user asks | |

**What can run at the same time:** every item marked Ready, except these, which change the same files:

- W10, W11 and W12: one after the other. W12 also waits for W09.
- W01, W18 and W19 all change `infra/production`: one at a time.
- W14, W15 and W19 all change the Grafana files in `infra/observability`: one at a time.

Suggested start: W01, then W02. W04 and W22 are small and can run beside them.

---

## Fixes

### W01 The app can start before its internet proxy

Status: open

Checked. On 2026-12-31, during a deploy, the app started before `door-out` (Squid) was ready. It could not load the data from Google Drive, crashed once, and Docker started it again. This can happen in any deploy. The fix was waiting for the two versions side by side, which are postponed.

- **Where:** `infra/production/docker-compose.yml`. `app` has no `depends_on`, and `door-out` has no health check.
- **Ways to fix it:** (a) a health check on `door-out`, and `app` waits for it; (b) the app tries the first load again for a few seconds.
- **Know first:** Compose uses `depends_on` only when it starts the containers itself. When Docker restarts after the computer does, it is not used, so (a) alone covers deploys only.
- **Done when:** on a throwaway copy with test data, the app starts without a crash with `door-out` started late, both in a deploy and after a Docker restart. It reaches the installed app at the next deploy.

### W02 Saves at the same instant can answer with an error

Status: open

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

Status: open

Checked. When a save fails because there is no connection, the dialogs that use `useDialogSubmit` show the raw browser error. Other forms say "Could not save. Check the connection and try again."

- **Where:** `src/Financial.Web/src/hooks/useDialogSubmit.ts` uses `getErrorMessage`. `getSaveErrorMessage` in `utils/formatters.ts` already has the right text.
- **Done when:** the admin dialogs show the same message as the other forms, with a test.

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

The details, and how the user wants to work on these (one step at a time, as learning), are in [always-on-next-steps.md](always-on-next-steps.md). The status is only here.

### W14 Jaeger or Tempo, targets and memory

Status: open

Details: [section 4](always-on-next-steps.md#4-review-after-two-weeks). A scheduled task reads the data and reports on 8 January 2027 at 10:00. The branch is for what the user decides then.

- **Don't merge [#1850](https://github.com/ggibellato/financial/pull/1850) before that.** The newer Jaeger breaks its search in Grafana, and CI doesn't notice. If Tempo stays, close the pull request.
- **Done when:** one of the two is removed, the choice is in ADR-003, and the targets and the memory limit are confirmed or changed.

### W15 Know when the computer is off, without false alarms

Status: open

Two small things of [section 7](always-on-next-steps.md#7-small-things) that belong together: nothing reports that the computer is off or offline, and "App is down" was never tested after the computer sleeps. Question for the user: is an email for each sleep acceptable? **Done when:** a sleep was tried and the alerts do what the user wants.

### W16 Wake the computer from the phone

Status: open

Details: [section 7](always-on-next-steps.md#7-small-things). The user first finds out whether the router or another device at home can send the signal. **Done when:** it works and is described in `infra/production/README.md`, or the user drops it.

### W17 Flood test with the real data

Status: open

Details: [section 7](always-on-next-steps.md#7-small-things). The limits were tried with test data only. This touches the installed app, so it needs the user's permission first, with the addresses that will be called. A copy of the data on a local port may be enough. **Done when:** the result is in rule 16 of `infra/production/sign-in-rules.md`.

### W18 A list of allowed sites for the public containers

Status: open

Details: [section 7](always-on-next-steps.md#7-small-things). Not known: whether Tailscale Funnel works through such a proxy. Try that first, in the test setup. **Done when:** the public containers reach only the listed sites, or the test shows it can't work and the reason is written down.

### W19 An address of its own for Grafana

Status: open

Details: [section 7](always-on-next-steps.md#7-small-things). Needs a second Tailscale machine and a third sign-in. Question for the user: is it worth that? **Done when:** Grafana has its own address, or the user drops it.

### W20 Look again at the container image alerts

Status: open

Details: [section 7](always-on-next-steps.md#7-small-things). On 2027-01-01 they were Medium and Low, with no fixed version. A new build takes the fixes once Ubuntu has them. **Done when:** none is left, or the user accepts the rest.

---

## Documents and tools

### W21 Faster local checks

Status: open

The user asked on 2026-12-18 for quicker checks with the same quality. Part of it is done: the guides were shortened, and the CI run on `main` went from about 13.5 minutes to under 6. What is left is the time of one piece of work on this computer: repeated test runs, the full web test run, and the UI review.

**Done when:** one real change is timed before and after, and no check was dropped.

### W22 The constitution says there is no sign-in

Status: open

Checked. `.specify/memory/constitution.md` still says "No authentication or authorization", and principle IV forbids it. The app has had a Google sign-in and two roles since December 2026 (ADR-006). Change it only with the `/speckit-constitution` skill. **Done when:** it describes the sign-in and the roles as they are.

### W23 Two old files to retire

Status: open

- [authentication-alignment.md](authentication-alignment.md) is a prompt asking whether Calendar and Drive should sign in separately. Checked: they already do, each in its own project under `src/Integrations`.
- [../app-todo.md](../app-todo.md) is the user's old list. Its open ideas are copied below. Its last point, pot withdrawals through a bank or a card, was built and changed since then: confirm with the user that nothing is missing.

**Done when:** the user says yes and both files are deleted.

---

## Ideas, not planned

Start one only when the user asks. The bigger ones need a PRD first.

- **Two versions side by side**, then Kubernetes: postponed on 2027-01-01. [Section 6](always-on-next-steps.md#6-two-versions-side-by-side-then-kubernetes).
- **A reimbursement transaction:** one type that any account can allow, linked to a category and maybe to the original expense, in place of negative values.
- **Mobile:** investigate React Native.
- **Bank and card statements:** download or import them, and check them against what is in the app.
- **Investment statements:** the same check against the brokers.
- **Mutation check on pull requests:** run it only on changed web files. "Not now" on 2026-12-11. Raise it again only if the nightly run fails.
