# P79 Read-Only Access

## 1. Executive Summary

The app gets two roles: `admin`, who can do everything, and `viewer`, who sees everything and can change nothing. The user's wife is the first viewer, on her laptop and phone.

The app decides the role from the email that the sign-in in front of it passes on. The sign-in itself, with Google, is built in [remote-access-plan.md](../../../completed/remote-access-plan.md). This PRD is the part inside the app, and it comes first. It is built and tested without the sign-in, and it changes nothing in the installed app until the sign-in is live.

The server refuses every save by a viewer, whatever program sends it. The web app also hides what a viewer can't do, but that is for comfort, not protection. A switch uses the same rule to make the public address read-only for the admin too.

## 2. Problem and Opportunity

### The Problem

**The app has no users**
- Anyone who can open it can change or delete anything. The API has 95 addresses that save.
- The user's wife can't look at the household finances without also being able to change them by accident.

**Hiding buttons protects nothing**
- Every save is a plain web request. A person or program can send one without the web app.

**Some reads save**
- Opening a holding can record today's price, and the first visit to the tithe can store its start month. Refusing only the save requests would still let a viewer change data.

**A public address needs a quick brake**
- When a flaw is found in the sign-in, the only protection today would be to stop public access completely.

### The Opportunity

- **Two roles from one list:** the app knows who signed in and what that person may do.
- **Refused in the server:** a direct call to the API gets the same answer as the web app.
- **Reads stay reads:** a viewer sees every page, and nothing is recorded because of it.
- **A switch:** the public address becomes read-only for everyone, without a deploy.

## 3. Target Audience

### Primary Users

**The owner (admin)**
- Records everything in the app, from this computer and later from the phone.
- Decides who may open the app, and can end someone's access at once.

**The household viewer**
- Opens the app from a laptop or a phone to look at balances, spending and investments.
- Doesn't record anything, and shouldn't have to worry about breaking something.

### Behavioral Profile

Both sign in with their own Google account, and neither sees a technical message about roles.

## 4. Objectives

### Product Objectives

1. **Refuse** every change by a viewer in the server.
2. **Show** a viewer every figure, on pages with nothing that can't be used.
3. **End** a person's access without a deploy or a restart.
4. **Close** saving from the public address with one switch.

### Success Metrics

| Metric | Target |
|---|---|
| Addresses of the API that save when called directly as a viewer | 0 |
| Data files changed after every GET of the API is called as a viewer | 0 |
| Pages in the viewer's menu that fail to open | 0 |
| Save, add, edit or delete controls shown to a viewer | 0 |
| Time from an edit of the access list to its effect | Under 10 seconds |

## 5. User Stories

### F01. People and Roles

- As the admin, I want a list of emails and roles outside the repository, so I decide who opens the app.
- As the admin, I want to remove an email and have it take effect at once, so a lost phone or a changed decision is not a risk.
- As the system, I want to refuse a request with no known email, so a mistake in front of the app doesn't open the data.

### F02. Saves Refused by the Server

- As the admin, I want a viewer's save refused even when it is sent straight to the API, so hidden buttons are not the protection.
- As the viewer, I want every page to answer, including those that normally record a price, so I see the same figures as the admin.
- As the admin, I want my own saves never delayed or lost because a viewer is reading.

### F03. Read-Only Screens

- As the viewer, I want pages without entry forms and buttons I can't use, so I can just look.
- As the viewer, I want to see that my access is read-only, so I don't look for a missing button.
- As the admin, I want my screens unchanged.

### F04. Read-Only Public Address

- As the admin, I want a switch that refuses saves from the public address, mine included, so I can react to a flaw and still look at the data.
- As the admin, I want to keep saving from this computer while the switch is on.

## 6. Functionalities

### F01. People and Roles

**Provides:**
- The signed-in person's email and role (used by F02, F03, F04)
- The access answer: email, role, whether saving is allowed and, if not, why (used by F03)
- The access file, with its settings (used by F04)

