# Implementation Plan: Saves Refused by the Server

**Prerequisites:**
- P79 F01 (#1833, #1834) and this spec merged.
- Stage 1 is one PR. Stages 2 and 3 are one PR together, by the user's choice, off the updated `origin/main` after stage 1 is merged.
- Only test data, on a local port. The check is never turned on in the installed app before stage 3 is merged.
- No comments in any code, except the XML comments Swagger reads.

### Stage 1: Refused at the door (PR 1)

**1. The mark** - Add the mark that says whether an address saves when its method doesn't, and put it on the transactions search and on the calendar's two addresses (spec §3).

**2. The refusal** - Refuse whatever isn't a plain read for a person who may not save, before the address runs, with the person's own reason (spec §2, §5).

**3. Tests from the app's own addresses** - Prove the refusal at every address for a viewer, and that the admin is refused at none (spec §7).

**4. Docs and PRD boxes** - Describe the refusal and the mark in the API baseline, and tick the criteria this stage completes in their own commit.

### Stage 2: The permission and the exchange rates (PR 2)

**5. The permission** - Declare the question "may this work save?" in the shared project, answer it in the API for each request and for the work the request starts, and register it (spec §2, §3).

**6. Exchange rates** - Ask before keeping a rate, so a viewer's figure uses it and nothing is stored (spec §2).

**7. Docs** - Describe the permission in the API baseline.

### Stage 3: CashFlow, Investments and the calendar connection (PR 2)

**8. The two data files** - Ask before running a change in each repository, so a viewer's read changes neither the memory nor the file (spec §2).

**9. Calendar connection** - Ask before saving or deleting it (spec §2).

**10. Proof on every read** - Call every read of the running app as a viewer and as the admin, and compare the data (spec §7).

**11. Docs and PRD boxes** - Remove the warnings that a viewer can still save, and tick the remaining F02 criteria in their own commit.
