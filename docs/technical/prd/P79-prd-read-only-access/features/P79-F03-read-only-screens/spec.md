# Technical Spec: P79-F03 Read-Only Screens

Complexity: medium, spread over many files. `Financial.Web`, its browser tests and the CI step that runs them. No API, DTO or data file change.

## 1. Technical Overview

**What:** The web app asks the server who is signed in before it shows anything. When saving isn't allowed, it shows no control that saves, no entry form and no page made only for changing data, and a "Read only" label stays in the top bar.

**Why:** The server already refuses a viewer's saves (F02). Without this feature the viewer would meet buttons that always fail.

**Included**
- The access answer, loaded once before any page, and the pages for an account that isn't on the list and for a page the viewer doesn't have.
- The menu, the label, and one rule, "can this person save?", used by every page.
- A browser test with the real access check on.

**Excluded**
- The public address switch and its label text: F04. The label is fixed text here; F04 makes it show the reason from the access answer.
- Turning the check on in the installed app: step 8 of the [remote access plan](../../../../../completed/remote-access-plan.md).
- What the app does when the sign-in expires: step 4 of that plan. Until then a 401 shows the server's message with Try again.

**Consumes:** the access answer (F01), the read-only rule (F02). **Provides:** the read-only screens to F04.

**Decided by the user on 2026-12-29**
- "Assets and insurance" isn't in a viewer's menu. It is only a form, and Reports → Assets and insurance shows the same figures, record by record. This changes criterion 01 of the PRD.
- The whole feature is one PR, over the file limits, with one commit per part.

## 2. Architecture Impact

```mermaid
flowchart TD
    open["The app opens"] --> ask["GET /access"]
    ask -- loading --> wait["Loading, no page and no menu"]
    ask -- "403 accessDenied" --> denied["This account can't open this app.<br/>with the email"]
    ask -- "any other failure" --> error["The error, with Try again"]
    ask -- answer --> shell["Menu, top bar and page"]
    shell --> can{"canSave?"}
    can -- Yes --> all["Everything, as today"]
    can -- No --> only["Read only label, shorter menu,<br/>pages without save controls"]
    only --> hidden{"Is the page only<br/>for changing data?"}
    hidden -- Yes --> message["This page is only for changing data."]
    hidden -- No --> page["The page"]
```

**Design checks** (`docs/rules/design.md`)

1. *Where it belongs:* presentation only. The server decides; the web app reads `canSave`.
2. *Layers and direction:* `Financial.Web` uses the existing endpoint. No back-end code changes.
3. *What keeps Domain clean:* nothing below the web app is touched.
4. *SOLID:* single responsibility, because one context answers "can this person save?" and pages only ask; open/closed, because a new page made for changing data needs only its mark in the menu tree.

## 3. Technical Decisions

| Decision | Chosen approach | Alternative considered | Trade-off |
|---|---|---|---|
| Where the answer lives | `context/AccessContext.tsx`: a provider in `App` that loads the answer with `useAsyncResource` and shows nothing else until it has it, and a hook `useCanSave()`. As in `useOperationRoute`, an `accessDenied` refusal is kept as data, with its email | A request per page | One request when the app opens. No button can appear and then go away |
| What components read | Only `useCanSave()`. No component reads the role | Passing a prop from each page | One rule for the whole app, as the PRD asks |
| `useCanSave()` with no provider | True | An error | About 100 test files render components alone, as the admin sees them. In the app the provider is always there, and the server refuses in any case |
| Hiding or disabling | The control isn't rendered | Disabled with a reason | The PRD's choice. A viewer has nothing to do with these controls |
| Pages only for changing data | A mark `onlyForChanges` on the entry in `navTree.ts`: the Admin category, Assets and insurance, Reporting currency, Tithe and Integrations | A list of routes a viewer may open | The menu and the page read the same mark, so they can't disagree. A new Admin page is covered by its category. `findNavLocation`, which the breadcrumb already uses, says whether the current page is marked |
| Row actions | `RowActionsCell` and `ActionsColumnHeader` render nothing when saving isn't allowed | A check in each of the 11 grids | One place. The Tax page, whose actions only open things, renders its own header, and `ActionsCell` with `IconAction` instead |
| Account actions | `AccountScreenPage` works with an empty list of allowed actions | A check in `AccountActionBar` too | One check: the bar already shows nothing for an empty list, and the lists that only forms need aren't loaded |
| Rows whose Edit only opens another screen | The column goes away for them too | Keep a link for those rows | A statement payment is one click away in the Statements tab. A column with a button in a few rows would be harder to read |
| Values shown inside a control | Shown as text: a bill's status as a badge; the tithe carry-in is already a line of the calculation, and its Included value is in the history | Hiding them | No information is lost |
| Forms opened by an address | `?edit=` and `?operation=` are ignored | Opening the form without Save | The addresses come from edit buttons a viewer doesn't have |
| Moving assets by dragging | The tree items aren't draggable and accept no drop | Hiding only the Move button | A drop saves without asking |
| Access that ends while the app is open | The API client tells the provider about any `accessDenied` answer, and the "can't open" page replaces everything | Waiting for the next time the app opens | F01's rule in the PRD: the next request shows that page |
| A role changed while the app is open | A refused save shows the server's message in its form. The screens change when the app is opened again | Reloading at the first refusal | The typed values stay, as the PRD asks |
| Browser test | The CI step turns the check on, with an access file it makes for the run, and Playwright sends the same headers as `door-in`. Every existing test runs as the admin and one new test as the viewer | Faking the access answer in the browser | It proves the web app and the server together, which no other test does. Local runs need the same settings |

