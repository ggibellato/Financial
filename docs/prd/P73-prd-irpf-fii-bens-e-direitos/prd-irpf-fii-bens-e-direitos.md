# IRPF Bens e Direitos Text for FIIs

## 1. Executive Summary

IRPF Bens e Direitos Text for FIIs adds a "Bens e Direitos" button to every Brazilian real-estate fund (FII) row on the Tax page's Brazil grid. The button opens a dialog with the "Discriminação" text the user types into the IRPF program every year for that fund, the fund CNPJ, the ticker, and the "Situação em 31/12" values for the previous year and for the selected tax year, each with a Copy button.

The user is the single owner of the install, who files the Brazilian IRPF for a portfolio of 17 FIIs held at one broker (XP). Today each text is retyped by hand from the previous declaration, and the 2026 declaration shows the cost: 7 FIIs carry a mistyped administrator CNPJ (`59.281.252/0001-23` instead of `59.281.253/0001-23`), one names an administrator without a CNPJ, one carries another fund's name, and the decimal separator is mixed (`R$ 9.20` and `R$ 9,92`).

The text is built from three sources. Quantity and average cost on 31/12 come from the app's own transactions, combined over every asset with the same fund CNPJ at the same broker, with the average cost worked out without fees, as the past declarations do. The administrator's name and CNPJ come from CVM's FII monthly report for December of the tax year, so they are as of 31/12 even when the declaration is filled in March or April; the fund's full legal name comes from CVM's fund register, because the monthly report holds only an abbreviated name. Both files are cached on disk and checked for a newer copy at most every 12 hours. The broker's legal name and CNPJ come from two new fields on the broker. Because CVM now decides who the administrator is, the stored `AdministratorCnpj` field on assets is removed. The change touches the Investment Domain (broker fields, field removal), Application (position on 31/12, text builder, monthly report lookup interface), Integrations (CVM monthly report and fund register download and cache), Infrastructure (the lookup adapter), the API contract, and `Financial.Web` (broker form, asset form and summary, Tax page dialog).

## 2. Problem and Opportunity

### The Problem

**Retyping the same text every year**
- 17 FII items in the 2026 declaration (calendar year 2025), each 3 to 5 lines of text.
- Each line holds two numbers that change every year: average cost and quota count on 31/12.
- The user copies last year's text and edits the numbers by hand, item by item.

**Typos survive from year to year**
- 7 of 17 FII texts carry `59.281.252/0001-23` for BTG Pactual Serviços Financeiros DTVM, which fails the CNPJ check digits; the correct CNPJ is `59.281.253/0001-23`.
- HGLG11's text names "CSHG RENDA URBANA", copied from HGRU11.
- BCIA11 names its administrator ("BANCO BRADESCO S.A") without a CNPJ.
- Decimal separators are mixed: `R$ 9.20`, `R$ 92.94` next to `R$ 9,92`, `R$ 10,26`.

**The data is already in the app but cannot be reused**
- The app holds every FII transaction; recomputing quantity and average cost on 31/12/2025 matches the declaration for all FIIs checked except RBFM11 (see Out of Scope).
- The app has no fund names (FII assets are named by ticker), no administrator names, and no broker legal name or CNPJ.
- `AdministratorCnpj` was added to assets in P69-F06, but no calculation uses it and it goes stale when a fund changes administrator.

### The Opportunity

- **Retyping → one click:** the button builds the full text and both 31/12 values from transactions, so the yearly work becomes copy and paste.
- **Typos → official data:** the administrator's name and CNPJ come from CVM's FII monthly report for December of the tax year and the fund name from CVM's fund register, so a mistyped or missing administrator CNPJ cannot recur, and BCIA11 gets its administrator CNPJ.
- **Missing data → three small sources:** CVM supplies fund and administrator names, the broker gains a legal name and CNPJ, and the stale `AdministratorCnpj` field is removed in favour of CVM.

## 3. Target Audience

### Primary Users

**Investor filing the Brazilian IRPF (single user)**
- Holds FIIs at a Brazilian broker and declares them under Grupo 07, código 03 of Bens e Direitos every year between March and May
- Already uses the Tax page's Brazil grid as the filing reference for income and gains
- Wants text that can be pasted into the IRPF program without editing, and values that match the declaration's "Situação em 31/12" columns

