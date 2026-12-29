# P79 Read-Only Access: summary

Full PRD: [prd-read-only-access.md](prd-read-only-access.md)

## What matters

- **The idea.** Two roles: `admin` (you) and `viewer` (your wife). The app takes the email from the Google sign-in in front of it and looks up the role in a list.
- **The server refuses, not the screen.** Every save sent as a viewer is refused, also when somebody calls the API directly. Hiding the buttons is only for comfort.
- **A viewer's visit changes nothing.** Some pages record a price or a rate when they are opened. For a viewer they show the figure and record nothing.
- **Nothing changes in the installed app yet.** The roles are off until the sign-in is live ([remote-access-plan.md](../../../pending/remote-access-plan.md), step 8).
- **Four features:**

  | Wave | Feature | What it adds |
  |---|---|---|
  | 1 | F01 People and roles | The list of emails and roles, checked on every request |
  | 2 | F02 Saves refused by the server | No save and no recorded figure for a viewer |
  | 3 | F03 Read-only screens | No save buttons, no Admin menu, a "Read only" label |
  | 3 | F04 Read-only public address | A switch that stops saving from the public address, for you too |

## What you need to decide

Nothing is open. Review the "By the AI" list below.

## Decisions already taken

### By you (2026-12-29)

- The public address comes before running two versions side by side.
- A viewer sees no save buttons, entry forms or Admin menu, and the API refuses direct calls too.
- She sees everything in the app; no page is private.
- "Assets and insurance" isn't in her menu, because it is only a form. She sees the same figures in Reports.
- The app has a switch that makes the public address read-only for you too, off by default.
- The app refuses a request without the secret that `door-in` adds, so another container that is hacked can't pretend to be you.
- When the list is missing or broken, the app says that it can't check access, and the "App is failing" alarm emails you.

### By the AI (review these)

**People and roles**
- The list is a file on this computer, apart from the app's settings, because each deploy writes those again. The app has no page to edit it, so nobody who gets in can change it.
- A change to the list works in under 10 seconds, with no restart.
- A broken or missing list refuses everyone, you included, until it is corrected.
- An account that passes Google but isn't on the list sees one plain page and no data.
- The app's logs never hold an email.

**Saves**
- Everything that isn't a plain read is refused by default, so an address added later is protected by itself.
- One exception: the account transactions search, which only reads.
- A viewer can't start or finish connecting the calendar.
- A change that a page makes by itself is skipped for a viewer with no error and no log line, so the page just works.

**Screens**
- Settings keeps only Appearance for a viewer.
- "Read assets current values" stays: she can read the prices, not save them.
- The label is always visible in the top bar.
- When a role changes while the app is open, the screens change the next time the app is opened. The server refuses at once.

**Public address switch**
- You change it in the same file, on this computer only.
- A request that doesn't say which address it used counts as public.

**Slicing**
- Nine stages, one PR each, except stages 2 and 3 of F02, which share one, and the three stages of F03, which are one PR (decided by the user on 2026-12-29). F01 is split in two, the check and then the answer for the web app, to keep each PR small. F02 is split in three for the same reason: refuse the requests, then stop the reads that save, in two steps. Hiding the controls is split in two, CashFlow and Investments, because about 37 files have save actions.

**Out of scope**
- More roles, private pages, a page to manage people, a record of who changed what, and the sign-in itself.
