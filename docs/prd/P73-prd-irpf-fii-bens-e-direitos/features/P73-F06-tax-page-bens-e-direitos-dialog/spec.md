# Spec: Tax Page Bens e Direitos Dialog

**Complexity:** medium

## 1. Technical Overview

**What:** On the Tax page, each FII row of a BR workbook gets a "Bens e Direitos" icon button in its Actions cell. The
button opens a dialog that fetches F05's endpoint for that row and shows:
- the fund CNPJ;
- the Discriminação text;
- the two "Situação em 31/12" values;
- the combined assets and the warnings.

Each of the four values has a Copy button that reports "Copied" or "Copy failed".

**Why:** the user fills the IRPF "Bens e Direitos" item for each FII field by field (PRD §2). Copy and paste from the
Tax page replaces retyping.

**Scope:**
- Included: everything in §4, in one web-only PR.
- Excluded:
  - any API change (F05 shipped the endpoint and the row flag);
  - generating every text at once and export (PRD §7);
  - a Playwright spec (user decision; §7).

**PRD traceability:**

| PRD part | Where in this spec |
|---|---|
| Consumes | §2, §5 |
| Capabilities | §3, §4 |
| Experience | §3, §6 |
| Section 9 `P73-F06-tax-page-bens-e-direitos-dialog-01` to `-10` | §7 |
| Cross-feature `P73-CF-cross-feature-04` | §7 |