## 4. Objectives

### Product Objectives

1. **Generate** the Discriminação text for every FII on the Brazil grid of a tax year from data the app holds.
2. **Source** fund and administrator names and the administrator CNPJ from CVM instead of hand-typed values.
3. **Produce** the two "Situação em 31/12" values from transactions, matching the declaration's quantity × average cost.
4. **Remove** the unused `AdministratorCnpj` field so there is one source for the administrator.

### Success Metrics

1. For tax year 2025, all 17 FIIs on the Brazil grid show a text; for each, the generated quantity equals the quantity in the 2026 declaration, with RBFM11 as the one known exception.
2. 100% of generated administrator CNPJs pass the check digits; BTCI11's text contains `59.281.253/0001-23`; BCIA11's text contains an administrator CNPJ.
3. The "Situação em 31/12/2025" value equals the declaration's value to the cent for every FII whose quantity matches (for example BTCI11 3.744,90).
4. After F01, `AdministratorCnpj` appears in no Domain, Application, API contract or Web file, and the data file has no `AdministratorCnpj` key.

## 5. User Stories

### F01. Remove the Administrator CNPJ Field
- As a user, I want the asset form and asset summary to stop asking for and showing an administrator CNPJ so that I don't maintain a value CVM already provides
- As the system, I want existing data files to load after the field is removed so that no data is lost and no error is shown

### F02. Broker Legal Name and CNPJ
- As a user, I want to enter my broker's legal name and CNPJ in the broker form so that they appear in the IRPF text
- As a user, I want an invalid broker CNPJ to be rejected with a message so that the text never carries a wrong CNPJ
- As a user, I want these fields offered only for BRL brokers so that UK brokers are not cluttered with Brazilian fields
- As a user, I want to enter them once for a broker that has both an active and a historic record (XPI) so that every FII held there, active or historic, gets the broker part

### F03. CVM Fund Register
- As the system, I want to keep the last copy of CVM's FII monthly report for a year and of CVM's fund register on disk, checking CVM for a newer copy at most every 12 hours, so that names are available without a download on every click
- As the system, I want to look up a fund by its CNPJ for a tax year and return its administrator's name and CNPJ as reported for December of that year so that the text describes the fund as it was on 31/12, even when I file in March or April
- As the system, I want the fund's full legal name from CVM's fund register so that the text names the fund as its registration does, not by the monthly report's abbreviation
- As the system, I want to fall back to the latest month of the year that has a report when December is not available so that the text can still be built
- As the system, I want a failed download to keep using the last copy so that the text still has names when CVM is unreachable

### F04. Fund Position on 31/12
- As the system, I want the quantity and average cost of a fund on 31/12 of a year, combined over every asset with the same fund CNPJ at the same broker, so that HGLG11 and HGLG11-2 are declared as one item
- As the system, I want the situation value as quantity × average cost so that it matches the declaration's value column

### F05. Discriminação Text Generator
- As a user, I want a text in the declaration's format for a fund in a tax year so that I can paste it into the IRPF program
- As a user, I want the administrator part included when CVM lists an administrator and replaced by the fund CNPJ when it does not so that every FII gets a valid text
- As a user, I want to be told what is missing (CVM names, broker name or CNPJ, fund CNPJ) so that I know whether the text is complete

### F06. Tax Page Bens e Direitos Dialog
- As a user, I want a "Bens e Direitos" button on each FII row of the Brazil grid so that I can get the text without leaving the Tax page
- As a user, I want the dialog to show the text, ticker, fund CNPJ and both 31/12 values with a Copy button each so that I can fill in the declaration field by field
- As a user, I want a confirmation after copying so that I know the clipboard holds the right value

## 6. Functionalities

### F01. Remove the Administrator CNPJ Field