**Capabilities:**
- Two roles, `admin` and `viewer`. An email has one role. Letter case and surrounding spaces in an email don't matter.
- The people are in an access file of their own, never in the repository. It can't be `appsettings.Production.json`, because `scripts/deploy.ps1` writes that file again at every deploy.
- The email comes only from the proof Google signed, in the `X-Google-Id-Token` header, which the sign-in sets and replaces when a browser sends one (until 2027-01-01: from `X-Forwarded-Email`).
- **The app trusts the email and address (F04) headers only from `door-in`.** The Collector and `door-out` share a network with the app and could send false ones straight to it. So `door-in` adds a secret value to every request, and the access file holds the same value.
- A setting says whether the app requires a known person. **It is off by default:** development, the tests, the test container and today's installed app work as they do now, with everyone as admin. It is turned on in the installed app together with the sign-in.
- With the setting on:

  | Request | Answer |
  |---|---|
  | No secret from `door-in`, or a wrong one | 401 for the API, Swagger and its document, whatever the other headers say |
  | Email on the list | Goes on, with its role |
  | Email not on the list | 403 for the API, Swagger and its document |
  | No email, or more than one | 401 for the API, Swagger and its document |
  | Any, while the access file can't be used | 503 for the API, Swagger and its document |
  | Health address | Always answers, with no email and no secret needed |
  | The web app's own files | Always answer; they hold no data |

- The list is kept in memory, read again only when the file changes, and checked on every request. A change applies in under 10 seconds, with no restart.
- An access file that is missing, unreadable, without an admin or without the secret refuses everyone, and the log says why. It never falls back to letting people in.
- When the setting is off, the app logs one warning at startup.
- `GET /api/v1/financial/access` gives the access answer to the web app. With the setting off, it answers admin with no email.
- Neither an email nor the secret is written to the app's logs, traces or metrics.

**Experience:**
- A person whose Google account passes the sign-in but isn't on the list sees one plain page: "This account can't open this app." with the email they used. No menu and no data.
- When access ends while the app is open, the next request shows that same page.

**Error Handling:**
- Email not on the list: 403 with the email used, for the page to show, and "This account can't open this app."
- No email: 401, "Sign in to open this app."
- No secret or a wrong one: the same answer as with no email, so it tells the caller nothing. The log says that the secret was the reason.
- Access file missing, or one that can't be used: 503, "The app can't check who may open it. Look at the app's log.", for the API, Swagger and its document. The "App is failing" alarm sends an email. The log names the setting of the file and the reason, never its content.
- An edit that breaks the file: everyone is refused until it is corrected.
- The web app can't get the access answer because the server doesn't respond: the usual load error with Try again. It never assumes admin.

### F02. Saves Refused by the Server

**Consumes:**
- F01: the signed-in person's email and role

**Provides:**
- The read-only rule, which decides whether a request may save (used by F03, F04)

