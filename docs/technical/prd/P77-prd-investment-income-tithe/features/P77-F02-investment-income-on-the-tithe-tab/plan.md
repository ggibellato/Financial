# Implementation Plan: Investment Income on the Tithe Tab

**Prerequisites:**
- F01 merged (#1709, #1710, #1711) and this spec merged.
- One PR off `origin/main`.
- `/code-review` and `/simplify` run on the final code before the push.
- Local checks on the worktree's copied data only, never the live data file or port 8080.
- No comments in any code.

### Stage 1: Investment income on the Tithe tab (PR 1)

**1. Tithe card and year table** - Add the "Income" and "Investment income" lines to the Tithe card and the matching columns with totals to the year table (spec §3, §4), with the TitheTab tests of spec §7.

**2. Docs and checks** - Update the Tithe tab description in `context.md`, run the UI review checklist on the Tithe tab at desktop and mobile widths, and tick the F02 and cross-feature PRD boxes in their own commit.