**Capabilities:**
- Remove `AdministratorCnpj` from the Asset entity, its accept rule, the asset admin create, update and read DTOs, the asset details DTO, the navigation projection, the asset form dialog, the asset summary tab and the Web CNPJ helpers.
- The investment data version moves to 11. Its migration step removes `AdministratorCnpj` from every asset, active and historic, when a file of version 10 or older is loaded, the same pattern version 10 used to remove `CorporateActions`. The key leaves the stored file at the next save; the 16 values written on 2026-12-06 are discarded.
- The OpenAPI snapshot and generated Web types are regenerated in the same change; this is an intended wire-format change.
- The fund `Cnpj` field, its validation and CVM quota pricing (P69-F07) are unchanged.
- P69's PRD is updated with the change: criterion `P69-F06-brazilian-cnpj-identifiers-02` (the Administrator CNPJ field) is marked superseded by P73-F01, criteria `-03`, `-05`, `-06`, `-07` and `-08` are reduced to the fund CNPJ, and its description notes that P73 removed the field.
- Delivered in three stages, each leaving `main` deployable: the web pages stop showing and sending the field and P69's PRD is updated; the API contract drops it (DTOs, services, contract snapshot, generated Web types); the Domain drops it and the data version moves to 11.

**Experience:**
- The asset form for a Brazilian fund, FII or ETF shows "CNPJ" only; the "Administrator CNPJ" field is gone.
- The asset summary tab shows "CNPJ" only.

**Error Handling:**
- A data file of version 10 or older that still has `AdministratorCnpj` loads without error and without a warning; the migration step removes the key and the next save writes version 11 without it.
- An API client that still sends `administratorCnpj` on create or update gets the same result as without it; the value is ignored.
- A Tax, Assets or Dashboard page that loaded before the change keeps working after a reload; nothing reads the removed field.

### F02. Broker Legal Name and CNPJ

**Provides:**
- Broker legal name and broker CNPJ (14 digits) (used by F05)

**Capabilities:**
- Two optional broker fields: "Legal name" (up to 120 characters, trimmed) and "CNPJ" (stored as 14 digits, validated with the same rule as the asset CNPJ: 14 digits, check digits, not all digits equal).
- Offered and accepted only for brokers whose currency is BRL; for other currencies both are cleared on save.
- Available on active and historic brokers.
- A broker can have an active and a historic record with the same name (the live data has both an active and a historic XPI). Saving either field on one record also sets it on its same-named twin, as a rename already keeps the twin's name in step (`Investments.RenameBroker`).
- The fields are stored as entered and used for every tax year; there is no per-year history.
- Delivered in two stages, each leaving `main` deployable: the API (Domain, DTOs, service, contract), then the web (broker form and a CNPJ field component shared with the asset form).

**Experience:**
- The broker form (create and edit) on the Brokers page shows "Legal name" and "CNPJ" when the currency is BRL, below the existing fields.
- The CNPJ input accepts the masked (`02.332.886/0001-04`) or digits-only form and displays it masked.
- An invalid CNPJ shows the inline message "Enter a valid 14-digit CNPJ." and blocks saving; other fields keep their values.
- Saving shows the existing success feedback of the Brokers page; a save failure shows the existing error message and keeps the form open with the entered values.

**Error Handling:**
- Invalid CNPJ: inline "Enter a valid 14-digit CNPJ.", save blocked.
- Legal name over 120 characters: inline "Legal name must be 120 characters or fewer.", save blocked.
- Server rejects the save: form stays open, values kept, the page's standard error message shown.
- Currency changed from BRL to another currency: both fields are hidden and cleared on save; the form says so before saving.

### F03. CVM Fund Register

**Provides:**
- For a fund CNPJ and a tax year: fund name (the register's legal name, else the monthly report's name), administrator name and administrator CNPJ as reported for the reference month, or "not listed" (used by F05)
- Report status: the reference month used (December of the tax year, or an earlier month of that year), the date of the cached copy, or "no copy available"; and whether the fund name came from the register (used by F05)

