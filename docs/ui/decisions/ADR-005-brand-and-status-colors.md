# ADR-005: Brand and Status Colours

## Status

Accepted. Updated on 2026-11-21: components use the Fluent variables directly.

## Context

The app had no single brand colour: a declared purple was barely used, and a blue (`#007ACC`) was repeated by hand in many
files. Each status colour had two to four competing values.

## Decision

- **Brand:** Fluent 2's default blue, through the unchanged `webLightTheme` and `webDarkTheme`. It is close to the blue the
  app already had, and blue is the user's company colour.
- **Status colours:** Fluent's own status palette.
- **One source:** component CSS uses the theme's variables, such as `var(--colorNeutralForeground2)`. Apart from
  the exception below, the app's only colour variables are `--text` and `--bg` in `index.css`. They paint the page outside
  the `FluentProvider` and equal the theme's Neutral Foreground2 and Background1.

| Status text on a neutral surface | Variable |
|---|---|
| Success | `colorStatusSuccessForeground1` |
| Danger | `colorStatusDangerForeground3` |
| Warning | `colorStatusWarningForeground3` |

- **Danger** uses Foreground3 because Foreground1 has a contrast of only 4.16:1 on the dark background, below WCAG AA.
- **Exception:** the "Pending" and "Check refund" tags in the transaction grids use `colorStatusWarningForeground1`, because
  Foreground3 is 4.47:1 on a hovered row in the dark theme.
- **Information** uses Fluent's own components: `MessageBar` with `intent="info"`, or a `Badge` with `color="informative"`.
- **Text on a status background**, such as the sync error banner, uses that status's Background1, Border1 and Foreground1
  together.

## Consequences

- No colour is written as a hex value in component code. Exception: the credit types (`--credit-type-*` in `CreditsTab.css`),
  four categories with their own light and dark values, chosen for contrast.
- Light and dark modes follow the theme.
- A new status colour or exception is checked for contrast in both themes, on hovered rows too, and recorded here.
