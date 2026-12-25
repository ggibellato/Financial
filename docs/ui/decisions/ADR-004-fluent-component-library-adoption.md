# ADR-004: Fluent as the UI Standard and Component Library

## Status

Accepted. Includes the former ADR-001 (UI standards stack).

## Context

The app has many forms, grids, trees, charts and totals. Its components were hand-built, each with its own look and
behaviour, and there was no shared visual language, accessibility baseline or way to review a workflow.

## Decision

- **Microsoft Fluent 2** is the visual and component design system.
- `Financial.Web` uses **Fluent UI React v9**: `@fluentui/react-components` (components, theming, `FluentProvider`) and
  `@fluentui/react-icons`.
- **WCAG 2.2 AA** is the accessibility baseline.
- **Nielsen Norman Group heuristics** are used to review workflows.
- `docs/ui/` is the authority for the decisions specific to this app.

## Consequences

- No other design system or component library is added without a new ADR.
- Fluent guidance does not override accessibility or a confirmed financial requirement.
- An existing screen is still improved when it breaks these standards.
- ADR-005 sets the brand and status colours.
