# UI and UX Standards

The source of truth for user experience, visual design, accessibility and responsive behaviour of
`Financial.Web` (React), the only front end (`docs/technical/adr/ADR-002-remove-wpf-front-end.md`). It also applies to API,
validation, formatting and calculation changes that the user can see.

`docs/rules/ui.md` says how to work with these documents: what to read, and what to check before finishing.

| Document | Use it for |
|---|---|
| `design-tokens.md` | Spacing, layout, breakpoints, typography, colour |
| `forms-data-and-visualisations.md` | Forms, action buttons, grids, totals, trees, charts, and where a form opens |
| `react.md` | Components, tables, layout, accessibility, focus, required states |
| `status-menu-button.md` | A status that is changed from inside a grid row |
| `review-checklist.md` | The required final review |
| `decisions/` | Why it is so: standards (`ADR-001`), form layout (`ADR-002`), inline or dialog (`ADR-003`), component library (`ADR-004`), colours (`ADR-005`), admin dialogs (`ADR-006`) |

A decision (ADR) is a record of what was decided and why. Do not delete or rewrite it. When a new decision replaces it,
change only its status and link the new one. The rules to follow today are in the other documents.

## Product context

One household uses the app, on its own computer and on phones and laptops through a public address. One person changes
things, and others may only look (P79): see "A person who can only read" in `react.md`. Do not add onboarding, other roles, collaboration, approvals or
enterprise-scale settings without a confirmed requirement.

The current screens are not automatically right. Improve one when it conflicts with a product requirement,
accessibility, financial clarity or these standards. A screenshot shows the current state, not the target.

## Standards

- **Microsoft Fluent 2** is the visual and component system.
- **WCAG 2.2 AA** is the accessibility baseline.
- **Nielsen Norman Group heuristics** are used to review significant workflows.
- No other design or styling system (Material, Bootstrap, Ant Design, Carbon) without approval and an ADR.

When they conflict, the first in this list wins:

1. Security, privacy, safety and accessibility
2. Confirmed product and financial requirements
3. Approved decisions in `docs/ui/decisions/`, as their status says
4. Existing architecture and platform conventions
5. The documents in this folder
6. Nielsen Norman Group heuristics
7. Fluent 2 guidance
8. The current implementation, screenshots and preference

## UX principles

### Accuracy before decoration

- Show currency, unit, date, sign and precision correctly.
- Tell apart planned, pending, confirmed and historical values.
- Tell apart values, percentages, quantities, prices and rates.
- Show what a total covers, such as filtered or all-time.

### Task and context are obvious

Every page shows where the user is, which account, investment, period or category applies, what needs attention, which
action is primary and what it will do.

### Context is preserved

Do not reset filters, sort order, selection, dates, scope, entered values or the open view unexpectedly. Saving keeps
the context. A failed save keeps the entered data, unless a documented technical reason prevents it.

### Easy to scan

Use predictable headings, stable columns, right-aligned numbers, clear totals, restrained grouping, and visible
filters and sort state.

### One primary action per form

A form has one primary save action, with Cancel as its only secondary button. Independent actions side by side, such as
Move and Delete, are all primary: see "Action buttons" in `forms-data-and-visualisations.md`.

Use specific labels: "Add expense", "Delete investment", "Retry". Avoid "OK", "Submit" and "Continue" unless the effect
is clear.

### Errors are prevented, then recoverable

Prevent invalid actions where practical. An error says what happened and how to correct it, stays near its field or
region, keeps the entered values and offers a retry where it helps. Never rely only on a message that disappears.

### Recognition over recall

Keep visible: the selected account, portfolio, category and period; active filters and sort; currency and units;
required fields; chart legends; unsaved changes; and earlier values when a comparison matters. Use the user's own financial
terms, and explain a complex concept where it appears.

### Fast repeated use

Use a predictable field order, a good tab order, keyboard operation, sensible defaults and useful density. Avoid
unnecessary confirmations.

### Progressive disclosure

Show what the current task needs. Put the rest in drawers, expandable sections, overflow menus, detail panes or dialogs.
