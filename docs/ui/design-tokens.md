# Design Values

Colours come only from the Fluent theme, as CSS variables such as `var(--colorNeutralForeground1)`. Do not repeat raw
colours, font sizes, radii, shadows or z-index values in feature code. The brand and status colours are decided in
`decisions/ADR-005-brand-and-status-colors.md`.

## Spacing

Use a 4px rhythm: Fluent's `spacingVertical*` and `spacingHorizontal*` variables, or the same values in pixels.

| Value | Use |
|---:|---|
| 4px | Icons and very small gaps |
| 8px | Closely related elements |
| 12px | Compact groups, label to control |
| 16px | Standard gap between controls, fields and components |
| 24px | Between sections; page padding on wide screens |
| 32px | Major page separation |
| 40px and more | Rare, deliberate separation |

## Breakpoints

| Tier | Width | Form columns |
|---|---:|---:|
| Wide (desktop) | 1024px and up | 4 |
| Medium (tablet) | 600 to 1023px | 2 |
| Narrow (phone) | up to 599px | 1 |

Below 600px the navigation becomes a drawer and grids become stacked cards (`styles/data-table.css`). The value is in
`styles/breakpoints.ts` for code and repeated as `@media (max-width: 599px)` in CSS: keep both the same.

## Typography

- Use Fluent's font sizes and weights, with a clear order: page title, section title, group heading, body, caption.
- Use sentence case.
- Use figures of equal width for financial values where supported.

## Colours

| Use | Variable |
|---|---|
| Main text | `colorNeutralForeground1` |
| Supporting text | `colorNeutralForeground2`, `colorNeutralForeground3` |
| Page and content background | `colorNeutralBackground1` |
| Secondary background | `colorNeutralBackground2` |
| Hovered background | `colorNeutralBackground1Hover` |
| Borders | `colorNeutralStroke2`; stronger: `colorNeutralStroke1` |
| Brand text and single-series charts | `colorBrandForeground1` |
| Success, danger, warning text | See ADR-005 |
| Focus | `colorStrokeFocus2` |

Pair a status colour with text, an icon or another sign that is not colour.

## Surfaces

Use cards only for distinct groups, and elevation only for dialogs, menus and drawers. Avoid nested containers and extra
shadows and borders.

## Component states

Interactive controls define the states that apply: default, hover, focus-visible, pressed, selected, disabled, read-only,
loading, error, warning, success.