## 4. Component Overview

All paths are under `src/Financial.Web/src/`, unless they say otherwise.

**Shell**

| File Path | New/Modified | Key Responsibilities |
|---|---|---|
| `api/financialApiClient.ts` | Modified | `getAccess()`; keeps `email` from a refusal; tells its listener about `accessDenied` |
| `api/accessDenied.ts` | New | Who listens to an `accessDenied` answer |
| `api/apiError.ts` | Modified | `email` on `ApiError`, `isAccessDenied` |
| `api/types.ts` | Modified | `AccessDto` alias |
| `context/AccessContext.tsx` | New | Loads the answer, chooses between loading, error, "can't open" and the app; `useCanSave()` |
| `components/PlainPage.tsx`, `components/PageCrash.tsx` | New, Modified | The layout of a page with a title, a text and one action, taken out of `PageCrash` and used by the two pages below |
| `components/AccessDenied.tsx` | New | "This account can't open this app." and the email |
| `components/ChangesOnlyPage.tsx` | New | The message for a page that isn't in the viewer's menu, with a link to the dashboard |
| `components/ReadOnlyLabel.tsx` | New | The "Read only" badge |
| `App.tsx`, `App.css` | Modified | The provider around the shell, the label in the top bar, the message in place of a marked page |
| `navigation/navTree.ts` | Modified | The mark, and the tree for a person who can't save |
| `components/Sidebar.tsx` | Modified | Uses that tree, on a phone too |

**Shared by many pages**

| File Path | What changes when saving isn't allowed |
|---|---|
| `components/grid/RowActionsCell.tsx`, `components/grid/ActionsColumnHeader.tsx` | Nothing rendered |
| `components/grid/ActionsCell.tsx` (new) | The layout of an actions cell, without the access rule: used by `RowActionsCell`, the statements and the Tax page |
| `hooks/useActionsColumnCount.ts` (new) | 0 instead of 1, for the cells that span a whole grid: both transaction grids, the statements and the Income tab |
| `components/StatusMenuButton.tsx` | The status as a badge with the same text and colour |
| `hooks/useRowEditRoute.ts` | Ignores `?edit=` |

**CashFlow**

| File Path | What changes when saving isn't allowed |
|---|---|
| `pages/AccountScreenPage.tsx` | Ignores `?operation=` and works with no allowed action |
| `components/AccountTransactionsGrid.tsx`, `components/MonthTransactionsGrid.tsx` | The spanning cells follow the shared column count |
| `components/AllAccountTransactionsGrid.tsx` | After Try again on "load more", focus goes to the grid, because the last row has no button |
| `components/CardStatementsTab.tsx` | No actions column, spanning cells included, and no "This card is inactive" bar, which only explains missing actions |
| `components/IncomeTab.tsx` | No "New income"; Clear filters stays. The spanning cells follow the shared column count |
| `components/TitheTab.tsx` | No carry-forward checkbox |
| `pages/MensaisPage.tsx` | No toolbar; empty text without the invitation |
| `pages/InvestmentSnapshotsPage.tsx` | No "Suggest values", and no actions column in the header, rows, total and widths |
| `components/AssetRecordsTab.tsx` | Empty text without the invitation and its link |

**Investments**

| File Path | What changes when saving isn't allowed |
|---|---|
| `components/InvestmentTree.tsx` | Nothing can be dragged or dropped |
| `components/DetailPanel.tsx` | No "Move…" and no "Delete portfolio"; Copy name stays |
| `components/TransactionsTab.tsx` | No "New transaction" and no "Recalculate quotas from CVM" |
| `components/BalanceTransactionsTab.tsx`, `components/CreditsTab.tsx`, `components/PriceHistoryTab.tsx` | No "New…" or "Add balance" button |
| `utils/balanceHistory.ts`, `utils/balanceTransactions.ts` | The empty texts gain a version without the invitation |
| `pages/CurrentValuesPage.tsx` | No "Save prices"; Check prices stays |
| `components/PriceCheckGrid.tsx` | The missing-value mark in place of the manual price field |
| `pages/TaxPage.tsx` | Nothing: it uses `ActionsCell` and its own header, so the shared rule doesn't reach it |

"Refresh price" stays: it reads the price, and F02 keeps the server from storing it.

**Browser test and documents**

