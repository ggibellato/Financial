# Implementation Plan: Asset Lines

**Prerequisites:**
- The P78 PRD update and this spec merged. Branch `feature/P78-F01-asset-lines` off `origin/main`.
- No new package, configuration or environment variable.
- No comments in code, except the XML comments the OpenAPI document needs on the controller.
- Local checks run on a copy of the data and on free ports, never on 8080 or 8081.
- `/code-review` and `/simplify` before the push.

One stage, one PR: the user accepted going over the 8 code file limit (2026-12-28).

### Stage 1: Asset lines, back end and page (PR 1)

**1. Domain** - Add the asset line with its sections, their currencies and the rule that orders lines within a section, and hold the lines in the CashFlow data.

**2. Storage** - Read and write the lines in the CashFlow data file, leaving files without lines unchanged, and give the repository and its shared test double the operations the service needs.

**3. Service** - Add the service that lists, creates, updates, moves and deletes lines, with the messages in the spec, and register it.

**4. API** - Add the asset lines endpoints and regenerate the API contract and the web types.

**5. Web data access** - Add the client calls, the section labels and the hook, with moves refreshing the list without hiding it.

**6. Dialog and page** - Add the line dialog and the Asset lines page with its section tables, move buttons and every state in the spec, then its route and menu entry.

**7. Review and docs** - Go through the UI review checklist, update the baseline docs, list the new page and dialog for mutation testing, and tick F01's PRD boxes in their own commit.
