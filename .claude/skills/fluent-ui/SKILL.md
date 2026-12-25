---
name: fluent-ui
description: Use when designing, implementing, reviewing, or refactoring user-facing workflows in Financial.Web, including forms, transaction entry, grids, totals, tree views, charts, headers, toolbars, dialogs, drawers, validation, warnings, errors, notifications, responsive/adaptive layouts, and accessibility.
---

# Fluent UI Skill

Steps for UI work in `Financial.Web` (React and TypeScript), the only front end. The rules are in `docs/rules/ui.md` and
`docs/ui/`; this skill applies them. Do not copy a current screen blindly: correct it when it breaks a rule.

## 1. Read

Read `docs/rules/ui.md` in full, then do its "Required reading". Also look at:

- the current screen, its shared components and the theme;
- its validation, loading, error and saving patterns;
- the API DTOs and `src/Financial.Web/src/api/types.ts` when visible data changes;
- the existing tests;
- the current Fluent page of each component you add or use differently: `docs/ui/react.md` §Fluent documentation has the
  commands.

## 2. Assess

Before coding, write the "Required design output" of `docs/rules/ui.md`. Ask a focused question when a product or
financial rule cannot be inferred safely.

## 3. Implement

Follow `docs/ui/`. `references/component-selection.md` helps to choose a control or a message.

Keep the meaning the same across views: terms, field order, labels, required marks, actions, validation wording, status,
formats, what a total covers, keyboard flow, selection, sorting and filtering.

Cover every state that applies, not only the successful one.

## 4. Verify

1. Go through `docs/ui/review-checklist.md` in full for every touched view or component.
2. Have `.claude/agents/ui-reviewer.md` review the change.
3. Run the checks in `docs/rules/implementation.md` §Checks to run. For an API change, update the snapshot, `types.ts` and
   contract tests in the same change. For a critical workflow, run its Playwright test when practical.
4. Look at the view in a browser. Open **and** close any inline form. Check a colour by sampling the pixel, not by eye.

## 5. Report

UX decisions, accessibility, state behaviour, files changed, tests run, and assumptions or limitations left.
