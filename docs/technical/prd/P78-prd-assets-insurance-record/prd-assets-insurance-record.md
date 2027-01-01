# P78 Assets and Insurance Record

## 1. Executive Summary

A dated record of everything the user owns and of their life insurance cover, kept in CashFlow. It replaces the spreadsheet `bens.xlsx`, which the user fills in about every six months.

It is for the single user of this self-hosted tool, who today opens each bank, broker and pension site twice a year and types the values into the spreadsheet.

A record is a frozen picture: a date and one value per line (a property, a bank account, a broker, a pension, an insurance policy). Lines linked to a CashFlow account or an Investment broker get a suggested value, which the user accepts or replaces. A new tab in Annual summary shows the records side by side with section totals and percentage changes, as the spreadsheet does. A one-time tool imports the six existing records.

## 2. Problem and Opportunity

### The Problem

**The record lives outside the app**
- The app already knows many of the values (bank balances, Savings, Pots, broker holdings), and the user types them into a spreadsheet by hand.
- The spreadsheet is a separate file to keep, back up and find.

**Totals and percentages are spreadsheet formulas**
- Every new record needs two new columns with copied formulas.
- The four oldest records have no percentage per line, only for the total.
- One total formula covers a shorter range than the others (rows 17 to 27 instead of 17 to 28).

**Values are sums typed into a cell**
- XP Investimento and Chip are each several amounts added by hand on 2026-07-01.

### The Opportunity

- **One place:** the record is stored with the CashFlow data and backed up with it.
- **Less typing:** linked lines arrive with a suggested value.
- **Computed, not copied:** totals and percentages are worked out by the app for every line and every record.

## 3. Target Audience

### Primary Users

**The household finance owner**
- Takes a record about twice a year, on a date of their choice.
- Wants each saved record to stay exactly as saved, whatever changes later in the app.
- Reads the records side by side to see how each line and each total moved.

## 4. Objectives

### Product Objectives

1. **Replace** the spreadsheet: every line, value, note and record in `bens.xlsx` is in the app.
2. **Freeze** each record: a saved value changes only when the user edits it.
3. **Suggest** the value of every line linked to a source the app knows.
4. **Show** all records side by side with totals and percentage changes.

### Success Metrics

| Metric | Target |
|---|---|
| Records, lines, values and notes of `bens.xlsx` present after the import | 6 records, 23 lines, all values and notes |
| Section totals shown for the imported records that differ from the spreadsheet's | None |
| Saved values that change without a user edit | None |
| Linked lines with a suggestion, or a stated reason for none, when a record is created | All |
| Spreadsheet opened for the 2027-01-01 record | Not at all |

## 5. User Stories

### F01. Asset Lines

- As the user, I want to add a line with a name, section, currency and note, so the record covers a new asset or policy.
- As the user, I want to rename, reorder, deactivate and reactivate a line, so the list matches what I own today.
- As the user, I want to delete a line I added by mistake, so the list holds only real lines.

### F02. Asset Records

- As the user, I want to create a record for a date and type one value per active line, so I have a picture of that day.
- As the user, I want to leave a line empty, so "no value" is not shown as zero.
- As the user, I want to edit or delete a saved record, so I can fix a mistake.
- As the user, I want a saved record never to change by itself, so it stays a frozen picture.
- As the user, I want a deactivated line to keep its past values, so old records stay complete.
- As the user, I want to be stopped from deleting a line that has values, so I don't lose history by accident.

### F03. Records Tab in Annual Summary

- As the user, I want to see the records as columns, with lines grouped by section, so I see what the spreadsheet shows.
- As the user, I want the records from the selected year back, so the tab works like "Historic summary average".
- As the user, I want the total of each totalled section per record, so I don't add them up.
- As the user, I want the percentage change against the previous record for every line and total, so I see what moved.

### F04. Suggested Values from CashFlow Accounts

- As the user, I want to link a line to a CashFlow account, so its balance is suggested when I create a record.
- As the user, I want to accept a suggestion or type another value, so the record holds what I decide.

### F05. Suggested Values from Investment Brokers

- As the user, I want to link a line to portfolios of an Investment broker, so the value of what they hold on the record date is suggested.
- As the user, I want to be told when a broker's value can't be suggested, so I know to type it.

### F06. Spreadsheet Import

- As the user, I want the six records of `bens.xlsx` imported once, so I don't retype them.
- As the user, I want the import checked on a copy of the data first, so live data is never at risk.

## 6. Functionalities

### F01. Asset Lines

**Provides:**
- Asset lines: name, section, currency, note, order, active or not (used by F02, F03, F04, F06)

