# Implementation Plan: Read-Only Screens

**Prerequisites:**
- P79 F01 and F02 (#1833, #1834, #1836, #1837) and this spec merged.
- One PR off the updated `origin/main`, with one commit per part, by the user's choice.
- Only test data, on local ports. The access check stays off in the installed app.
- No comments in any code.

### Part 1: The shell

**1. The access answer** - Load it before anything else is shown, keep it in one place, and answer "can this person save?" for the whole app (spec §2, §3).

**2. Pages outside the app** - Show the page for an account that isn't on the list, also when access ends during use, and the error with Try again (spec §5).

**3. Menu, label and marked pages** - Mark the pages that are only for changing data, leave them out of the viewer's menu, show their message when opened by address, and put the label in the top bar (spec §3, §5).

### Part 2: CashFlow

**4. Shared parts** - Make the row actions, their column, the account actions and the status button follow the rule, and keep the reading actions of the Tax page (spec §4).

**5. CashFlow pages** - Take the save controls, forms, column gaps and invitations off each page, and test each one as a viewer (spec §4, §7).

### Part 3: Investments

**6. Investments pages** - The same, with dragging in the tree and the manual prices (spec §4, §7).

### Part 4: Browser test and documents

**7. Browser test** - Run the browser tests with the access check on, and add the viewer's journey over every page (spec §7).

**8. Look at it** - Open every page as viewer and as admin, at both widths and in both colour modes, and go through the UI checklist.

**9. Docs and PRD boxes** - Describe the rule for new pages, the browser test settings and what the web app does with the answer, and tick the criteria in their own commit.
