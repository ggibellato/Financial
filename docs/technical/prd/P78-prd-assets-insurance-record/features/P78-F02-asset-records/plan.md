# Implementation Plan: Asset Records

**Prerequisites:**
- Asset lines merged. The PRD update and this spec merged. Branch `feature/P78-F02-asset-records` off `origin/main`.
- No new package, configuration or environment variable.
- No comments in code, except the XML comments the OpenAPI document needs on the controller.
- Local checks run on a copy of the data and on free ports, never on 8080 or 8081.
- `/code-review` and `/simplify` before the push, on the final code.

One stage, one PR: the user accepted going over the 8 code file limit (2026-12-28).

### Stage 1: Asset records, back end and page (PR 1)

**1. Domain** - Add the asset record with its values, the rules for the lines it shows and the section totals, and lock the section and currency of a line that has values.

**2. Storage** - Read and write records in the CashFlow data file, with each value pointing to its line and files without records unchanged, and give the repository and its shared test double the operations the services need.

**3. Services** - Add the service that lists, reads, creates, updates and deletes records, with the messages in the spec, and make the asset line service refuse to delete a line with values.

**4. API** - Add the asset records endpoints and the answer for a date already used, then regenerate the API contract and the web types.

**5. Router and leave guard** - Move the app to the router that can hold back a navigation, with a plain page for a crash, and add the guard for unsaved changes. Check that every existing page still opens before going on.

**6. Web data access** - Add the client calls, the form rules and the hook that holds the open record and what was typed.

**7. Form and page** - Add the record form and the Assets and insurance page with every state in the spec, then its route and menu entry.

**8. Asset lines page** - Offer Deactivate in place of Delete for a line with values, and show its section and currency as read-only with the reason.

**9. Review and docs** - Go through the UI review checklist, update the baseline and UI docs, list the new form and page for mutation testing, and tick this feature's PRD boxes in their own commit.
