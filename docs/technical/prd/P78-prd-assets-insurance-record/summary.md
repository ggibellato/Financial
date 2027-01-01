# P78 Assets and Insurance Record: summary

Full PRD: [prd-assets-insurance-record.md](prd-assets-insurance-record.md)

## What matters

- **The idea.** A dated record of what you own and of your life insurance cover, kept in CashFlow, replacing `bens.xlsx`. A record is a frozen picture: a date and one value per line.
- **Separate from Investment snapshots.** It never reads a snapshot. Linked lines get a suggestion from the source itself: a CashFlow account's balance or a broker's holdings on the record date.
- **Totals and percentages are computed, never stored or imported.**
- **Six features:**

  | Wave | Feature | What it adds |
  |---|---|---|
  | 1 | F01 Asset lines | Lines with section, currency and note; "Asset lines" page under Admin → CashFlow |
  | 2 | F02 Asset records | Records with a value or no value per line; "Assets and insurance" page in CashFlow |
  | 3 | F03 Records tab in Annual summary | The records from the selected year back as columns, section totals, change per line and total |
  | 3 | F06 Spreadsheet import | One-time command for the six records of `bens.xlsx` |
  | 3 | F04 Suggestions from CashFlow accounts | Link a line to a bank, Savings or Pots account; its balance on the record date is suggested |
  | 4 | F05 Suggestions from Investment brokers | Link a line to portfolios of a broker, through a port CashFlow owns |

## What you need to decide

Nothing is open. Review the "By the AI" list below.

## Decisions already taken

### By you (2026-12-28)

- The feature belongs to CashFlow and replaces the spreadsheet.
- A record is a frozen picture; values from CashFlow or Investment are only suggestions.
- Kept separate from Investment snapshots; suggestions come from the same sources, such as an account balance, not from a snapshot.
- Broker values reach CashFlow through a shared interface, as investment income reaches the tithe.
- Any date, at most one record per date, no six-month rule.
- One date per record: the United Kingdom column dated 2025-06-30 goes into the 2025-07-01 record.
- Insurance lines are ordinary lines in a section that is not totalled; the value is the cover amount.
- Totals and percentages are part of the Annual summary page and are computed there.
- Apartamento Debora was sold: its values are imported as they are (the AI adds: the line is then made inactive).
- FundApps can be removed; the XE line (£82,000 × 4) is added by hand with the 2027-01-01 record.
- The view is a new tab in Annual summary; the data is entered on a page like Investment snapshots.
- The four lines that never had a value (Pensão INSS, Apartamento Fernando de Noronha 25%, XP Conta Corrente, Pensão NI) are imported, as active lines.
- F01 is one PR, back end and web together, over the 8 code file limit.
- F01 review: the order of lines is the order of the stored list, with no position; the rules about values in records are in F02; an empty name and a duplicate name have their own messages; an "Active" column instead of a badge; no line is added in the live app before the import has run.
- F01 page: an Active switch in the dialog; Life insurance starts at GBP; a line that changes section goes last; an empty section keeps its heading; the menu entry is after Accounts.
- F02 is one PR, back end and web together, over the 8 code file limit.
- F02 review: a record stores only the lines that have a value, and points to them instead of copying their name; it needs at least one value; an inactive line's existing value can be changed or cleared, but it gets no new one; Delete on a line with values offers Deactivate, as on Accounts; section and currency are then read-only in the dialog; notes are behind an info button; leaving the page with unsaved values asks first, which needs a different React Router type.
- F02 page: opens on the newest record; a section with no value shows no total; the record stays open after Save; amounts in the app's form grid; a page that crashes shows a plain message with Reload.
- F03 is one PR, back end and web together, over the 8 code file limit.
- F03 review: the tab shows the records from the page's Year back, like Historic summary average; it loads its own data when it is opened, apart from the other tabs; the oldest record has no Change column.
- F04 is one PR, back end and web together, with no file limit.
- F04 review: the link field is hidden when there is nothing to link in the line's currency; an account linked to a line, and a savings account linked to an investment account, can't be deleted; no suggestion before the account's balance start date, with the reason; "Use all suggestions" fills only empty lines; you link each line by hand, nothing is matched by name.
- F04 rules: a line's currency can change together with its link, as long as the source is in the line's currency; the "can't be deleted" and "can't change" messages on Accounts mention links as well as transactions.
- F05 is one PR, back end and web together, with no file limit.
- F05 review: a line links to the portfolios you tick at one broker, with no separate link to the whole broker, because "Trading 212" and "Trading 212 - ISA" share a broker and Inco is inside XPI; when nothing was held on the date the line gives the reason, never 0; an old price is still used, and its date is shown when it is more than 7 days before the record; there is no separate message for unreadable Investment data.
- F06 is a command in the existing `CashFlowSpreadsheetImport` tool, not a new tool, in one PR with no limit on its files.
- F06 compares the 12 Brazil and United Kingdom totals with the workbook's total rows and writes nothing on a difference. Repeated spaces in names are collapsed.
- F06 adds asset lines and records only. Nothing in the spreadsheet affects, or is matched to, any other entity, such as accounts or brokers.
- The live import runs on a copy downloaded from Google Drive, after F01 and F02 are deployed and with the app stopped.