**Capabilities:**
- Source of the administrator: CVM open data, FII monthly report (Informe Mensal de FII), one compressed file per year at `https://dados.cvm.gov.br/dados/FII/DOC/INF_MENSAL/DADOS/inf_mensal_fii_<year>.zip`, refreshed weekly. Fields used from its general file (`inf_mensal_fii_geral_<year>.csv`, `;`-separated, Latin-1): `CNPJ_Fundo_Classe` (masked), `Data_Referencia` (first day of the month), `Versao`, `Nome_Fundo_Classe`, `Nome_Administrador`, `CNPJ_Administrador`.
- Source of the fund name: CVM's fund register, `https://dados.cvm.gov.br/dados/FI/CAD/DADOS/registro_fundo_classe.zip` (about 7 MB), field `Denominacao_Social` of the class record (`registro_classe.csv`, matched on `CNPJ_Classe`), else of the fund record (`registro_fundo.csv`, matched on `CNPJ_Fundo`). The register holds only the current name, so a fund renamed after 31/12 shows its new name; the monthly report's name fields are abbreviated and capped at 60 characters (BTCI11 is "BTG CRÉDITO IMOB FII" there), so its name is used only when the register does not list the fund or has no copy.
- Everything is as of 31/12 of the tax year: the reference month is December of the tax year. When the fund has no December report yet, the latest month of that year with a report is used and reported. A fund with no report in that year is "not listed".
- When a month has more than one report for a fund (resubmissions), the highest `Versao` is used.
- Lookup matches the asset's 14-digit fund CNPJ against `CNPJ_Fundo_Classe` after stripping the mask.
- Both files use the existing CVM file cache of the daily quota source (P69-F07): stored in its folder, checked for a newer copy at most every 12 hours on first use (asking CVM only for a copy newer than the cached one), and replaced only after a complete download that opens and has every required column.
- An administrator CNPJ that fails the check digits is treated as "no administrator".
- The vendor download and parsing live in an Integrations project; the Application layer declares the lookup interface, because F05's text builder is an Application service.
- Delivered in two stages, each leaving `main` deployable: the CVM file parsing and cache (Integrations), then the lookup interface, its adapter and its registration.

**Experience:**
- No user interface of its own; its status is reported in the F06 dialog.

**Error Handling:**
- Download fails (network, HTTP error, timeout of 60 seconds): the last cached copy of that file is used and the monthly report's copy date is reported.
- No cached monthly report and download fails: lookups return "no copy available".
- No cached register and download fails: the fund name comes from the monthly report, and the lookup says so.
- Downloaded file is incomplete or its layout lacks a required column: it is discarded, the previous copy is kept, and the failure is logged.

### F04. Fund Position on 31/12

**Provides:**
- For a fund CNPJ, broker and year: quantity and average cost on 31/12 of the year and of the previous year, and the situation value (quantity × average cost) for both dates (used by F05)
- The list of assets combined into the position: those with a transaction on or before 31/12 of the year (used by F05)

**Capabilities:**
- Combines every asset, active and historic, with the same fund CNPJ at the same broker. The active and historic records of one broker (same name, ignoring case) count as one broker.
- Quantity: sum of the signed quantities of the combined transactions dated on or before 31/12 of the year, every transaction type that changes the quantity included (for example a transfer out).
- Average cost: always the average cost, whatever cost-basis method the broker is set to, because IRPF uses it. It is replayed over the combined transactions up to 31/12 using the unit price only: fees are left out, as the past declarations do (BTCI11: 365 × 10,26 plus R$ 1,11 of fees is declared as 3.744,90).
- When the quantity is 0, the average cost and the situation value are both 0,00; a later purchase starts a new average.
- Situation value: quantity × average cost, rounded to 2 decimals.
- Works for any year with transactions; a fund sold during the year has quantity 0 and value 0,00 on 31/12 of that year and keeps its previous-year value.

**Experience:**
- No user interface of its own; its figures appear in the F06 dialog.

### F05. Discriminação Text Generator

**Consumes:**
- F02: broker legal name, broker CNPJ
- F03: fund name, administrator name, administrator CNPJ as of the reference month, or "not listed"; report status (reference month, copy date, or no copy)
- F04: quantity and average cost on 31/12 of the tax year; situation values for 31/12 of the previous year and of the tax year; the list of combined assets

**Provides:**
- For an FII asset and a tax year: Discriminação text, variation (A or C), ticker, fund CNPJ, situation values for both dates, combined assets, and a list of warnings (used by F06)
- For each asset row of the Tax workbook: whether the asset is an FII (used by F06)

**Capabilities:**
- Applies to Brazilian assets of class RealEstate (FIIs) in a BR tax year, active or historic.
- Each asset row of the Tax workbook says whether the asset is an FII (country BR and class RealEstate), so the Tax page can tell which rows get the button.
- Variation A when CVM lists an administrator with a valid CNPJ:
  `{TICKER}, {FUND NAME}, {ADMINISTRATOR NAME} {ADMINISTRATOR CNPJ}, {BROKER LEGAL NAME} {BROKER CNPJ}. CUSTO MEDIO: R$ {AVERAGE COST} TOTAL DE COTAS: {QUANTITY}`