**Capabilities:**
- A line has a name (required, up to 100 characters, unique within its section), a section, a currency, an optional note (up to 500 characters) and an active flag. Names are compared without regard to case.
- The order of the lines is the order of the stored list; no position is stored. A new line goes last in its section, and so does a line moved to another section. Move up and Move down swap a line with its neighbour in the same section.
- Three fixed sections:

  | Section | Currency of its lines | Totalled |
  |---|---|---|
  | Brazil | BRL | Yes |
  | United Kingdom | GBP | Yes |
  | Life insurance | BRL or GBP, chosen per line | No |

- In a totalled section the line's currency is the section's, so a total never mixes currencies. A life insurance line is the same kind of line as an asset; its value is the cover amount.
- A line can be deactivated and reactivated. F02 defines what an inactive line means for records.
- A line can be deleted after a confirmation. F02 adds the rules for a line that has values.
- Lines are stored in the CashFlow data file. A file without them reads as an empty list, so no data migration is needed.
- API under `asset-lines`: list, create, update, reorder, delete.

**Experience:**
- A page "Asset lines" under Admin → CashFlow, between Accounts and Categories, built like the Investment accounts page from the same shared parts: `AdminEntityPage`, `EntityFormDialog` with `DiscardChangesDialog`, `ConfirmDeleteDialog`, `RowActionsCell`, `LoadingState`, `ErrorState` and `ActionErrorAlert`.
- Lines are listed by section in their order, with name, currency, note and an "Active" column of Yes or No, as on the Investment accounts page.
- Add and Edit open a dialog with name, section, currency (fixed and read-only for Brazil and United Kingdom) and note. Move up and Move down change the order and work from the keyboard; the app has no reorder control yet, so this one is new.
- Delete asks for confirmation, naming the line and its section.
- States: loading, load error with Try again, empty ("No lines yet. Add the first one."), validation next to the field, saving, save error keeping what was typed, saved, and a warning on closing a dialog with unsaved changes.

**Error Handling:**
- Name empty: "Name is required." next to the field.
- Name already used in the section: the app's shared duplicate-name message next to the field, for example: An asset line named "Chip" already exists under United Kingdom.
- Save fails: the dialog stays open with the typed values and the server's message.

### F02. Asset Records

**Consumes:**
- F01: asset lines (name, section, currency, note, order, active or not)

**Provides:**
- Asset records: date, per line a value or no value, and the total per totalled section (used by F03, F04, F05, F06)

**Capabilities:**
- A record has one date for all sections and, per line, a value or no value. No value is not zero, and the two are shown differently. Only lines with a value are stored in the record: a line that isn't there has no value.
- A record needs at least one value.
- A record points to its lines; it doesn't copy their name, section or currency. Renaming or reordering a line shows in old records too. Only the values are frozen.
- Any date is allowed, past or future. There is at most one record per date. There is no six-month rule.
- A value has two decimal places and may be zero or negative, as an investment snapshot's value may.
- The total of a totalled section in a record is the sum of the section's values in it, empty values left out. It is a Domain rule, computed and never stored, used by this page's check, the Annual summary tab (F03) and the import report (F06).
- Once a line has a value in any record, it can't be deleted and its section and currency can't be changed. On the Asset lines page its Delete opens a dialog that says why and offers Deactivate instead, as the Accounts page does for an account with transactions. Its section and currency are read-only in the edit dialog, with the reason.
- A record is frozen: nothing in CashFlow or Investment changes a saved value. Only the user's edit does.
- Deactivating a line keeps its values in past records and leaves it out of new ones.
- A new record shows every active line. An existing record shows every line that has a value in it, active or not, plus every active line. The value of an inactive line can be changed or cleared, but an inactive line can't be given a value in a record where it had none.
- The user can edit a record's values, change its date (to a date with no record) and delete it.
- Records are stored in the CashFlow data file. A file without them reads as an empty list.
- API under `asset-records`: list of dates, the lines of a new record, read one, create, update, delete. Reading saves nothing.

**Experience:**
- A page "Assets and insurance" in the CashFlow section, after "Investment snapshots".
- A record picker lists saved records newest first, with "New record". A new record asks for a date, defaulting to today, and starts with the newest record's values of the active lines. It names the record they come from.
- Below, the lines are grouped by section, each with a right-aligned money input labelled with the line's name and currency. A line's note is behind an info button beside its name. Each totalled section shows the sum of what is typed, for checking only; the saved total comes from the rule above. Inputs are the shared `NumberField`.
- One Save for the whole record. Nothing is saved before it.
- Save on a changed record asks first: update that record, or add the values as a new one. The new one takes the date typed, or today when the date is unchanged, and leaves out the inactive lines. When that date has a record, only the update is offered, with what to do instead.
- Delete record asks for confirmation and names the date.
- States: loading, load error with Try again, empty ("No records yet." with "New record"), no active lines (a link to Asset lines), validation next to the field, saving, save error keeping every typed value, saved, and a warning on leaving the page, switching record, or closing or reloading the tab with unsaved changes. The app has no warning on leaving a page yet, so this one is new: it needs React Router's data router in `main.tsx`.

