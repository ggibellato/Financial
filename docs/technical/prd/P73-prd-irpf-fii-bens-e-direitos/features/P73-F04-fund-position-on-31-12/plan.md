# Implementation Plan: Fund Position on 31/12

**Prerequisites:**
- P73 PRD update merged (#1574) and this spec merged.
- One PR on its own branch off `origin/main` (`feat/p73-f04-fund-position`).
- No contract, web or data-file change. Tests never read the data file.

### Stage 1: Fund position (PR 1)

**1. Replay rule** - Add the Domain rule that replays a set of transactions up to a date with the unit price only,
resets at quantity 0 and rounds the situation value (spec §3).

**2. Port and result** - Declare the fund position service interface and its result records in the Application layer.

**3. Service** - Implement the service that finds the broker's active and historic records by name, the assets with
the fund CNPJ, and returns the positions on 31/12 of the year and of the previous year with the combined tickers;
register it in the container.

**4. Acceptance tests and PRD** - Add the acceptance tests for criteria `-01` to `-06` through the host, and tick the
PRD's F04 boxes in their own commit.