### By you (2027-01-01)

- A new record starts with the last record's values, and "Use all suggestions" also replaces the ones you haven't changed. This replaces "all empty" and "fills only empty lines" above.
- Saving changes to an existing record asks first: update it, or add the values as a new record. The January values had been saved over the July record.

### By the AI (review these)

**Lines and sections**
- Three fixed sections: Brazil (BRL), United Kingdom (GBP), Life insurance (BRL or GBP per line). Sections can't be added in this version.
- A line's section and currency can't change once it has a value.
- Line names are unique within a section; name up to 100 characters, note up to 500.
- Lines are managed on their own page under Admin → CashFlow, between Accounts and Categories.
- "FundApps can be removed" is read as: imported with its two values, then inactive.

**Records**
- No value and zero are different.
- A value may be negative, as an investment snapshot's value may (your decision of 2026-10-30 for snapshots, applied here).
- A record's date can be changed and a record can be deleted, each after the usual checks.
- An existing record also shows inactive lines that have a value in it.
- "Add as new record" uses the date you typed, or today when you left the date as it was. Inactive lines are left out, because they can't get a value in a new record.

**View**
- The newest record comes first.
- The percentage is shown for every line in every record but the oldest, not only the two newest as in the spreadsheet; one decimal place.
- A year before every record has its own message, different from having no records.
- An empty value is left out of a total. No percentage when a value is missing or the previous value is zero or negative.

**Suggestions**
- A line links to at most one source, and only one in its currency. Cards and Settlement accounts can't be linked.
- Suggestions sit beside each input with a "Use" button, not in the panel Investment snapshots use, because a record has one Save.
- An account suggestion is the balance at the end of the record date. Investment snapshots use the end of the previous month; this differs on purpose, because a record has an exact date.
- Only a broker or portfolio link can lose its source (F05), because a linked account can't be deleted. The line keeps the link and says the name no longer exists.
- A broker suggestion is each asset of the chosen portfolios as held on the date, at its last stored price on or before it, over the broker's Active and Historic records. With a price missing, no value is suggested and the asset is named.
- Choosing a broker ticks all its portfolios. A portfolio created later isn't included until you tick it; the suggestion then says, for example, "4 of 5 portfolios".
- Lines are imported unlinked; you link them in the app.

**Import**
- The command refuses a data file that already has lines or records, and only reports unless run with `--write`.
- Values are rounded to cents.
- The "(R$)" and "(£)" in the two insurance names set the currency and are left out of the name.

**Slicing**
- Six stages, one PR each: one per feature.

**Out of scope**
- Currency conversion and a grand total, charts, reminders, an edit history, importing from inside the app.