| File Path | What changes |
|---|---|
| `src/Financial.Web/playwright.config.ts`, `tests/e2e/global-setup.ts`, `tests/e2e/people.ts` (new) | Send the admin's headers, taken from the environment; the setup stops when they are missing or the app's check is off |
| `src/Financial.Web/tests/e2e/viewer.spec.ts` | New: the menu and the accounts are `@smoke`, an Admin address runs nightly |
| `.github/actions/web-e2e/action.yml` | Makes the access file with a random secret and `example.com` emails, and turns the check on |
| `docs/ui/react.md`, `docs/ui/forms-data-and-visualisations.md` | How to write a page for a person who can't save, and which cell a grid with only reading actions uses |
| `docs/ci-affected-pipeline.md`, `docs/baseline/06-api.md`, `.claude/skills/testing-guide-Financial/references/e2e-environment.md` | What the web app does with the answer; the new settings of a local browser run |

## 5. Screens

**Texts**

| Where | Text |
|---|---|
| Top bar | "Read only" |
| Account not on the list | "This account can't open this app." and, below, "You are signed in as {email}." |
| Page only for changing data | "This page is only for changing data. Your access is read-only." and the link "Go to the dashboard" |
| Mensais, no bills | "No {area} bills yet." |
| Reports → Assets and insurance, no records | "No records yet." |
| Price history / balance history, empty | "No prices yet." / "No balance recorded yet." |
| Balance transactions, empty | "No deposits or withdrawals yet." |

**States of the access answer**

| State | What the screen shows |
|---|---|
| Loading | The usual loading state. No menu, no banner, no page |
| Answered | The app |
| Not on the list | The "can't open" page alone |
| Check can't be done (503), not signed in (401) | The server's message, with Try again |
| Server doesn't respond | "Couldn't check your access.", with Try again. Never the app |

**Label and layout.** The label is a Fluent `Badge`, outline, informative, with the words as text, so it doesn't depend on colour and a screen reader reads it as part of the top bar. It sits before the colour mode button and doesn't shrink; on a phone the breadcrumb gives way first. The two new pages use a heading and the `tokens` of the theme, in light and dark.

**Accessibility.** After the answer arrives, focus and the route announcement work as today. The "can't open" page takes focus on its title when it replaces the app. After Try again, focus goes to the first control of the app. An actions column that goes away takes its header, cells and width with it, so the number of cells in each row stays the same as the headers'.

## 6. Data Model and API

No change. `GET /api/v1/financial/access` and the refusal with `code` and `email` exist since F01.

## 7. Testing Strategy

Follow the `testing-guide-Financial` skill. `src/test/renderAsViewer.tsx` renders a component for a person who can't save, and `src/test/expectReadOnlyGrid.ts` checks a grid; every existing test keeps running as the admin, unchanged, which is the proof of criterion 08. Tests of `App` get an access answer in their API mock.

| Test File | Level | Target |
|---|---|---|
| `hooks/__tests__/useActionsColumnCount.test.tsx`, `hooks/__tests__/useRowEditRoute.test.tsx` | Unit | The answer for a viewer |
| `context/__tests__/AccessContext.test.tsx` | Unit | Each state of §5, access that ends later, retry |
| `__tests__/App.test.tsx`, `components/__tests__/Sidebar.test.tsx` | Unit | Menu, label, marked pages |
| The existing test file of each changed component or page | Unit and page | One "as a viewer" group each |
| `tests/e2e/viewer.spec.ts` | E2E | Every page of the viewer's menu, against the real server |

| Criterion | Tests |
|---|---|
| 01 | The viewer's menu has every Investments page, every CashFlow page except Assets and insurance, and Appearance; no Admin. On a phone too |
| 02 | Each changed component, as a viewer: none of its save controls by name, no form, no Actions header, and the same number of cells as headers. The browser test opens every page of the menu and every account tab, finds no button that saves, and sees no request other than GET and the search |
| 03 | As a viewer: filters on Income and on the month's transactions, loading more on the account screen, choosing a node of the investment tree, reading current prices and the actions of the Tax page. The browser test opens every tab. Sorting, the month picker and the colour mode were tried by hand: none of them depends on `canSave` |
| 04 | The browser test walks the pages once, through the menu. On each page it checks the label at desktop width, then at phone width on the same page |
| 05 | Each marked page opened by its address shows the message, and its own data is never requested. The old Admin addresses that redirect do too |
| 06 | `AccessContext.test.tsx`: in each state but "Answered", no menu, no page and no button but Try again |
| 07 | The same file: `accessDenied` at the start and during use |
| 08 | The existing tests, unchanged except for the access answer that `App` needs |
| CF-02 | As a viewer in the browser test: `canSave` is false, no save control is shown, and a direct save gets 403. As the admin: the existing journeys save |

`viewer.spec.ts` and the four questions for a browser test: it covers who may change the data; no lower test runs the web app and the server's check together; each page alone is tested lower; the seeded data and the access file are fixed. The direct save goes through Playwright's `request`, as in `historic-average.spec.ts`, so the rule of no console errors holds here too.

**By hand:** the app on local ports, with copies of the example data and the check on, as viewer and as admin: every page at desktop and phone width, in light and dark, with the keyboard, against `docs/ui/review-checklist.md`.
