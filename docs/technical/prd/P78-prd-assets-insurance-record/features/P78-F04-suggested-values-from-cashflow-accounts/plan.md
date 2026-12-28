# Implementation Plan: Suggested Values from CashFlow Accounts

**Prerequisites:**
- F01 and F02 merged. Branch `feature/P78-F04-account-suggestions` off `origin/main`.
- No new package, configuration or environment variable.
- No comments in code, except the XML comments the OpenAPI document needs on the controller.
- F03 and F06 are built at the same time: keep edits to the shared files small.
- Local checks run on a copy of the data, on ports 5204 and 5194.

One stage, one PR, with no file limit, by the user's decision (2026-12-28).

### Stage 1: Link and suggestions, back end and page (PR 1)

**1. Savings account protection** - Prove with a failing test that a savings account linked to an investment account can be deleted, then fix it, and make the messages about an account in use true for a link.

**2. Domain and storage** - Add the optional source account to the asset line with its checks, and read and write it in the CashFlow data file.

**3. Services** - Let the asset line service set and clear the link, protect a linked account, and add the service that gives a suggestion or a reason for each linked line.

**4. API** - Add the suggestions endpoint, then regenerate the API contract and the web types.

**5. Line dialog** - Load the accounts with the lines and add "Suggest value from", hidden when there is nothing to link.

**6. Record page** - Request suggestions for the date in the form, show them beside each input, and add "Use" and "Use all suggestions" with every state in the spec.

**7. Review and docs** - Go through the UI review checklist, update the baseline docs, list the new components for mutation testing, and tick this feature's PRD boxes in their own commit.
