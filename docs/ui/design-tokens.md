# Design Values

Colours come from the Fluent theme, as CSS variables such as `var(--colorNeutralForeground1)`. Do not repeat raw
colours, font sizes, radii, shadows or z-index values in feature code. The brand and status colours are decided in
`decisions/ADR-005-brand-and-status-colors.md`.

## Spacing

Use a 4px rhythm: Fluent's `spacingVertical*` and `spacingHorizontal*` variables, or the same values in pixels.

| Value | Use |
|---:|---|
| 4px | Icons and very small gaps; 4 to 8px between a label and its control |
| 8px | Closely related elements |
| 12px | Compact groups |
| 16px | Standard gap between controls, fields and components |
| 24px | Between sections; page padding on wide screens |
| 32px | Major page separation |
| 40px and more | Rare, deliberate separation |

## Breakpoints

| Tier | Window width |
|---|---:|
| Wide (desktop) | 1024px and up |
| Medium (tablet) | 600 to 1023px |
| Narrow (phone) | up to 599px |

The number of form columns follows the width of the form, not of the window: `react.md` §Layout.

Below 600px the navigation becomes a drawer and grids become stacked cards (`styles/data-table.css`). The value is in
`styles/breakpoints.ts` for code and repeated as `@media (max-width: 599px)` in CSS: keep both the same.

## Typography

- Use Fluent's font sizes and weights, with a clear order: page title, section title, group heading, body, caption.
- Use sentence case.
- Use figures of equal width for financial values where supported.
- Do not put essential information only in small text.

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
| Success, danger, warning and information | See ADR-005 |
| Focus | `colorStrokeFocus2` |

Pair a status colour with text, an icon or another sign that is not colour.

## Surfaces

Use cards only for distinct groups, with little or no elevation. Shadows are for layers above the page: dialogs, menus,
drawers and floating panels. Avoid nested containers and extra borders.

## Component states

Interactive controls define the states that apply: default, hover, focus-visible, pressed, selected, disabled, read-only,
loading, error, warning, success.
