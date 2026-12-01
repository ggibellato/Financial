# Implementation Plan: Balance Holding Migration Tool

**Prerequisites:**
- F01, F02 and F03 merged (they are on `main`). F04 is not needed; if it merges first, rebase and keep the invested reading in `spec.md` §8.4.
- .NET 10 SDK. No new packages, environment variables or configuration keys; no web change, so no `npm ci`.
- Work on a branch off `origin/main` per PR. Use a worktree only if another session is using the repo folder (F04 may be built in parallel and shares `Asset.cs`).
- Read `spec.md` in this folder, including §12; its item 1 (**Conflict**: refuse `--write` for entries entered after a later deposit until `--quantity-at` is passed) needs the user's confirmation before PR 1 starts. Every rule, name, message and test referenced below is defined there.
- No code comments and no XML doc comments in new or changed code (`CLAUDE.md`).
- Never point the tool, a test or a manual check at `data/data-investment.json`; use temp copies only.

### Stage 1: Conversion use case (PR 1)

**1. Conversion rule** - Add the Domain rule that checks whether a holding can be converted, describes what blocks it, turns each Buy into a Deposit and each price into a balance entry, and flags entries entered after a later deposit with both possible values and the chosen one.

**2. Conversion on the asset** - Add the asset operation that applies the rule in one step, refusing a blocked, already converted or unresolved holding without changing anything, and switching the holding to Balance past the tracking-mode lock.

**3. Migration use case** - Add the request and report DTOs, the service interface and the Application service that resolves the named holdings, pre-checks them, converts and verifies them in one repository save (rolling back on a dry run or a failed verification) and returns the per-holding report. List its internal abort signal as handled in the service layer in the exception-mapping test. In the docs commit, add the F05 and cross-feature acceptance-criterion ids to the PRD.

### Stage 2: Shared data-file safety helpers (PR 2)

**4. Move the guard and the backup** - Move the live data file guard and the migration backup from the CashFlow import tool into Shared Infrastructure, with the live file's path as a parameter and the backup's time from a clock, switch the CashFlow tool to them, and move their tests with them.

### Stage 3: The tool (PR 3)

**5. Tool project and arguments** - Create the Investment balance-holding migration tool project and its test project, add both to the solution and the tool to the coverage exclusion, and add the argument parsing for the data file, the holdings, write mode and the quantity option.

**6. Backup-before-write storage** - Add the storage wrapper that backs the data file up on the first write and then writes through the existing stage-then-move storage.

**7. Command and console output** - Add the command that refuses the live file, loads the copy, runs the migration use case and maps every outcome and failure to its message and exit code, the report formatter for the per-holding blocks and outcome lines, and the one-line entry point.

**8. README and PRD** - Document the tool, its exit codes and the temp-copy procedure in the README. With the user's go-ahead, run a dry run on a temp copy of the investor's file and report only counts and pass/fail in the PR body. In the last commit, tick the F05 PRD boxes. In each PR, record any deviation from this spec, plan or PRD in its own docs commit and in the PR body.
