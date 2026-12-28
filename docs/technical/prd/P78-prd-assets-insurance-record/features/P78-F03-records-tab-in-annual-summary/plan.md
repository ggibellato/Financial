# Implementation Plan: Records Tab in Annual Summary

**Prerequisites:**
- Asset lines and asset records merged. Branch `feature/P78-F03-records-tab` off `origin/main`.
- No new package, configuration or environment variable.
- No comments in code, except the XML comments the OpenAPI document needs on the controller.
- Local checks run on a copy of the data, on ports 5203 and 5193, never on 8080 or 8081.

One stage, one PR: the user accepted going over the 8 code file limit (2026-12-28).

### Stage 1: Records tab, back end and page (PR 1)

**1. Domain** - Add the rule that turns a row's amounts into figures with their change against the previous record.

**2. Service** - Add the service that compares the records up to a year, line by line and section by section, and register it.

**3. API** - Add the endpoint to the Annual summary controller, then regenerate the API contract and the web types.

**4. Web data access** - Add the client call and the hook that loads the comparison for a year.

**5. Tab** - Add the tab with its table and every state in the spec, and put it on the Annual summary page, apart from the loading and errors of the other tabs.

**6. Review and docs** - Go through the UI review checklist, update the baseline docs, list the tab for mutation testing, and tick this feature's PRD boxes in their own commit.
