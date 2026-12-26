# Implementation Plan: Tax Page Bens e Direitos Dialog

**Prerequisites:**
- P73 PRD update merged (#1582) and this spec merged; F05 merged (#1581).
- One web-only PR on `feat/p73-f06-bens-e-direitos-dialog` off `origin/main`.
- No API or contract change. The browser check uses the dev API on the dev data, never port 8080.

### Stage 1: Bens e Direitos dialog (one PR)

**1. Types, client and formatters** - Alias the F05 response types, add the client method for the endpoint and the two
Brazilian formatters (spec §3).

**2. Data hook** - Add the hook that fetches the dialog content when a target is set, with loading, a fixed error
message, retry and a guard against stale responses.

**3. Copy button** - Add the copy button with its Copied and Copy failed states, the 2-second reset and the status
announcement.

**4. Dialog** - Add the dialog with focus on the title, focus return on close, and every state of spec §6.

**5. Tax page** - Show the row button on FII rows of a BR workbook, open the dialog for the chosen row, and render it.

**6. Checks and PRD** - Run the browser check and the UI review, then tick the PRD's F06 boxes and cross-feature `-04`
in their own commit.
