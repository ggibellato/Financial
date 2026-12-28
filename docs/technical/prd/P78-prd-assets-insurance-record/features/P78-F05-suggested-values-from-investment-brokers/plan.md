# Implementation Plan: Suggested Values from Investment Brokers

**Prerequisites:**
- F02 and F04 merged. Branch `feature/P78-F05-broker-suggestions` off `origin/main`.
- No new package, configuration or environment variable.
- No comments in code, except the XML comments the OpenAPI document needs on the controller.
- Local checks run on a copy of the data, on ports 5205 and 5195. `npm ci` in the worktree before any web check.

One stage, one PR, with no file limit, by the user's decision (2026-12-28).

### Stage 1: Broker link and suggestions, back end and page (PR 1)

**1. Value on a date** - Prove with a failing test that a fully withdrawn balance asset can leave a remainder on a later date, then add the Domain rule for whether an asset was held on a date.

**2. Investment query** - Add the query that lists brokers with their portfolios and works out what chosen portfolios were worth on a date, with what the reasons need.

**3. Domain and storage of the link** - Add the broker link to the asset line, allow one source per line, and read and write it in the CashFlow data file.

**4. Port and adapter** - Declare the port and its models in CashFlow, and translate the Investment query in the API host.

**5. Services** - Let the asset line service set, check, clear and list broker links, and give broker lines a suggestion or a reason.

**6. API** - Add the broker list endpoint, then regenerate the API contract and the web types.

**7. Line dialog** - Load the brokers with the lines, group the sources, and add the portfolio checkboxes with every state in the spec.

**8. Review and docs** - Check a broker suggestion on the record page in the running app, go through the UI review checklist, update the baseline docs, list the new component for mutation testing, and tick this feature's PRD boxes and the last cross-feature one in their own commit.
