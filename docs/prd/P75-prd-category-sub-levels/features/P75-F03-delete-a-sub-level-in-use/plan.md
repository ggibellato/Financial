# Implementation Plan: Delete a Sub-Level in Use

**Prerequisites:**
- F05 (#1749) and this spec merged.
- Own worktree and branch off `origin/main`; F06 and F07 may be in progress in theirs.
- Local browsing on the dev API with the worktree's own data copy, never the live data file or port 8080.
- Strict no-comments policy in all code.

### Stage 1: Delete a sub-level in use (PR 1)

**1. Remembered category** - Let a recurring bill replace its remembered category when it is a given one.

**2. Category counts** - Report the expense count, sub-category count and Pots account with each category.

**3. Move and delete** - Add the move to the category delete, with its checks in the spec's order and everything in one save.

**4. API** - Expose the move instruction on the delete route, document it, and regenerate the contract and web types.

**5. Delete dialog** - Add the category delete dialog with its cases, and the option to start on Cancel.

**6. Categories page** - Keep the dialog open through saving and errors, and confirm the result with a message.

**7. PRD boxes** - Tick the F03 boxes and its cross-feature box, and update `context.md`, in their own commit.