**Error Handling:**
- A record already exists for the date: "There is already a record for 1 Jan 2027. Open it or choose another date."
- A non-numeric value: the shared "Enter a number, for example 1,234.56." next to the field; Save is refused.
- A value with more than two decimal places: "Enter an amount with at most 2 decimal places." next to the field; Save is refused.
- No line has a value: "Enter at least one value." Save is refused.
- A value for an inactive line that had none in the record (direct API call): refused with "This line is inactive and has no value in this record."
- Delete of a line with values (direct API call): refused with "This line has values in saved records. Deactivate it instead."
- Section or currency change on a line with values: refused with "The section and currency can't change after a value was saved."
- Save fails: the page keeps every typed value and shows the server's message.

### F03. Records Tab in Annual Summary

**Consumes:**
- F01: asset lines (name, section, currency, note, order)
- F02: asset records (date, value or no value per line, total per totalled section)

**Capabilities:**
- A fourth tab in Annual summary, "Assets and insurance", after "Historic summary average".
- It shows the records from the year selected on the page back, that year included, as "Historic summary average" does: one column per record, newest first.
- Rows are the lines grouped by section, in their order. A line with no value in any shown record isn't shown unless it is active.
- The server computes and never stores the percentage change against the previous record (the next older one), for every line and every section total (F02's rule), in every record: value ÷ previous value − 1.
- The oldest record of all has nothing to compare with, so it has no change.
- A percentage is empty when the line has no value in either record or when the previous value is zero or negative. A line that goes from a value to zero shows −100%. Percentages have one decimal place.
- Life insurance has no total row.
- There is no total across sections.
- API: `GET annual-summary/{year}/asset-records` returns the record dates, lines, values, totals and percentages, and whether there are records after that year.

**Experience:**
- One table per section, with a sticky first column (line name) and, per record, its value and its change under one date, except the oldest record, which has only its value. A vertical bar separates the records. A change of 0.0% is left empty. Money and percentages are right-aligned.
- Each section's name and currency are a title above its table, not a row in it, with clear space between the sections. Its total row is at the end. The columns line up across the tables.
- An empty value shows a dash, read by screen readers as "no value" (the shared `MissingValue`). A fall shows a minus sign, not colour alone.
- A line's note is in the last column, which the user scrolls to; it starts after the records.
- The tables scroll sideways together inside their own area when the records don't fit. On narrow screens it follows the dense-table rules in `docs/ui/`.
- States: loading, load error with Try again, and two empty states: "No records yet." with a link to Assets and insurance when there is no record at all, and "There are no records up to this year." when every record is later. The tab is read-only.
- The tab loads its own data when it is opened. A failure in the other tabs' data doesn't hide it, and its own failure doesn't hide them.

### F04. Suggested Values from CashFlow Accounts

**Consumes:**
- F01: asset lines (currency)
- F02: asset records (date)

**Provides:**
- The line's link to a source, and the suggestion shape: suggested value, source description, or the reason there is none (used by F05)

**Capabilities:**
- A line can be linked to one source. The link is optional. Here the source is a CashFlow account: a bank, Savings or Pots account. Cards and Settlement accounts can't be linked.
- One rule holds for any source, F05's brokers included: the source must be in the line's currency. A line's currency can't change while it keeps a source in the old one; the currency and the link can change in the same save.
- An inactive account can't be newly linked. A link that exists stays when its account is deactivated, and still gives a suggestion.
- The user links each line by hand. Nothing matches or creates an account from a line's name or from the spreadsheet.
- An account linked to a line can't be deleted, and its template and currency can't change, as for an account with transactions. So the source of an account link always exists.
- The same protection covers a savings account linked to an investment account, which could be deleted until now and left a data file that didn't load.
- When a record is created or opened, a linked line gets a suggestion: the account's balance in the line's currency at the end of the record date, by `AccountBalanceRule.Balance`, the rule the account screen and Investment snapshots use.
- A record dated before the account's balance start date gets no suggestion, with the reason. An account with no start date set always gives one.
- Investment snapshots are never read. The suggestion comes from the account itself.
- A suggestion is never saved by itself. It becomes the line's value only when the user accepts it and saves the record.
- API: the line gains an optional link; `GET asset-records/suggestions?date=` returns, per linked line, the suggested value and source description, or the reason there is none: the shape of `InvestmentSnapshotSuggestionsDTO` (a suggestions list and a list of lines skipped with a reason).

**Experience:**
- The line dialog (F01) gains "Suggest value from", listing "None" and the accounts in the line's currency. The field is hidden when there is nothing to link in that currency: every account that can be linked is in GBP today, so BRL lines have nothing until F05 adds brokers. Choosing a currency the source isn't in drops the link.
- On the record page (F02), a linked line shows under its input "Suggested: £1,234.56 — Chase balance on 1 Jan 2027" with a "Use" button. "Use all suggestions" fills the empty lines that have one and, in a new record, the lines that still have their starting value; any other line with a value keeps its own "Use" button.
- A linked line without a suggestion shows the reason: "No suggestion: Chase's balance starts on 5 Nov 2026."
- Using a suggestion fills the input and marks the record as changed. It doesn't save. A suggestion equal to what the input holds isn't shown.
- Suggestions sit beside each input, not in the snapshots' `SuggestedValuesPanel`, because that panel saves line by line and a record has one Save.
- Suggestions follow the date in the form. They are requested only for a complete date, and a late answer for another date is ignored.
- A failed suggestions request shows "Suggestions couldn't be loaded." with Try again, and never blocks typing or saving.

**Error Handling:**
- A source in another currency (direct API call): refused with "Chase isn't in BRL."
- A card or Settlement account (direct API call): refused with "Chase Card can't suggest a value."
- An inactive account in a new link (direct API call): refused with "Chase is inactive."
- Delete of a linked account: refused with "Chase has transactions or is linked to an asset line, investment account or income source, so it cannot be deleted. Deactivate it instead."
- Template or currency change of a linked account: refused with "Template and currency can't change once the account has transactions or is linked."

### F05. Suggested Values from Investment Brokers

**Consumes:**
- F02: asset records (date)
- F04: the line's link to a source, and the suggestion shape (suggested value, source description, or the reason there is none)

**Capabilities:**
- A line can be linked to one or more portfolios of one Investment broker instead of a CashFlow account, under F04's currency rule. There is no separate link to a whole broker: choosing all its portfolios does that. Two lines can so share a broker, such as an ordinary account and an ISA.
- A portfolio created later isn't part of the link until the user chooses it. The suggestion says when portfolios that held something were left out.
- Brokers and portfolios live in the Investment data file, so CashFlow can't stop one from being renamed or deleted, as it does for an account. The line then gets no suggestion, with the reason ("XPI no longer exists.", "XPI's portfolio Renda Fixa no longer exists."). It keeps its link, and every other field can still be changed, until the user links it again.
- The link is to the names of the broker and its portfolios, not to one record: a broker name can have an Active and a Historic record, and the link covers the portfolios with those names in both.
- A broker's currency can change after a line was linked to it. Only the broker's records in the line's currency count; when there is none, the reason is "XPI isn't in BRL."
- The suggestion is the value of the chosen portfolios on the record date: each asset as held on that date, at its last stored price on or before that date, summed in the broker's currency. Investment works it out with its existing rules, `Asset.GetPriceAsOf` and `ValuationRules.ValueOn`, which also cover assets tracked by balance, and a new rule for whether an asset was still held on a date: `ValueOn` can leave a remainder for a balance asset that was fully withdrawn. `HoldingValuationCalculator` doesn't fit, because it values today's quantity.
- No price is fetched. When the oldest price used is more than 7 days before the record date, the suggestion names its date.
- When nothing was held on that date, no value is suggested and the line says so. A 0 would hide a renamed or emptied broker.
- Money at the broker that isn't invested isn't in the app, so it isn't part of the suggestion.
- When any asset held on that date has no stored price on or before it, no value is suggested. The line shows "No suggestion: no price for <asset> on or before 1 Jan 2027."; with more than one, it names the first and counts the others.
- Both data files are loaded when the app starts, and it doesn't start without one of them. A failure while suggesting is therefore covered by F04's "Suggestions couldn't be loaded." with Try again.
- CashFlow declares the port in its Application layer and the models it returns in its own terms: the brokers with their currency and portfolios, and what chosen portfolios were worth on a date. Investment exposes a query for both. The adapter lives in `Financial.Api` and only translates, like the investment income reader of P77. `BoundedContextIsolationTests` keeps passing.

**Experience:**
- "Suggest value from" in the line dialog also lists the brokers in the line's currency, under a "Brokers" group heading. The field then also shows for BRL lines.
- Choosing a broker shows its portfolios as checkboxes, all ticked. At least one must stay ticked. A linked broker or portfolio that no longer exists stays in the list, marked "(no longer exists)".
- On the record page the suggestion reads "Suggested: R$ 12,345.67 — XPI holdings (4 of 5 portfolios) on 1 Jan 2027, oldest price 17 Dec 2026", with the same "Use" button. The parts about portfolios and prices show only when they apply.

**Error Handling:**
- A broker that doesn't exist in a new link (direct API call): refused with "Broker 'X' is not recognized."
- A portfolio the broker doesn't have in a new link (direct API call): refused with "XPI has no portfolio 'X'."
- A broker in another currency (direct API call): refused with "XPI isn't in GBP."
- No portfolio chosen: refused with "Choose at least one portfolio."
- An account and a broker together (direct API call): refused with "A line can have only one source."

### F06. Spreadsheet Import

**Consumes:**
- F01: asset lines (name, section, currency, note, order, active or not)
- F02: asset records (date, value or no value per line)

**Capabilities:**
- A command, `import-assets`, in the existing console tool `CashFlowSpreadsheetImport`, not deployed. It reads `bens.xlsx` and a CashFlow data file, and writes lines and records to that file. The workbook is only read.
- Without `--write` it only reports what it would create. With `--write` it backs the data file up beside it first. It refuses the repository's live data file.
- It refuses to run when the data file already has any asset line or record, so nothing is imported twice. No line is added in the live app before the import has run there.
- Sections: "Brasil" → Brazil, "Reino Unido" → United Kingdom, "Seguros de Vida" → Life insurance.
- **Nothing else is touched.** The command adds asset lines and asset records only. Nothing in the spreadsheet affects, or is matched to, any other entity in the app, such as an account or a broker, and everything else in the data file stays as it was.
- Lines: all 23, with the spreadsheet's names, repeated spaces collapsed to one, in the spreadsheet's order, with the note from column J. A life insurance line takes its currency from the "(R$)" or "(£)" in its name, which is then left out of the name.
- Records: six, dated 2024-01-01, 2024-07-01, 2025-01-04, 2025-07-01, 2026-01-01 and 2026-07-01. The United Kingdom column dated 2025-06-30 belongs to the 2025-07-01 record.
- Values:
  - Section totals and percentages are not imported; the app computes them. The workbook's own total rows are only compared: the Brazil and United Kingdom totals of all six dates (12 figures) must equal the totals computed from the imported values.
  - A value is rounded to cents, because Excel stores it as a binary number.
  - A value cell that contains arithmetic (XP Investimento and Chip on 2026-07-01, FundApps on 2026-01-01 and 2025-07-01) is imported as its result. The separate amounts are not kept.
  - An empty cell is imported as no value, not zero. A cell holding 0 is imported as zero.
- After the import, "Apartamento Debora" (sold, 0 on 2026-07-01) and "FundApps" (cover ended) are inactive. Every other line is active, including the four that never had a value (Pensão INSS, Apartamento Fernando de Noronha 25%, XP Conta Corrente, Pensão NI).
- Lines are imported unlinked. The user links them in the app.
- The command is first run on a temp copy of the data and its result compared with the spreadsheet. The live file is on Google Drive, so the live import never runs on it in place: deploy F01 and F02, stop the app, download and unzip the file, import on a copy, zip it, upload it and start the app. The user does this; the steps are in `docs/baseline/12-deployment.md`.

**Experience:**
- The dry run prints the lines per section, the record dates, the number of values per record and the total per totalled section per record, to compare with the spreadsheet by eye.
- `--write` prints the same report and the path written.

**Error Handling:**
- Data file already has lines or records: stops with "This file already has asset lines or records. Nothing was written."
- A section heading or date row isn't where expected: stops and names the cell; nothing is written.
- A value cell that is neither empty nor a number: stops and names the cell; nothing is written.
- A section total that differs from the workbook's: stops and names the date and the section; nothing is written.
- The file is written only after every row was read without error.

### Design checks (`docs/rules/design.md`)

1. *Where it belongs:* CashFlow owns lines, records, totals and percentages, as it owns Investment snapshots. Investment only answers what a broker was worth on a date.
2. *Layers and direction:* CashFlow.Domain (line, record, their rules, the total and percentage rule) ← CashFlow.Application (services, DTOs, the broker value port) ← CashFlow.Infrastructure (storage of the two new lists) and Api (controllers, the broker adapter) ← Web. Investment.Application gains one query (F05 only).
3. *What keeps Domain clean:* storage stays behind the existing CashFlow repository interface. The broker value port is declared in CashFlow.Application and returns a CashFlow model, so neither Domain sees the other context.
4. *SOLID:* single responsibility (the total and percentage rule is a Domain rule apart from storage and from the suggestion sources); dependency inversion at the broker port; open/closed in suggestions, where a broker source is added in F05 without changing how account suggestions or saving work.

### Stages and tests

Each stage is one PR within the 8 code file limit and leaves `main` deployable. The spec may split a stage that doesn't fit. F01 to F05 are one PR each, over the limit, by the user's decision (2026-12-28).

| Feature | Stage | Proves |
|---|---|---|
| F01 | 1. Domain, service, storage, API and Asset lines page | Domain tests: name, section and currency rules, order and moves, deactivate, delete. Service and API tests; a data file without lines loads. Vitest: list, dialog, reorder, every state; UI review checklist |
| F02 | 1. Domain, service, storage, API and Assets and insurance page | Domain tests: no value against zero, at least one value, negative allowed, frozen values, which lines a record shows, inactive lines, section total with empty values left out, a line with values not deleted nor moved to another section or currency. Service and API tests, one record per date included. Vitest: create, edit, delete, unsaved changes on leaving, every state, Deactivate in place of Delete on the Asset lines page; UI review checklist |
| F03 | 1. Rule, API and Annual summary tab | Domain tests for percentages: empty, zero or negative previous, fall to zero, none for the oldest record. Service and API tests: the year filter, F02's totals. Vitest: sections, totals, change columns, dash for no value, own loading and error, both empty states; UI review checklist |
| F04 | 1. Link, suggestions API, link field and suggestions on the page | Domain and service tests: which accounts can be linked, currency match, balance on the date, no suggestion before the balance start date, a linked account not deleted. Vitest: link field and when it is hidden, Use, Use all on empty lines only, a suggestion equal to the input hidden, late answer ignored, failed request doesn't block saving; UI review checklist |
| F05 | 1. Investment query, port, adapter, link, suggestions API, link field and page | Domain tests: whether an asset was held on a date and its value then, balance assets included; one source per line. Application tests: chosen portfolios, Active and Historic, nothing held, missing price, oldest price, broker or portfolio that no longer exists, currency. Service tests with a stub port; one API test through the real adapter; isolation test passing. Vitest: Brokers group, portfolio checkboxes, broker suggestion and its reasons; UI review checklist |
| F06 | 1. Import command, reporting totals with F02's rule | Tool tests over a small workbook: sections, the 2025-06-30 column, arithmetic cells, empty against zero, a different total, refusal on existing data, the rest of the data file unchanged; then the dry run on a copy of the data |

## 7. Out of Scope

**Investment snapshots**
- Any change to Investment snapshots or investment accounts, and reading their values here.

**Currencies**
- Converting currencies, and a grand total across sections.

**Lines and sections**
- Adding, renaming or removing sections.
- A line linked to more than one source, or to a card.
- Keeping the separate amounts behind a value.

**Records**
- Reminders to take a record, and a fixed frequency.
- Charts of the records.
- A history of edits to a record.

**Import**
- Importing a spreadsheet from inside the app, or more than once.
- The XE life insurance line (£82,000 × 4 = £328,000): the user adds it in the app with the 2027-01-01 record.

## 8. Dependency Graph

| # | Feature | Priority | Dependencies |
|---|---------|----------|--------------|
| F01 | Asset Lines | 1 | None |
| F02 | Asset Records | 1 | F01 |
| F03 | Records Tab in Annual Summary | 1 | F01, F02 |
| F04 | Suggested Values from CashFlow Accounts | 2 | F01, F02 |
| F05 | Suggested Values from Investment Brokers | 2 | F02, F04 |
| F06 | Spreadsheet Import | 1 | F01, F02 |

### Execution Waves

Features within the same wave can be built in parallel. A wave starts only after every feature in earlier waves is complete.

- **Wave 1**: F01
- **Wave 2**: F02
- **Wave 3**: F03, F06, F04
- **Wave 4**: F05

The import (F06) needs only F01 and F02 deployed. It checks the section totals itself, so it doesn't wait for F03.

### Priority levels

- **1** = Essential — product does not work without it
- **2** = Important — significant value addition
- **3** = Desirable — incremental improvement

```mermaid
graph TD
  F01[F01 Lines] --> F02[F02 Records]
  F01 --> F03[F03 Summary tab]
  F02 --> F03
  F01 --> F04[F04 Account suggestions]
  F02 --> F04
  F01 --> F06[F06 Import]
  F02 --> F06
  F02 --> F05[F05 Broker suggestions]
  F04 --> F05
```

## 9. Acceptance Criteria

### F01. Asset Lines

- [x] **P78-F01-asset-lines-01** A line is created with a name, section, currency and optional note, and appears last in its section.
- [x] **P78-F01-asset-lines-02** A Brazil line is always BRL and a United Kingdom line always GBP; a Life insurance line is BRL or GBP as chosen.
- [x] **P78-F01-asset-lines-03** A second line with the same name in the same section, whatever the case, is refused with its message; an empty name is refused with "Name is required."
- [x] **P78-F01-asset-lines-04** A line can be renamed, have its note changed, and be moved up and down within its section, with the keyboard alone.
- [x] **P78-F01-asset-lines-05** A line can be deleted after a confirmation.
- [x] **P78-F01-asset-lines-06** A line can be deactivated and reactivated, and its state shows in the Active column.
- [x] **P78-F01-asset-lines-07** A CashFlow data file with no asset lines loads and shows the empty state.
- [x] **P78-F01-asset-lines-08** The page shows every state listed under F01's Experience.

### F02. Asset Records

- [x] **P78-F02-asset-records-01** A record is created for any date with a value or no value per active line.
- [x] **P78-F02-asset-records-02** A second record for the same date is refused with its message.
- [x] **P78-F02-asset-records-03** A line left empty has no value in the record and shows as empty; a line set to 0 is stored and shown as 0.00. A record with no value at all is refused with its message.
- [x] **P78-F02-asset-records-04** A negative value is saved and shown with a minus sign; a non-numeric value is refused with its message.
- [x] **P78-F02-asset-records-05** After a record is saved, changing account balances, broker holdings or line details changes none of its values.
- [x] **P78-F02-asset-records-06** A deactivated line keeps its values in saved records. An existing record shows its inactive lines that have a value in it; a new record shows active lines only. An inactive line can't be given a value in a record where it had none.
- [x] **P78-F02-asset-records-07** A record's values and date can be edited, and the record deleted after a confirmation that names its date.
- [x] **P78-F02-asset-records-08** Reading a record or the list saves nothing.
- [x] **P78-F02-asset-records-09** Leaving the page, switching record, or closing or reloading the tab with unsaved changes asks first; a failed save keeps every typed value.
- [x] **P78-F02-asset-records-10** A line with a value in any record can't be deleted, and its section and currency can't be changed; on the Asset lines page Delete says why and offers Deactivate, and the edit dialog shows both as read-only with the reason.
- [x] **P78-F02-asset-records-11** A totalled section's total in a record equals the sum of its values, empty values left out, and is not in the data file.
- [x] **P78-F02-asset-records-12** A new record starts with the newest record's values of the active lines, and says which record they come from. "Use all suggestions" replaces those that were not changed.
- [x] **P78-F02-asset-records-13** Save on a changed record asks whether to update it or add the values as a new record. Adding leaves the old record as it was, and Cancel keeps what was typed.

### F03. Records Tab in Annual Summary

- [x] **P78-F03-records-tab-in-annual-summary-01** Annual summary has an "Assets and insurance" tab that shows each record from the selected year back as a column, newest first, that year included.
- [x] **P78-F03-records-tab-in-annual-summary-02** Lines are grouped under Brazil, United Kingdom and Life insurance, in their order.
- [x] **P78-F03-records-tab-in-annual-summary-03** Brazil and United Kingdom show F02's total per record; Life insurance shows no total.
- [x] **P78-F03-records-tab-in-annual-summary-04** Every line and every total shows its percentage change against the previous record, in every record but the oldest, as value ÷ previous value − 1. The oldest record has no Change column.
- [x] **P78-F03-records-tab-in-annual-summary-05** The percentage is empty when it is 0.0%, when either value is missing or when the previous value is zero or negative, and −100% when a value falls to zero.
- [x] **P78-F03-records-tab-in-annual-summary-06** Percentages are not in the data file.
- [x] **P78-F03-records-tab-in-annual-summary-07** Money and percentages are right-aligned; no value shows a dash with an accessible name; a fall is marked by a minus sign.
- [x] **P78-F03-records-tab-in-annual-summary-08** The tab shows its own loading, load error and empty states, with one message for no records at all and another for none up to the selected year, and requests the records only once it is opened.

### F04. Suggested Values from CashFlow Accounts

- [x] **P78-F04-suggested-values-from-cashflow-accounts-01** A line can be linked to one bank, Savings or Pots account in its currency, and unlinked. Its currency can't change while it keeps a source in the old one. The field is hidden when there is nothing to link in the line's currency.
- [x] **P78-F04-suggested-values-from-cashflow-accounts-02** A linked line shows the account's balance at the end of the record date as a suggestion, with the source named.
- [x] **P78-F04-suggested-values-from-cashflow-accounts-03** "Use" fills its input and "Use all suggestions" fills only the empty ones and, in a new record, those with their starting value; requesting or using suggestions saves nothing until Save.
- [x] **P78-F04-suggested-values-from-cashflow-accounts-04** A suggestion equal to what the input holds isn't shown.
- [x] **P78-F04-suggested-values-from-cashflow-accounts-06** When the suggestions request fails, values can still be typed and saved.
- [x] **P78-F04-suggested-values-from-cashflow-accounts-07** A record dated before the account's balance start date shows no suggestion and says when the balance starts.
- [x] **P78-F04-suggested-values-from-cashflow-accounts-08** An account linked to an asset line, and a savings account linked to an investment account, can't be deleted, with a message that is true for a link; the data file still loads.

Criterion 05 moved to F05 as P78-F05-suggested-values-from-investment-brokers-06.

### F05. Suggested Values from Investment Brokers

- [x] **P78-F05-suggested-values-from-investment-brokers-01** A line can be linked to one or more portfolios of one broker in its currency, by name, and unlinked; the link covers the portfolios with those names in the broker's Active and Historic records. The field also shows for BRL lines.
- [x] **P78-F05-suggested-values-from-investment-brokers-02** The suggestion equals the sum of the chosen portfolios' assets as held on the record date, at each asset's last stored price on or before that date. A balance asset fully withdrawn by that date counts for nothing.
- [x] **P78-F05-suggested-values-from-investment-brokers-03** When a held asset has no price on or before the date, no value is suggested and the asset is named.
- [x] **P78-F05-suggested-values-from-investment-brokers-04** When the suggestions can't be loaded, the page shows "Suggestions couldn't be loaded." with Try again, and the record can still be saved.
- [x] **P78-F05-suggested-values-from-investment-brokers-05** `BoundedContextIsolationTests` passes; the adapter is in `Financial.Api`.
- [x] **P78-F05-suggested-values-from-investment-brokers-06** A line whose broker or portfolio no longer exists says so instead of a suggestion, can still be typed and saved, and keeps its link while its other fields are edited.
- [x] **P78-F05-suggested-values-from-investment-brokers-07** A portfolio that isn't chosen, such as one created after the link, isn't in the value, and the suggestion says so when it held something on the date.
- [x] **P78-F05-suggested-values-from-investment-brokers-08** When the chosen portfolios held nothing on the date, no value is suggested and the line says so.
- [x] **P78-F05-suggested-values-from-investment-brokers-09** When the oldest price used is more than 7 days before the record date, the suggestion shows its date.

### F06. Spreadsheet Import

- [x] **P78-F06-spreadsheet-import-01** Without `--write` the command changes no file and prints lines, record dates and section totals.
- [x] **P78-F06-spreadsheet-import-02** With `--write` on a copy of the data, the file has 23 lines in the spreadsheet's order with their notes and single spaces in their names, and six records with the listed dates. The file as it was is backed up beside it.
- [x] **P78-F06-spreadsheet-import-03** The United Kingdom values dated 2025-06-30 are in the 2025-07-01 record.
- [x] **P78-F06-spreadsheet-import-04** XP Investimento is 337,156.78 and Chip 65,143.03 on 2026-07-01; FundApps is 265,500.00 on 2026-01-01 and 2025-07-01.
- [x] **P78-F06-spreadsheet-import-05** Empty cells are no value; Apartamento Debora on 2026-07-01 and Inco on 2024-01-01 are 0.00.
- [x] **P78-F06-spreadsheet-import-06** Apartamento Debora and FundApps are inactive; every other line is active.
- [x] **P78-F06-spreadsheet-import-07** The command refuses a data file that already has asset lines or records, and writes nothing when any cell can't be read.
- [x] **P78-F06-spreadsheet-import-08** When a Brazil or United Kingdom total differs from the workbook's total row, the command names the date and section and writes nothing.
- [x] **P78-F06-spreadsheet-import-09** After `--write`, everything in the data file other than asset lines and asset records is as it was, and no imported line refers to another entity.

### Cross-Feature Integration

- [x] **P78-CF-cross-feature-01** A line added in Asset lines (F01) appears in a new record (F02) in its section and order.
- [x] **P78-CF-cross-feature-02** A record saved on the Assets and insurance page (F02) appears as a column on the Annual summary tab (F03) with its totals and changes.
- [x] **P78-CF-cross-feature-03** A line linked to a CashFlow account (F04) shows that account's balance on the date of the record being edited (F02).
- [x] **P78-CF-cross-feature-04** A line linked to a broker (F05) shows its suggestion in the same place and with the same "Use" button as an account suggestion (F04), for the date of the record (F02).
- [x] **P78-CF-cross-feature-05** After the import (F06) on a copy of the data, the Annual summary tab (F03) shows for each record the same Brazil and United Kingdom totals as the spreadsheet: 415,369.78 and 310,705.12 on 2026-07-01.
- [x] **P78-CF-cross-feature-06** After the import (F06), the imported lines can be renamed, linked and deactivated in Asset lines (F01), and the imported records edited (F02).