- Variation C when CVM lists no administrator, does not list the fund, or no report copy is available:
  `{TICKER}, {FUND NAME} {FUND CNPJ}, {BROKER LEGAL NAME} {BROKER CNPJ}. CUSTO MEDIO: R$ {AVERAGE COST} TOTAL DE COTAS: {QUANTITY}`
- Ticker: the base ticker shared by the combined assets (HGLG11 for HGLG11 and HGLG11-2): the leading B3 code of the asset's ticker, four letters or digits followed by two digits (`HGLG11` from `HGLG11-2`, `VILG11` from `VILG11-1`); a ticker that does not start with such a code is used as it is.
- Fund name: the register's legal name; the monthly report's name when the register does not list the fund or has no copy. When neither names the fund or no copy is available, the name is left out together with its comma (`BTCI11, 09.552.812/0001-14, …`), because FII assets are named by their ticker.
- Broker part: omitted together with its leading comma when the broker has no legal name or no CNPJ.
- Formatting: text in uppercase with accents removed; CNPJs masked as `00.000.000/0000-00`; average cost rounded half away from zero to 2 decimals, with a decimal comma (`10,26`) and a dot for thousands (`1.234,56`); quantity without decimals when whole, otherwise with a decimal comma.
- Warnings, one per case: "CVM report unavailable: fund name and administrator are missing."; "Using CVM's {MM/yyyy} report: December {year} is not available for this fund." when an earlier month is used; "Using a CVM copy from {dd/MM/yyyy}." when the copy was last checked with CVM before yesterday (the cache checks at most every 12 hours, so a copy checked yesterday is current); "The broker has no legal name or CNPJ. Add them on the Brokers page."; "{FUND NAME} has no CVM monthly report for {year}." ({TICKER} when no name is known); "Using CVM's short fund name from the monthly report." when the register does not give the name.
- An FII with no fund CNPJ gets no text, only the message "Set the fund CNPJ in the asset form to generate this text."
- Exposed through one read-only endpoint of the Tax API that names the asset as the Assets API does (broker, portfolio, asset name, and the active or historic broker record) and a BR tax year. A non-FII asset or a UK tax year is rejected as a bad request; an FII without a fund CNPJ is a success with the message and no text.
- Delivered in two stages, each leaving `main` deployable: the FII flag on Tax rows, then the text builder and its endpoint; each regenerates the contract snapshot and the generated Web types.

**Experience:**
- No user interface of its own; its output is shown by F06.

### F06. Tax Page Bens e Direitos Dialog

**Consumes:**
- F05: Discriminação text, variation, ticker, fund CNPJ, situation values for both dates, combined assets, warnings
- F05: whether each Tax workbook row is an FII

