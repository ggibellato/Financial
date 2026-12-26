# Implementation Plan: Manage Sub-Levels

**Prerequisites:**
- F01 (#1731, #1732, #1733), the F02 PRD review (#1734) and this spec merged.
- One PR on its own branch off `origin/main`; web only, no contract regeneration.
- Local browsing on the dev API (`data/dev/data-cashflow.json`), never the live data file or port 8080.
- Strict no-comments policy in all code.

### Stage 1: Manage sub-levels (PR 1)

**1. Tree helper** - Add the pure helpers that derive descendants, ancestors, visible rows, parent options and the
top-level name from the tree-ordered category list (spec §3).

**2. Categories table** - Show the categories as an indented tree with a keyboard-operable expand/collapse control,
the inherited active state in the Active column and in "Show inactive", and the saved row kept visible after a save.

**3. Row actions** - Add "Add sub-category", block delete for a category with sub-categories, and handle a category
deleted in the meantime with the page alert and a reload.

**4. Category dialog** - Add the Parent select, the inherited Investment and Tithe switches with their hint, the move
note, and the duplicate-name placement on the Parent field after a parent change.

**5. Pickers** - Switch the category pickers and the expense default to the inherited active state.

**6. PRD boxes** - Tick the PRD's F02 boxes and the cross-feature box it completes, in their own commit.
