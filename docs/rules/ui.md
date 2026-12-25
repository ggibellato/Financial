# UI Implementation Rule

Mandatory for any change the user can see in `Financial.Web`: screens, shared components, validation, warnings, errors,
notifications, and API contracts or calculations that alter what a screen shows.

`Financial.Web` (React) is the only front end. Current behaviour is not automatically right: improve it when it conflicts
with a product requirement, accessibility, financial clarity or the UI standards.

## Required reading

Before a design, plan, code or review of UI work, read:

1. In full: `docs/ui/README.md`, `docs/ui/design-tokens.md`
2. By section: `docs/ui/forms-data-and-visualisations.md`, `docs/ui/react.md`
3. When you question or change a rule, its record in `docs/ui/decisions/`
4. Before finishing: `docs/ui/review-checklist.md`

To read by section:

- List the headings: `grep -n '^#' docs/ui/forms-data-and-visualisations.md docs/ui/react.md`.
- Read every section about a kind of element the change touches: forms, grids (with Alignment and Totals), trees, charts,
  grid-and-chart pages, or where a form opens.
- When the change adds a Fluent component or uses one differently, follow `Fluent documentation` in `react.md` to read its
  current page.
- Always read `Action buttons`, and in `react.md` always `Accessibility`, `Required state model` and `Verification`.
- Search both files for the touched components (`Dialog`, `MessageBar`, `row action`, `Total`) and read what matches.

Reading by section narrows what you read, never which rules apply. For significant UI work, also use the `fluent-ui`
skill.

## Scope of compliance

A request names an element, not the only rule to check. Whatever the wording ("follow the UI rules", "fix the row-action
position"), check the touched element against **every** applicable rule in `docs/ui/` and this file. Fix or flag any other
rule it already breaks. Skip only what the user explicitly excludes.

## Required process

Before implementing:

1. Look at the current screen, the shared components, the theme, the validation patterns, the API DTOs and the tests.
2. Identify the user's task, the financial context, and the primary and secondary actions.
3. Define every state that applies: initial, loading, empty, validation error, server error, saving, success, disabled,
   unsaved changes.
4. Define the responsive layout, keyboard and focus behaviour, accessible names, zoom, themes and high contrast.
5. Reuse existing components, tokens and patterns before creating new ones.
6. Identify API changes. If a visible DTO changes, follow the OpenAPI steps in the root `CLAUDE.md`.

## Required design output

Before coding a significant UI change, provide:

- the user's task and the financial context;
- current and target behaviour;
- information hierarchy, primary and secondary actions, field order and grouping;
- where the form opens: inline, dialog, drawer or page;
- states, responsive layout, accessibility and focus;
- files to change, tests to add or run;
- assumptions to confirm.

## Completion requirement

UI work is complete only when:

- every item in `docs/ui/review-checklist.md` was checked against each touched view or component;
- `.claude/agents/ui-reviewer.md` has reviewed the change;
- the web app builds and the relevant tests have run;
- the view was run and looked at in a browser. A clean build and green tests do not prove that it looks right;
- visible API changes are in the OpenAPI snapshot, `src/Financial.Web/src/api/types.ts` and the tests.