**Decisions taken with the user:**
- **PRD review (2026-12-08, PR #1582):**
  - a dialog, not a drawer;
  - an icon-only row button next to "Open holding";
  - primary Copy buttons with their own accessible names;
  - a "Copy failed" state;
  - the shared "Try again" error state;
  - the Brazilian number format;
  - one web-only change.
- **Spec interview (2026-12-08):**
  - the dialog's Close button is secondary: it plays Cancel's role, so the UI rule's grey exception is widened from "a confirmation dialog's Cancel" to "a dialog's dismiss button" in this spec's PR;
  - no Playwright spec: Vitest page and component tests plus the browser check.

## 2. Architecture Impact

`Financial.Web` only. No API, contract, data or configuration change. One new client method and the type aliases for
the existing `BensEDireitosDTO`.

```mermaid
graph TD
    P["TaxPage AssetRow (isFii, BR)"] -->|opens| D["BensEDireitosDialog"]
    D --> H["useBensEDireitos (fetch on open, retry)"]
    H --> C["financialApiClient.getBensEDireitos"]
    C --> API["GET tax-workbook/bens-e-direitos/... (F05)"]
    D --> B["CopyButton x4 (Copied / Copy failed, polite status)"]
    D --> F["formatters: Brazilian currency and number"]
```

## 3. Technical Decisions

| Decision | Choice | Alternative | Why |
|---|---|---|---|
| When the button shows | `jurisdiction === 'BR' && group.isFii`, with the jurisdiction from the loaded workbook | Check the ticker or class on the client | F05's flag is the single rule (cross-feature `-04`) |
| Row button | A second `IconAction` in the existing `RowActionsCell`, after "Open holding": `DocumentTextRegular`, label and tooltip `Bens e Direitos for {assetLabel(group)}` | A text button | Grid row-action rule; the 72px Actions column holds two buttons |
| Stable callbacks | `TaxPage` keeps `bensTarget` state (the row's broker, portfolio, asset name, scope and label, plus the workbook's jurisdiction and year) and passes a stable `onOpenBensEDireitos` to the memoised `AssetRow` | An inline arrow | `AssetRow` is `memo`; a new function per render would re-render every row |
| Fetching | `useBensEDireitos(target)` fetches when `target` is set and keeps `isLoading`, `data`, `error` and `retry`. A request whose target has since changed or closed is ignored. | Fetch in the component | Same shape as `useTaxWorkbook` (reducer, retry counter, superseded guard); unit-testable |
| Error text | Fixed `Couldn't build the text.`, never the server's message | `getErrorMessage(err)` | PRD wording; server messages are not written for this dialog |
| Client | `getBensEDireitos(brokerName, portfolioName, assetName, scope, jurisdiction, taxYear)`. Each path segment goes through `encodeURIComponent`; `jurisdiction`, `taxYear` and `scope` are query values. `scope` is sent as the row's own value (`Active` / `Historic`). | Lower-case scope | The API parses the scope ignoring case; the row already carries it |
| Types | `BensEDireitosDto`, `FundPositionOnDateDto` and `DiscriminacaoVariation` aliases in `api/types.ts` from the generated schema | Hand-written types | The generated `openapi.ts` is the contract (CLAUDE.md) |
| Dialog shell | Fluent `Dialog` with `modalType="modal"` and `DialogSurface aria-describedby={undefined}`. Closing on Escape, outside click or Close calls `onClose`. | A drawer | PRD decision |
| Focus | On open, focus moves to the title (`DialogTitle` with `tabIndex={-1}` and a ref, focused in a layout effect). On close, focus returns to the element that opened it, captured when the dialog mounts, as `EntityFormDialog` does. | Fluent's default first-focusable | PRD Experience; checklist "Dialogs restore focus" |
| Title | `Bens e Direitos – {ticker}`, using the base ticker from F05 once loaded and the row label before that; then `Grupo 07 – Código 03` as a subtitle | — | PRD Experience |
| Body layout | A CSS grid of labelled read-only fields, top to bottom: warnings (`MessageBar intent="warning"` with a list), Fund CNPJ (`ReadOnlyInput`, masked with `formatCnpj`), Discriminação (`Textarea readOnly appearance="filled-darker"`, resize vertical, about 5 rows), Situação em 31/12/{year − 1} and Situação em 31/12/{year} (`ReadOnlyInput`, `R$ 1.234,56`), then "Combined: …" when more than one asset was combined. Each field row ends with its Copy button. Below 599px the button wraps under its field. | Plain text with Copy buttons | Read-only fields keep the values selectable when copying fails; labels are visible and associated |
| Copy button | `CopyButton` with props `value`, `subject`. It is a primary, standard-size Fluent `Button` with the visible text `Copy`, `Copied` or `Copy failed` and `aria-label` = that text plus the subject (`Copy fund CNPJ`, `Copied fund CNPJ`, `Copy failed fund CNPJ`), so the visible label is always in the name. It awaits `navigator.clipboard.writeText(value)`; if that rejects or no clipboard API exists, the state is "failed". The state goes back to `Copy` after 2 seconds. A visually hidden `role="status"` span in the same component says `Copied` or `Couldn't copy. Select the text and copy it yourself.` | A copy hook only | One place for the state, timer and announcement; four instances in the dialog |
| Copied values | CNPJ: masked as shown. Text: as returned. Values: `formatBrazilianNumber(situationValue)`, i.e. `3.744,90` without `R$ ` | — | PRD Capabilities |
| Formatters | `formatBrazilianCurrency(value)` = `Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' })`; `formatBrazilianNumber(value)` = `Intl.NumberFormat('pt-BR', { minimumFractionDigits: 2, maximumFractionDigits: 2 })` | `formatCurrency` | The existing helpers follow the browser's language; IRPF wants `1.234,56` always |
| No fund CNPJ | The body is a `MessageBar intent="info"` with F05's `message`; no fields and no Copy buttons; Close stays | — | PRD Experience |
| Loading | `Spinner` with the label `Building the text…`; a visually hidden `role="status"` region that stays mounted says `Building the text…` while loading and `Text ready.` once loaded | `LoadingState` | The PRD asks for a spinner; `LoadingState` has none; the persistent region announces the content arriving |
| Server error | `ErrorState` with the message `Couldn't build the text.` and `onRetry={retry}` (its button reads "Try again"); `useFocusReloadedContent` on the dialog content moves focus to the first field once a retry loads, because a bare `Spinner` does not do what `LoadingState` does | A custom error block | PRD decision |
| Close button | `DialogActions` with one `Button appearance="secondary"` labelled `Close`, left-aligned as the app's action rows are | Primary | User decision; the UI rule is widened in this PR |
| Styles | `makeStyles` with Fluent tokens in the dialog file; no new CSS file | A CSS file | The project's pattern for components; tokens only |

## 4. Component Overview

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.Web/src/api/types.ts` | Modified | Types | Aliases `BensEDireitosDto`, `FundPositionOnDateDto`, `DiscriminacaoVariation` |
| `Financial.Web/src/api/financialApiClient.ts` | Modified | Client | `getBensEDireitos(…)` in the interface and the implementation (§3) |
| `Financial.Web/src/utils/formatters.ts` | Modified | Formatting | `formatBrazilianCurrency`, `formatBrazilianNumber` |
| `Financial.Web/src/hooks/useBensEDireitos.ts` | New | Data | Fetch on open; loading, data, error, retry; superseded guard |
| `Financial.Web/src/components/CopyButton.tsx` | New | Copy | States, 2-second reset, status announcement |
| `Financial.Web/src/components/BensEDireitosDialog.tsx` | New | Dialog | Shell, focus in and out, every state of §6 |
| `Financial.Web/src/pages/TaxPage.tsx` | Modified | Page | The row button on BR FII rows; the chosen row in state and the request memoised from it and the workbook; renders the dialog |
| `Financial.Web/src/hooks/useRestoreFocusOnUnmount.ts` | New | Focus | Captures the opener when a dialog mounts and refocuses it on unmount |
| `Financial.Web/src/components/EntityFormDialog.tsx` | Modified | Shared dialog | Uses `useRestoreFocusOnUnmount` instead of its own copy |

Nine code files: the review moved the dialog's focus restore into a hook shared with `EntityFormDialog` (one over the 8-file guide). `useBensEDireitos` is a thin wrapper over the shared `useAsyncResource`, rejecting with the fixed message so the server's text never shows.

Tests:
- `src/utils/__tests__/formatters.test.ts` (extended)
- `src/api/__tests__/financialApiClient.test.ts` (extended)
- `src/hooks/__tests__/useBensEDireitos.test.ts`
- `src/components/__tests__/CopyButton.test.tsx`
- `src/components/__tests__/BensEDireitosDialog.test.tsx`
- `src/pages/__tests__/TaxPage.test.tsx` (extended)

Docs, in their own commit of this spec's PR: `docs/ui/forms-data-and-visualisations.md` §Action buttons and
`docs/ui/review-checklist.md` widen the grey exception from "a confirmation dialog's Cancel" to "a dialog's dismiss
button (Cancel or Close)".

## 5. API Contracts

No change. Consumes F05's endpoint as is:

`GET /api/v1/financial/tax-workbook/bens-e-direitos/{brokerName}/{portfolioName}/{assetName}?jurisdiction=BR&taxYear=2025&scope=Historic`
returns `BensEDireitosDTO` (`ticker`, `fundCnpj`, `variation`, `text`, `message`, `yearEnd`, `previousYearEnd`,
`combinedAssets`, `warnings`), or a 400 or 404 problem, which the dialog shows as the server error state.

The Tax workbook rows already carry `isFii`, `brokerName`, `portfolioName`, `assetName` and `scope`.

## 6. UI States and Behaviour

| State | What the user sees |
|---|---|
| Initial | Row buttons on BR FII rows only; no request is made until a dialog opens |
| Loading | Dialog open at once: title with the row label, subtitle, spinner `Building the text…`, Close |
| Success | Warnings bar (when any), the four labelled read-only fields each with Copy, "Combined: HGLG11, HGLG11-2" when more than one asset, Close |
| Empty: no fund CNPJ | Info bar with `Set the fund CNPJ in the asset form to generate this text.`; Close |
| Server error | `Couldn't build the text.` with `Try again`; Try again reloads; the grid is untouched |
| Copy success | Button text `Copied` for 2 seconds; status says `Copied` |
| Copy failure | Button text `Copy failed` for 2 seconds; status says `Couldn't copy. Select the text and copy it yourself.`; the field stays selectable |
| Disabled, saving, validation, unsaved changes | Not applicable: read-only content, nothing is saved |

**Keyboard and focus:**
- Tab reaches the Close button, the fields and every Copy button in reading order.
- Escape closes the dialog.
- Focus starts on the title and returns to the row's button on close.
- Focus is visible on every control (Fluent defaults).

**Responsive:**
- Fluent's dialog surface takes the screen width on narrow screens.
- Field rows stack their Copy button under the field below 599px.
- The Tax grid's mobile card layout already shows the Actions cell.

**Zoom and theme:** Fluent tokens only, so light, dark and high contrast follow the theme. The text field grows with
the text scale.

## 7. Testing Strategy

| Test File | Type | Target |
|---|---|---|
| `src/utils/__tests__/formatters.test.ts` | Unit | Brazilian formatters |
| `src/api/__tests__/financialApiClient.test.ts` | Unit | URL, encoding, `ApiError` on non-2xx |
| `src/hooks/__tests__/useBensEDireitos.test.ts` | Unit (`financialApiClient` mocked) | Fetch on target, loading, success, fixed error, retry, superseded request ignored, no fetch without target |
| `src/components/__tests__/CopyButton.test.tsx` | Unit (clipboard mocked, fake timers) | Copied, Copy failed, 2-second reset, announcement, accessible name |
| `src/components/__tests__/BensEDireitosDialog.test.tsx` | Unit (`financialApiClient` mocked) | Every state of §6, copied values, focus on title, Close and Escape |
| `src/pages/__tests__/TaxPage.test.tsx` | Page (`financialApiClient` mocked) | The button on BR FII rows only; opening, closing and returning focus; the right request |

| Test | Criterion | Assertions |
|---|---|---|
| TaxPage: `shows Bens e Direitos only on FII rows of a BR workbook` | `-01` | A BR workbook with an FII row and share, ETF and fund rows → one button, named `Bens e Direitos for BTCI11` |
| TaxPage: `shows no Bens e Direitos button on a UK workbook` | `-02` | A UK workbook with an `isFii` row → no button |
| Dialog: `shows the text, the fund CNPJ and both 31/12 values` | `-03`, CF `-04` | The mocked DTO → text, `09.552.812/0001-14`, `R$ 3.744,90` under `Situação em 31/12/2024` and `31/12/2025`, warnings, `Combined: HGLG11, HGLG11-2` |
| CopyButton: `copies the value and reads Copied for 2 seconds` | `-04` | `writeText` called with the exact text; `Copied`; back to `Copy` after advancing 2000 ms |
| Dialog: `copies a situation value without R$` | `-05` | `writeText('3.744,90')` |
| Dialog: `shows the server error and Try again reloads` | `-06` | Rejected call → `Couldn't build the text.`; Try again → second call → content |
| TaxPage: `Escape closes the dialog and returns focus to the row button` | `-07` | Focus on the title when open; after Escape, focus on `Bens e Direitos for BTCI11` |
| Dialog: `reaches every control by keyboard` | `-08` (with the UI review) | Tab order: fields and Copy buttons, then Close |
| CopyButton: `reports a refused copy` | `-09` | Rejected `writeText` → `Copy failed`; status text; reset after 2000 ms |
| Dialog: `names every Copy button` | `-10` | Names `Copy fund CNPJ`, `Copy Discriminação`, `Copy value for 31/12/2024`, `Copy value for 31/12/2025` for tax year 2025, and `…2025` / `…2026` for 2026 |
| Dialog: `shows F05's message when the fund has no CNPJ` | PRD Experience | Info bar; no Copy button |
| Dialog: `shows the spinner while loading` | PRD Experience | `Building the text…` in a status region |
| Hook: `ignores a response for a closed or changed target` | §3 | Late response does not replace the current state |
| Formatters: `format the Brazilian way whatever the locale` | §3 | `R$ 1.234,56` (non-breaking space accepted) and `1.234,56` |

Each criterion test's `it` text starts with its full criterion ID, as `TaxPage.test.tsx` does
(`'[AC P73-F06-tax-page-bens-e-direitos-dialog-01] shows_bens_e_direitos_only_on_fii_rows_of_a_br_workbook'`); `-NN`
above abbreviates `P73-F06-tax-page-bens-e-direitos-dialog-NN` and `CF -04` abbreviates `P73-CF-cross-feature-04`.

**Definition of Done checks:**
- `npm run lint`, `npm run build`, `npm test` and `npm run test:coverage`.
- The browser check on the dev server (API on the dev data, never port 8080): open the BR 2025 Tax grid, open the
  dialog for an FII, copy each value, try a row without a fund CNPJ, and check Escape and focus return.
- The UI review checklist against the Tax page and the dialog, and the `ui-reviewer` agent.
- The PRD's F06 boxes and `P73-CF-cross-feature-04` are ticked in their own commit.