**Capabilities:**
- The button appears only on FII rows (Brazilian, class RealEstate, as F05's row flag says) when the selected jurisdiction is BR; no other row or jurisdiction shows it.
- The dialog content is fetched when it opens; nothing is fetched for rows that are not opened.
- Values shown: "Situação em 31/12/{year − 1}" and "Situação em 31/12/{year}" in `R$ 1.234,56` form.
- Copy places exactly the shown text or value on the clipboard (values without the `R$ ` prefix, as the IRPF field expects).
- A dialog, not a drawer: copying four values for one row is a short, self-contained task done while switching to the IRPF program, the grid does not need to stay usable meanwhile, and a modal stops the jurisdiction or year from changing under the open content.
- Values are formatted the Brazilian way whatever the browser's language (`R$ 1.234,56`; `1.234,56` when copied).
- Delivered in one web-only change; the API is unchanged.

**Experience:**
- Each FII row has a "Bens e Direitos" icon button in its trailing Actions cell, next to "Open holding", following the grid row-action rule: icon only (a document icon), with a tooltip and an accessible name that includes the row's label ("Bens e Direitos for BTCI11"). Rows that are not FIIs keep only "Open holding".
- Loading: the dialog opens at once with a spinner and "Building the text…".
- Success: the dialog shows, top to bottom: title "Bens e Direitos – {TICKER}"; "Grupo 07 – Código 03"; fund CNPJ (masked) with Copy; the Discriminação text in a read-only multi-line field with Copy; the two situation values with Copy each; when more than one asset was combined, the line "Combined: HGLG11, HGLG11-2"; any warnings as a Fluent warning message bar above the text.
- Copy buttons are primary, standard-size buttons with the visible label "Copy" and an accessible name that says what they copy: "Copy fund CNPJ", "Copy Discriminação", "Copy value for 31/12/{year − 1}", "Copy value for 31/12/{year}".
- Copy: the button's label changes to "Copied" for 2 seconds and a polite live-region announcement says "Copied".
- Copy fails (the browser refuses clipboard access): the button's label changes to "Copy failed" for 2 seconds and a polite announcement says "Couldn't copy. Select the text and copy it yourself."; the text and values stay selectable.
- No fund CNPJ: the dialog shows the F05 message and no text or Copy buttons.
- Server error: the dialog shows "Couldn't build the text." with the app's standard "Try again" button; the grid stays as it was.
- Closing: Escape, the Close button, or clicking outside closes the dialog and returns focus to the row's button.
- The dialog is keyboard operable, with focus moved to the dialog title on open and visible focus on every control.

## 7. Out of Scope

**Other declaration items**
- Shares (Grupo 03), ETFs (Grupo 07, código 06), FIC FIA funds without a ticker (Guepardo), Tesouro Direto bonds, pension plans, P2P loans and other Bens e Direitos groups.
- Items not on the Brazil grid of the tax year (assets with no tax events in that year).

**Other data sources**
- Looking up broker or company names in a CNPJ service; the broker's legal name and CNPJ are typed by the user.
- Administrator changes after 31/12 of the tax year: the December report of the tax year is used, whatever CVM shows later.
- Fees in the cost of a fund: left out to match the past declarations, although the Receita's rule allows brokerage and fees in the purchase cost.
- A fund name as of 31/12: CVM's register has only the current name, so a fund renamed after 31/12 shows its new name.

**Data corrections**
- The RBFM11 quantity mismatch (the app holds 365 quotas on 31/12/2025 where the declaration has 73, a 1-to-5 split held in post-split units since corporate actions were removed).
- Correcting other asset data; the text reflects the transactions as they are.

**Output and workflow**
- Generating all texts at once, exporting them to a file, or filling the IRPF program directly.
- Storing generated texts or a history of what was declared.

## 8. Dependency Graph

| # | Feature | Priority | Dependencies |
|---|---------|----------|--------------|
| F01 | Remove the Administrator CNPJ Field | 2 | None |
| F02 | Broker Legal Name and CNPJ | 1 | None |
| F03 | CVM Fund Register | 1 | None |
| F04 | Fund Position on 31/12 | 1 | None |
| F05 | Discriminação Text Generator | 1 | F02, F03, F04 |
| F06 | Tax Page Bens e Direitos Dialog | 1 | F05 |

### Execution Waves
Features within the same wave can be built in parallel. A wave starts only after every feature in earlier waves is complete.

- **Wave 1**: F02, F03, F04, F01
- **Wave 2**: F05
- **Wave 3**: F06

### Priority levels
- **1** = Essential — product does not work without it
- **2** = Important — significant value addition
- **3** = Desirable — incremental improvement

```mermaid
graph TD
  F01[Remove AdminCnpj]
  F02[Broker fields] --> F05[Text generator]
  F03[CVM report] --> F05
  F04[Position 31/12] --> F05
  F05 --> F06[Tax dialog]
```

## 9. Acceptance Criteria

### F01. Remove the Administrator CNPJ Field
- [x] **P73-F01-remove-the-administrator-cnpj-field-01** The asset form and asset summary tab for a Brazilian FII show "CNPJ" and no "Administrator CNPJ"
- [x] **P73-F01-remove-the-administrator-cnpj-field-02** A version 10 data file with `AdministratorCnpj` on active and historic assets loads without error, and serialising it gives version 11 with no `AdministratorCnpj` key
- [x] **P73-F01-remove-the-administrator-cnpj-field-03** Every asset's `Cnpj` value is unchanged after the version 11 migration
- [x] **P73-F01-remove-the-administrator-cnpj-field-04** A create or update request that includes `administratorCnpj` succeeds and ignores it
- [x] **P73-F01-remove-the-administrator-cnpj-field-05** The OpenAPI snapshot and generated Web types no longer contain `administratorCnpj`
- [x] **P73-F01-remove-the-administrator-cnpj-field-06** P69's PRD marks `P69-F06-brazilian-cnpj-identifiers-02` superseded by P73-F01, and no test is tagged with it

### F02. Broker Legal Name and CNPJ
- [x] **P73-F02-broker-legal-name-and-cnpj-01** A BRL broker saved with legal name "XP INVESTIMENTOS CCTVM S/A" and CNPJ `02.332.886/0001-04` returns both, the CNPJ as `02332886000104`
- [x] **P73-F02-broker-legal-name-and-cnpj-02** The CNPJ `02.332.886/0001-05` is rejected with "Enter a valid 14-digit CNPJ." and nothing is saved
- [x] **P73-F02-broker-legal-name-and-cnpj-03** A legal name of 121 characters is rejected with "Legal name must be 120 characters or fewer."
- [x] **P73-F02-broker-legal-name-and-cnpj-04** A GBP broker's form shows neither field, and a request setting them on a GBP broker stores neither
- [x] **P73-F02-broker-legal-name-and-cnpj-05** Both fields can be set on a historic broker
- [x] **P73-F02-broker-legal-name-and-cnpj-06** Saving the legal name and CNPJ on the active XPI also sets them on the historic XPI, and saving them on the historic XPI also sets them on the active one

### F03. CVM Fund Register
- [x] **P73-F03-cvm-fund-register-01** Looking up `09.552.812/0001-14` (BTCI11) for 2025 returns the register's name "BTG PACTUAL CRÉDITO IMOBILIÁRIO - FUNDO DE CRI - FI IMOBILIÁRIO RESPONSABILIDADE LIMITADA" and an administrator CNPJ that passes the check digits, from its December 2025 report
- [x] **P73-F03-cvm-fund-register-02** Two lookups for the same year within 12 hours make one download of each file
- [x] **P73-F03-cvm-fund-register-03** With the network off and a cached copy, lookups succeed and report the copy's date
- [x] **P73-F03-cvm-fund-register-04** With the network off and no cached copy, lookups report "no copy available"
- [x] **P73-F03-cvm-fund-register-05** A downloaded file missing `CNPJ_Administrador` is discarded and the previous copy stays in use
- [x] **P73-F03-cvm-fund-register-06** A fund whose latest report in the year is for October returns the October values and reports October as the reference month
- [x] **P73-F03-cvm-fund-register-07** A fund whose administrator changed in January of the next year still returns the December administrator for the tax year
- [x] **P73-F03-cvm-fund-register-08** A fund the register does not list, or a lookup with no register copy, returns the monthly report's name and says the name did not come from the register

### F04. Fund Position on 31/12
- [x] **P73-F04-fund-position-on-31-12-01** BTCI11 on 31/12/2025: quantity 365, average cost 10,26, value 3.744,90
- [x] **P73-F04-fund-position-on-31-12-02** HGLG11 on 31/12/2025 at XPI: quantity 13, average cost 163,89, combined assets HGLG11 only (HGLG11-2 was first bought in 2026)
- [x] **P73-F04-fund-position-on-31-12-03** A fund fully sold during the year has quantity 0 and value 0,00 on 31/12 of that year and a non-zero value on 31/12 of the previous year
- [x] **P73-F04-fund-position-on-31-12-04** Two assets with the same fund CNPJ at different brokers produce two separate positions
- [x] **P73-F04-fund-position-on-31-12-05** Two assets with the same fund CNPJ held at the same time at one broker, one in its active record and one in its historic record, produce one position: quantity the sum, average cost the weighted average of both, both listed as combined
- [x] **P73-F04-fund-position-on-31-12-06** A purchase with fees has the average cost of its unit price, and a broker set to FIFO still gets the average cost

### F05. Discriminação Text Generator
- [x] **P73-F05-discriminacao-text-generator-01** For BTCI11, tax year 2025, with a cached December 2025 report and the XPI broker fields set, the text is variation A and ends with `XP INVESTIMENTOS CCTVM S/A 02.332.886/0001-04. CUSTO MEDIO: R$ 10,26 TOTAL DE COTAS: 365`
- [x] **P73-F05-discriminacao-text-generator-02** For BCIA11, tax year 2025, the text contains an administrator name followed by a masked CNPJ
- [x] **P73-F05-discriminacao-text-generator-03** For a fund the report lists without an administrator, the text is variation C and contains the fund CNPJ after the fund name
- [x] **P73-F05-discriminacao-text-generator-04** With no report copy, the text is variation C, has no fund name (`{TICKER}, {FUND CNPJ}, …`), and the warnings include "CVM report unavailable: fund name and administrator are missing."
- [x] **P73-F05-discriminacao-text-generator-05** With a broker without a legal name, the text has no broker part and the warnings include the Brokers page message
- [x] **P73-F05-discriminacao-text-generator-06** The text contains no lowercase letters and no accented characters
- [x] **P73-F05-discriminacao-text-generator-07** An FII without a fund CNPJ returns no text and the message "Set the fund CNPJ in the asset form to generate this text."
- [x] **P73-F05-discriminacao-text-generator-08** A non-FII asset or a UK tax year is rejected by the endpoint
- [x] **P73-F05-discriminacao-text-generator-09** With no register copy, the text uses the monthly report's fund name and the warnings include "Using CVM's short fund name from the monthly report."
- [x] **P73-F05-discriminacao-text-generator-10** For HGLG11-2 the ticker is `HGLG11`, for VILG11-1 it is `VILG11`, and a ticker without a B3 code is used as it is
- [x] **P73-F05-discriminacao-text-generator-11** A copy last checked yesterday gives no copy-date warning; a copy last checked two days ago gives "Using a CVM copy from {dd/MM/yyyy}."
- [x] **P73-F05-discriminacao-text-generator-12** The BR 2025 Tax workbook marks every FII row as an FII and no share, ETF, fund or UK REIT row

### F06. Tax Page Bens e Direitos Dialog
- [x] **P73-F06-tax-page-bens-e-direitos-dialog-01** On the BR 2025 grid, every FII row has a "Bens e Direitos" button and no share, ETF or fund row has one
- [x] **P73-F06-tax-page-bens-e-direitos-dialog-02** On a UK grid, no row has the button
- [x] **P73-F06-tax-page-bens-e-direitos-dialog-03** Opening the dialog for BTCI11 shows the text, `09.552.812/0001-14`, and the values for 31/12/2024 and 31/12/2025
- [x] **P73-F06-tax-page-bens-e-direitos-dialog-04** Copy on the text puts exactly the shown text on the clipboard and the button reads "Copied" for 2 seconds
- [x] **P73-F06-tax-page-bens-e-direitos-dialog-05** Copy on a value puts the value without `R$ ` on the clipboard
- [x] **P73-F06-tax-page-bens-e-direitos-dialog-06** A server error shows "Couldn't build the text." and "Try again" loads the content
- [x] **P73-F06-tax-page-bens-e-direitos-dialog-07** Escape closes the dialog and focus returns to the row's button
- [x] **P73-F06-tax-page-bens-e-direitos-dialog-08** The dialog passes the project's UI review checklist (keyboard, focus, accessible names, zoom)
- [x] **P73-F06-tax-page-bens-e-direitos-dialog-09** When the clipboard refuses, the button reads "Copy failed" for 2 seconds and the announcement says "Couldn't copy. Select the text and copy it yourself."
- [x] **P73-F06-tax-page-bens-e-direitos-dialog-10** For BTCI11 in tax year 2025, each Copy button has its own accessible name ("Copy fund CNPJ", "Copy Discriminação", "Copy value for 31/12/2024", "Copy value for 31/12/2025"), and the row button is named "Bens e Direitos for BTCI11"; in tax year 2026 the value buttons are named for 31/12/2025 and 31/12/2026

### Cross-Feature Integration
- [x] **P73-CF-cross-feature-01** The broker legal name and CNPJ saved in F02 appear in the F05 text of an FII held at that broker
- [x] **P73-CF-cross-feature-02** The fund name, administrator name and administrator CNPJ returned by F03 appear unchanged (uppercased, accents removed) in the F05 text, and F03's report status produces the matching F05 warning
- [x] **P73-CF-cross-feature-03** The quantity, average cost and both situation values from F04 appear in the F05 output, and F04's combined-asset list is returned by F05
- [x] **P73-CF-cross-feature-04** The text, ticker, fund CNPJ, situation values, combined assets and warnings returned by F05 are what the F06 dialog shows, and the rows F05 marks as FIIs are the rows that show the button
