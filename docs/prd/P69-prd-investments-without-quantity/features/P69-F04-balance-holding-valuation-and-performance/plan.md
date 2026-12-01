# Implementation Plan: Balance Holding Valuation and Performance

**Prerequisites:**
- F01, F02 and F03 merged on `main` (they are); read F02 §13 and F03 §13 of their specs, which record what was built.
- .NET 10 SDK and Node as pinned in the repo; `npm ci` in `Financial.Web` (worktrees made by Claude Code do not run it).
- Before coding: `docs/rules/implementation.md` (incl. §Tests and §Definition of Done), the `testing-guide-Financial` skill, and for PR 2 and PR 4 `docs/rules/ui.md` with the `docs/ui/*.md` it lists and the `fluent-ui` skill.
- Browser checks run the worktree's own API and SPA on a temp copy of the dev data, never the live data files or port 8080.
- No new configuration or environment variables.

### Stage 1: Invested, closed value and totals (PR 1)

**1. PRD acceptance ids** - Add the F04 criterion ids and the three F04 cross-feature ids to PRD §9 in the PR's docs commit, as the spec lists them.

**2. Remaining invested as the holding's invested amount** - Make the one cost-of-holding rule return the remaining invested amount for balance-tracked holdings, and have the holding valuation use that rule, so every summary, dashboard, breakdown, holdings, ARCA and data-quality aggregate picks it up without changes of its own.

**3. Closed balance holdings** - Add the closed-holding rule to the valuation rules and value a fully withdrawn balance holding at 0, keeping a holding with no transactions as "no balance recorded".

**4. Totals and first investment date** - Count withdrawals at their gross amount in the holding totals, and take the first investment date from the first purchase or deposit.

**5. Aggregates verified end to end** - Confirm through the running host that portfolio, broker, dashboard, broker Holdings and ARCA figures include balance-tracked holdings, sharing one set of balance-holding request helpers with the F02 checks (spec §11).

### Stage 2: Holdings grids (PR 2)

**6. Nullable unit figures in the holdings contract** - Make the holding summary item's quantity and average price nullable and null for balance-tracked holdings, then regenerate the OpenAPI snapshot and the generated web types and fix every call site the type check names.

**7. Shared label and status meanings** - Add the shared "Not applicable, tracked by balance" label and the balance wording for an unavailable value to the web utilities.

**8. Portfolio and broker Holdings grids** - Render the quantity, average price and current price cells of balance rows as not applicable, move their status badge to the current value cell, stop the per-row price request for them, and word the month-start detail as a balance.

### Stage 3: Summary tab (PR 3 and PR 4)

**9. Gross realised gain and flows since the balance** - Add the flows-after-the-entry rule to the valuation rules, carry it on the holding valuation, add the gross realised gain to the asset, expose both on the asset details contract, and regenerate the contract files.

**10. Nullable unit figures in the details contract** - Make the asset details' quantity and average price nullable and null for balance-tracked holdings, and regenerate the contract files.

**11. Balance Summary layout** - Give a balance-tracked holding's Summary tab its tracked-by field, not-applicable fields, deposited/withdrawn totals, gross and net realised gain, and current group with the net-flows note, balance date and status, with no price request or refresh action.

**12. Remaining grids and shared label** - Show the same not-applicable quantity cell in the admin Assets grid and switch the realised-gains grid to the shared label.

**13. Documentation and acceptance ticks** - Update `context.md` with how balance holdings are valued, record any deviation from the spec in its docs commit, and tick the F04 and cross-feature boxes in the PRD in the last commit.