**Capabilities:**
- **Refused by default.** Every request that may not save (a viewer's, or a public one while the switch of F04 is on) and isn't GET or HEAD is refused before it reaches the code that handles it, so a new address is protected without anyone remembering it.
- One exception: the account transactions search (`POST /accounts/{id}/transactions/search`) only reads and uses POST for its long filter. It carries an explicit mark. The withdrawal preview also only reads, but belongs to a form a viewer doesn't see, so it stays refused.
- The reverse also has an explicit mark: a GET that performs an action is refused like a save. Today these are the two that connect the calendar (`connect` and `callback`).
- **A read that may not save changes nothing, in memory or on disk.** Skipping only the file write isn't enough: a price kept in memory would be saved with the admin's next change. So the change itself is not applied. Each file is changed in one place, and the rule goes there:

  | File | Place |
  |---|---|
  | `data-cashflow` | `CashFlowJsonRepository.ApplyAndSaveAsync` |
  | `data-investment` | `InvestmentJsonRepository.ApplyAndSaveAsync` |
  | `data-fx-rates` | `FxRateJsonStore.SetRateAsync` |
  | Calendar connection | `CalendarConnectionStore` (save and delete) |

- The reads known to save today still answer a viewer with the right figures: the current price of a holding, the tithe, and any figure that needs an exchange rate not stored yet.
- The rule acts before the queue that sends files to Google Drive. A change the admin already made is saved, whoever sends the next request.
- Work that goes on after the answer, such as the calendar sync, keeps the permission of the request that started it. Work that no request started, such as loading and the last save at shutdown, is allowed.
- The CVM download cache isn't the user's data, so a viewer's read may still fill it.

**Experience:**
- A viewer never meets a refusal in normal use, because F03 hides the actions.
- A refused save changes nothing on the screen, and typed values stay.

**Error Handling:**
- A viewer's save: 403 with the code `readOnlyAccess`, "This account can only read. Nothing was saved."
- A role changed from admin to viewer while a form is open: Save gets the same answer.
- A viewer's read of a live price that can't be fetched: the same answer as for the admin.
- Each refusal is logged with its method and route, never the email or the content.

### F03. Read-Only Screens

**Consumes:**
- F01: the access answer with role, whether saving is allowed and why
- F02: the read-only rule

**Capabilities:**
- When saving isn't allowed, the web app doesn't show: add, edit, delete, move, reorder, confirm, mark and unmark, pay, settle, reset, sync and save controls; entry forms; row action menus that would be empty; and "Use" buttons of suggestions.
- What stays: filters, sorting, month and year pickers, search, expanding rows, tabs, charts, currency choices that aren't saved, copying a text, and the colour mode, which is kept in the browser.
- The menu leaves out Admin and CashFlow → Assets and insurance, which is only a form: Reports → Assets and insurance shows the same figures. Settings keeps only Appearance.
- "Read assets current values" stays: it can read prices, without the save.
- A page the menu leaves out, opened by its address, shows "This page is only for changing data. Your access is read-only." with a link to the dashboard.
- One shared rule decides it for the whole web app. No component reads the role by itself.

**Experience:**
- A "Read only" label is always visible in the top bar, on a phone too, and is read out by a screen reader.
- An empty page doesn't invite the viewer to add something: "No transactions this month.", without "Add one".
- A column that held only actions disappears, so there is no empty space.
- While the access answer is loading, the app shows its usual loading state and no page, so no button appears and then goes away.
- The admin sees no label and no change.
- If a save is still refused, the message is F02's, shown where that form shows its server errors.

### F04. Read-Only Public Address

**Consumes:**
- F01: the signed-in person's email and role; the access file
- F02: the read-only rule

**Capabilities:**
- A switch in the access file, **off by default**. When it is on, a request that came through the public address can't save, whoever sent it.
- The app knows the address used from a header that `door-in` sets and replaces, never from the browser. The remote access plan gives each sign-in its own way into `door-in` for this.
- While the setting of F01 is on, a request with no such header, or an unknown value, counts as public.
- Requests through this computer's address are not affected.
- The switch applies in under 10 seconds, with no restart.

**Experience:**
- With the switch on, the admin on the public address sees the read-only screens of F03, with the label "Read only: public address".
- The admin changes the switch by editing the file on this computer. The app has no button for it, so nobody who gets in can turn it off.

**Error Handling:**
- A save through the public address with the switch on: 403 with the code `publicReadOnly`, "Saving from the public address is turned off. Nothing was saved."
- The switch is turned on while a form is open on the phone: Save gets that answer and typed values stay.
- A value that isn't true or false: the access file counts as unreadable, as in F01.

### Design checks (`docs/rules/design.md`)

1. *Where it belongs:* who may do what is a matter of the app around both contexts, so the role and the refusal of requests are in `Financial.Api`. Neither Domain learns about roles.
2. *Layers and direction:* `Financial.Shared.Abstractions` declares a small interface that answers "may this work save?", for a request and for the background work it started. The Infrastructure of both contexts and `Financial.Shared.Infrastructure` ask it before a change; `Financial.Api` implements it. The web app only reads the access answer.
3. *What keeps Domain clean:* the interface is never used by Domain or by Application services. The four places of F02 are all in Infrastructure.
4. *SOLID:* dependency inversion at that interface; single responsibility, because deciding, refusing and hiding are three separate parts; open/closed, because F04 adds a reason to refuse without touching the four places.

### Stages and tests

Each stage leaves `main` deployable and is one PR, except stages 2 and 3 of F02, which share one, and the three stages of F03, which are one PR. Until the setting is turned on, the installed app works as today.

| Feature | Stage | Proves |
|---|---|---|
| F01 | 1. Access file, setting and checks | API tests: each row of the table in F01, setting off, a file changed while running, a broken or missing file, no email or secret in the logs or traces |
| F01 | 2. Access answer | API tests: admin, viewer, setting off, a role changed while running. The API contract |
| F02 | 1. Refusal of requests | An API test that lists every address from the app itself, not by hand: each one that isn't GET is refused for a viewer except the marked one, and none for the admin |
| F02 | 2. The question "may this work save?", and the exchange rates | A viewer's rate is used and not stored. Work that a request started keeps its permission after the answer |
| F02 | 3. Both data files and the calendar connection | Every GET as a viewer leaves the data in memory and on disk unchanged. An admin's queued save and calendar sync still happen |
| F03 | 1. Access answer in the web app, menu, label, no-access page | Vitest: loading, error, not on the list, viewer and admin menus, a hidden page opened by its address |
| F03 | 2. CashFlow pages | Vitest per page, as viewer: no save control; as admin: unchanged. UI review checklist |
| F03 | 3. Investments pages | The same, and a Playwright test that opens every page of the menu as a viewer |
| F04 | 1. Switch, rule and label | API tests: public, this computer, no header, unknown value, switch changed while running. Vitest: the label |

F03 stages 2 and 3 repeat one change over many files.

## 7. Out of Scope

**Sign-in**
- The Google sign-in, the public address, their containers and the installed app's settings. They are in the remote access plan.
- A login, password or sign-out inside the app.

**Roles**
- More than two roles, rights per page, or pages hidden from a viewer because of their content. The viewer sees everything, by the user's decision.
- A page to manage people and roles. The list is a file on this computer.
- A record of who changed what.

**Viewer extras**
- Saving anything for the viewer, such as preferences on the server.
- Grafana for the viewer.

**Side-by-side versions**
- Refusing saves while one version hands over to the next. It can reuse the rule of F02 later, in its own work.

## 8. Dependency Graph

| # | Feature | Priority | Dependencies |
|---|---------|----------|--------------|
| F01 | People and Roles | 1 | None |
| F02 | Saves Refused by the Server | 1 | F01 |
| F03 | Read-Only Screens | 1 | F01, F02 |
| F04 | Read-Only Public Address | 2 | F01, F02 |

### Execution Waves

Features within the same wave can be built in parallel. A wave starts only after every feature in earlier waves is complete.

- **Wave 1**: F01
- **Wave 2**: F02
- **Wave 3**: F03, F04

F03 builds the label. If F04 is built first, its label text waits for F03.

### Priority levels

- **1** = Essential — product does not work without it
- **2** = Important — significant value addition
- **3** = Desirable — incremental improvement

```mermaid
graph TD
  F01[F01 Roles] --> F02[F02 Refusal]
  F01 --> F03[F03 Screens]
  F02 --> F03
  F01 --> F04[F04 Public switch]
  F02 --> F04
```

## 9. Acceptance Criteria

### F01. People and Roles

- [x] **P79-F01-people-and-roles-01** With the setting on, an email on the list opens the app with its role, whatever its letter case.
- [x] **P79-F01-people-and-roles-02** With the setting on, an email that isn't on the list gets 403, and a request with no email or several gets 401, on every address of the API, on Swagger and on its document.
- [x] **P79-F01-people-and-roles-03** The health address answers with no email. Nothing else that holds data does.
- [x] **P79-F01-people-and-roles-04** Removing an email from the file ends that person's access in under 10 seconds, with no restart; adding one gives access the same way.
- [x] **P79-F01-people-and-roles-05** A missing file, a broken file, a file with no admin and one with no secret each refuse everyone with a 503, health excepted, and the log says why without the file's content.
- [x] **P79-F01-people-and-roles-06** With the setting off, which is the default, every existing test passes unchanged and the log has one warning at startup.
- [x] **P79-F01-people-and-roles-07** No email and no secret appears in the app's logs, traces or metrics.
- [x] **P79-F01-people-and-roles-08** No email, secret or access file is in the repository.
- [x] **P79-F01-people-and-roles-09** With the setting on, a request with an admin's email but no secret, or a wrong one, gets 401 on every address of the API, on Swagger and on its document.

### F02. Saves Refused by the Server

- [x] **P79-F02-saves-refused-by-the-server-01** Called directly as a viewer, without the web app, every address of the API that isn't GET or HEAD answers 403 with the code `readOnlyAccess`, except the marked search. The test takes the addresses from the running app, so a new one is included by itself.
- [x] **P79-F02-saves-refused-by-the-server-02** The refusal is the same with a valid body, an invalid body and no body.
- [x] **P79-F02-saves-refused-by-the-server-03** The calendar's `connect` and `callback` are refused for a viewer.
- [x] **P79-F02-saves-refused-by-the-server-04** After every GET and the marked search are called as a viewer, the data in memory and in the files is the same as before.
- [x] **P79-F02-saves-refused-by-the-server-05** A viewer gets the current price of a holding with no price today, the tithe with no start month stored, and a figure whose exchange rate isn't stored. The admin's next save contains none of the three.
- [x] **P79-F02-saves-refused-by-the-server-06** A change the admin made is saved when a viewer reads before it reaches the file.
- [x] **P79-F02-saves-refused-by-the-server-07** The admin can save at every address, as today.
- [x] **P79-F02-saves-refused-by-the-server-08** A calendar sync started by the admin's save records its result, also when it ends after the answer was sent.

### F03. Read-Only Screens

- [x] **P79-F03-read-only-screens-01** A viewer's menu has every Investments page, every CashFlow page except Assets and insurance, and Settings → Appearance, with no Admin.
- [x] **P79-F03-read-only-screens-02** Every page of that menu opens for a viewer and shows no control that saves and no entry form.
- [x] **P79-F03-read-only-screens-03** Filters, sorting, pickers, search, expanding rows, tabs, charts and the colour mode work for a viewer.
- [x] **P79-F03-read-only-screens-04** A "Read only" label shows on every page at phone and desktop width, and a screen reader reads it.
- [x] **P79-F03-read-only-screens-05** A page that isn't in the viewer's menu, opened by its address, shows its message and saves nothing.
- [x] **P79-F03-read-only-screens-06** Nothing that saves appears while the access answer loads or when it can't be loaded.
- [x] **P79-F03-read-only-screens-07** An account that isn't on the list sees "This account can't open this app." with its email, and no menu.
- [x] **P79-F03-read-only-screens-08** The admin's screens are unchanged.

### F04. Read-Only Public Address

- [x] **P79-F04-read-only-public-address-01** With the switch on, a save as admin through the public address answers 403 with the code `publicReadOnly`; the same save through this computer's address works.
- [x] **P79-F04-read-only-public-address-02** With the switch off, which is the default, the admin can save through both addresses, and a viewer through neither.
- [x] **P79-F04-read-only-public-address-03** With the setting of F01 on, a request whose address header is missing or unknown counts as public.
- [x] **P79-F04-read-only-public-address-04** Changing the switch applies in under 10 seconds, with no restart.
- [x] **P79-F04-read-only-public-address-05** With the switch on, a read through the public address changes nothing in memory or in the files.

### Cross-Feature Integration

- [x] **P79-CF-cross-feature-01** An email changed from `admin` to `viewer` in the file (F01) has its next save refused (F02), with no restart.
- [x] **P79-CF-cross-feature-02** The access answer (F01) and the server's refusal (F02) always agree: when it says saving isn't allowed, the web app hides the controls (F03) and a direct save is refused.
- [x] **P79-CF-cross-feature-03** With the switch of F04 on, the admin on the public address sees the screens of F03 with the label "Read only: public address".
- [x] **P79-CF-cross-feature-04** The switch in the access file (F01) refuses a public save through the same rule as a viewer's save (F02).
