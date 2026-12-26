# Spec: Remove the Administrator CNPJ Field

**Complexity:** medium

## 1. Technical Overview

**What:** The optional `AdministratorCnpj` asset field added by P69-F06 is removed from every layer: the asset form and
asset summary tab, the four asset DTOs and the two services that fill them, the OpenAPI contract and generated Web
types, the `Asset` entity, and the stored investment data (data version 11).

**Why:** P73 takes the administrator of a fund from CVM's fund register (F03), so the hand-typed value is no longer read
by anything. No calculation ever used it: it was only stored, edited and shown. Keeping it would leave two sources for
the same fact, and the stored one goes stale when a fund changes administrator.

**Scope:**
- Included: everything in §4, in three PRs; data migration version 11; P69's PRD update (criterion `-02` superseded,
  `-03`, `-05`, `-06`, `-07` and `-08` reduced to the fund CNPJ, a description note); the P73 PRD's F01 stage text corrected to match.
- Excluded: the fund `Cnpj` field, its validation and CVM quota pricing (P69-F07) are unchanged; P69's feature folders
  stay as the record of what was built; the IRPF text itself (F05).

**PRD traceability:** Capabilities → §3 and §4; Experience → §4 Stage 1; Error Handling → §3 (unknown request fields,
migration) and §6; Section 9 `P73-F01-remove-the-administrator-cnpj-field-01` to `-06` → §7. F01 has no Consumes,
Provides or cross-feature criteria.

**Decisions taken with the user (2026-12-06):** remove the field because CVM decides the administrator; migration step
version 11; three stages (web, API contract, domain and data); the API-contract stage may exceed 15 files because the
same one-line fixture deletion repeats across web tests; P69's PRD update ships in stage 1, with the test that traced
its criterion `-02`.

## 2. Architecture Impact

Removal only, inside the Investment bounded context, from the outside in so every caller keeps compiling: the web stops
showing and sending the field, then the API contract drops it, then the Domain and the stored data lose it. No new
dependency, project or endpoint.

```mermaid
graph TD
    S1["Stage 1: Financial.Web form, summary tab, Assets page, cnpj utils"] --> S2["Stage 2: Application DTOs and services, OpenAPI snapshot, generated types"]
    S2 --> S3["Stage 3: Domain Asset, InvestmentDataMigrations v11"]
```

**Interim behaviour:** the generated request types require `administratorCnpj` until stage 2, so after stage 1 the web
sends null when creating an asset and sends the stored value back unchanged when updating one. Stored values survive
until the version 11 migration removes them all at once. After stage 2 the endpoint no longer knows the field; after
stage 3 the stored key goes.

## 3. Technical Decisions

| Decision | Choice | Alternative | Why |
|---|---|---|---|
| Stored data | Data version 11: a migration step removes `AdministratorCnpj` from every asset of `ActiveBrokers` and `HistoricBrokers` with the existing `RemoveAssetProperty` helper | Rely on System.Text.Json ignoring the unknown key until the next save | Same pattern as version 10 (`CorporateActions`): explicit and testable. The step runs on load; the key leaves the file at the next save |
| Requests that still send the field | Ignored: the API's JSON options have no `UnmappedMemberHandling`, so an unknown `administratorCnpj` is dropped and the request succeeds | Reject unknown fields with 400 | PRD F01 Error Handling asks for the request to succeed |
| PR order | Web, API contract, Domain and data | One PR | `docs/rules/design.md` PR size; each stage leaves `main` deployable |
| Web fixtures | Stage 2 deletes `administratorCnpj: null` from the web test fixtures in the same PR that regenerates the types | Earlier, in stage 1 | Object literals typed with the generated DTOs fail type-checking with an unknown property only once the type loses it; before that the line is valid |
| Application tests that set the field through the Domain | Removed in stage 2 together with their DTO assertions | Keep the setup lines until stage 3 | A setup without an assertion tests nothing |
| P69 criterion `-02` | Stage 1 rewrites its line as `~~P69-F06-brazilian-cnpj-identifiers-02~~ Superseded by P73-F01: …` (no bold ID) | Keep the ID and add a note | `.github/scripts/ac-traceability.ps1` counts a criterion only when its line starts with a bold ID; its one tagged test (`AssetFormDialog.test.tsx`) goes in stage 1 |
| P69 criteria `-03`, `-05`, `-06`, `-07`, `-08` | Reworded in stage 1 to the fund CNPJ only; their tests keep the fund-CNPJ part and drop the administrator part when the field goes (stages 1 and 2) | Supersede them too | The fund-CNPJ behaviour they describe is still live |
| Proving the contract change (`-05`) | A new `OpenApiContractTests` test asserts no schema in the generated document has an `administratorCnpj` property | Rely on the snapshot diff alone | The snapshot test passes after any regeneration; an explicit assertion is traceable |

## 4. Component Overview

**Stage 1 — Web** (branch `refactor/p73-f01-remove-administrator-cnpj-web`)

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.Web/src/components/AssetFormDialog.tsx` | Modified | Asset create/edit dialog | Remove the Administrator CNPJ field, its hint, state, validation and "will be removed" message; the country/class change message covers the fund CNPJ only; submitted values no longer carry the field |
| `Financial.Web/src/pages/AssetsPage.tsx` | Modified | Create/update requests | Send `administratorCnpj` as null on create and as the stored value on update; stage 2 drops the property |
| `Financial.Web/src/components/AssetSummaryTab.tsx` | Modified | Asset summary | Remove the "Administrator CNPJ" field; "CNPJ" stays for BR assets |
| `Financial.Web/src/utils/cnpj.ts` | Modified | CNPJ helpers | Remove `acceptsAdministratorCnpj` and its class list |
| `docs/technical/prd/P69-prd-investments-without-quantity/prd-investments-without-quantity.md` | Modified | P69 record | `-02` superseded by P73-F01 without a bold ID; `-03`, `-05`, `-06`, `-07` and `-08` reworded to the fund CNPJ; one-line note in the F06 description that P73-F01 removed the Administrator CNPJ |

Tests: `AssetFormDialog.test.tsx`, `AssetSummaryTab.test.tsx`, `AssetsPage.test.tsx`, `utils/__tests__/cnpj.test.ts`
(see §7).

**Stage 2 — API contract** (branch `refactor/p73-f01-remove-administrator-cnpj-api`)

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.Investment.Application/DTOs/AssetAdminCreateDTO.cs` | Modified | Create request | Remove `AdministratorCnpj` |
| `Financial.Investment.Application/DTOs/AssetAdminUpdateDTO.cs` | Modified | Update request | Remove `AdministratorCnpj` |
| `Financial.Investment.Application/DTOs/AssetAdminDTO.cs` | Modified | Admin read model | Remove `AdministratorCnpj` |
| `Financial.Investment.Application/DTOs/AssetDetailsDTO.cs` | Modified | Asset details | Remove `AdministratorCnpj` |
| `Financial.Investment.Application/Services/AssetAdminService.cs` | Modified | Asset create/update | Stop normalising and setting the administrator CNPJ on create and update; stop mapping it |
| `Financial.Investment.Application/Services/NavigationService.cs` | Modified | Asset details projection | Stop mapping it |
| `Tests/Financial.Api.Tests/Contract/openapi-v1.snapshot.json` | Regenerated | Contract snapshot | Four schemas lose `administratorCnpj` |
| `Financial.Web/src/api/generated/openapi.ts` | Regenerated | Web types | Same |

Tests: `AssetAdminServiceTests`, `NavigationServiceTests`, `BrazilianCnpjAcceptanceTests`, `OpenApiContractTests`, and
the web test files and test utilities whose fixtures set `administratorCnpj` (today:
`acceptance/reporting-currency-react.test.tsx`, `DetailPanel.test.tsx`, `PriceHistoryTab.test.tsx`,
`TransactionsTab.test.tsx`, `useAssetSummary.test.ts`, `useAssets.test.ts`, `useCredits.test.ts`,
`usePriceHistory.test.ts`, `useRealisedGains.test.ts`, `useTransactions.test.ts`, `test-utils/cvmFund.ts`, plus any
fixture line stage 1 left in `AssetFormDialog.test.tsx`, `AssetSummaryTab.test.tsx` or `AssetsPage.test.tsx`).
`useEntityForm.test.ts` used `administratorCnpj` only as an arbitrary key of the generic hook; stage 1 renames it to
`isin`.

**Stage 3 — Domain and data** (branch `refactor/p73-f01-remove-administrator-cnpj-domain`)

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.Investment.Domain/Entities/Asset.cs` | Modified | Asset entity | Remove the `AdministratorCnpj` property, `AcceptsAdministratorCnpj`, `SetAdministratorCnpj` and the branch in `ClearInapplicableIdentityFields` |
| `Financial.Investment.Infrastructure/Persistence/InvestmentDataMigrations.cs` | Modified | On-load data upgrades | `CurrentVersion` 11; a `fromVersion < 11` step calling `RemoveAssetProperty(root, "AdministratorCnpj")` |

Tests: `AssetTests`, `InvestmentSerializerAdapterTests` (see §7).

## 5. API Contracts

No endpoint is added or removed. The `administratorCnpj` property (nullable string, 14 digits) leaves four schemas:
`AssetAdminCreateDTO`, `AssetAdminUpdateDTO` (requests) and `AssetAdminDTO`, `AssetDetailsDTO` (responses) of the
existing asset admin and navigation endpoints.

**Request example after stage 2** (update asset): a client that still sends the field gets the same result as without
it.

```json
{
  "name": "BTCI11",
  "ticker": "BTCI11",
  "country": "BR",
  "class": "RealEstate",
  "cnpj": "09.552.812/0001-14",
  "administratorCnpj": "59.281.253/0001-23"
}
```

Response: 200 with the asset, `cnpj` `"09552812000114"`, and no `administratorCnpj` property. Error codes are
unchanged: an invalid `cnpj` still returns 400 with "Enter a valid 14-digit CNPJ.".

## 6. Data Model

**Investment data file (`data-investment.json`)**, per asset in `ActiveBrokers[].Portfolios[].Assets[]` and
`HistoricBrokers[].Portfolios[].Assets[]`:

| Key | Before (version 10) | After (version 11) |
|---|---|---|
| `Cnpj` | nullable string, 14 digits | unchanged |
| `AdministratorCnpj` | nullable string, 14 digits | removed |
| `Version` (root) | 10 | 11 |

**Migration step (version 11):** when a document of version 10 or older is loaded, `InvestmentDataMigrations.Apply`
removes the `AdministratorCnpj` key from every asset of both broker groups before deserialisation. Nothing else
changes. The next save writes version 11 without the key. Loading never fails because of the key, with or without the
step. The live file (16 values written on 2026-12-06) is migrated in memory by the app; no tool is run and no backup is
taken, as for versions 7 to 10.

## 7. Testing Strategy

| Test File | Type | Stage | Target |
|---|---|---|---|
| `Financial.Web/src/components/__tests__/AssetFormDialog.test.tsx` | Unit (Vitest) | 1 | Form shows no Administrator CNPJ |
| `Financial.Web/src/components/__tests__/AssetSummaryTab.test.tsx` | Unit | 1 | Summary shows CNPJ only |
| `Financial.Web/src/pages/__tests__/AssetsPage.test.tsx` | Unit | 1 | Requests carry no administrator CNPJ |
| `Financial.Web/src/utils/__tests__/cnpj.test.ts` | Unit | 1 | Helper removed |
| `Tests/Financial.Api.Tests/Acceptance/BrazilianCnpjAcceptanceTests.cs` | Integration | 2 | Unknown field ignored; fund CNPJ only |
| `Tests/Financial.Api.Tests/OpenApiContractTests.cs` | Integration | 2 | No schema has `administratorCnpj` |
| `Tests/Financial.Investment.Application.Tests/Services/AssetAdminServiceTests.cs` | Unit | 2 | Administrator parts removed |
| `Tests/Financial.Investment.Application.Tests/Services/NavigationServiceTests.cs` | Unit | 2 | Administrator parts removed |
| `Tests/Financial.Investment.Domain.Tests/Domain/AssetTests.cs` | Unit | 3 | Administrator tests removed |
| `Tests/Financial.Investment.Infrastructure.Tests/Persistence/InvestmentSerializerAdapterTests.cs` | Unit | 3 | Version 11 migration |

| Test Function | Stage | Description | Assertions |
|---|---|---|---|
| `AssetFormDialog`: `[AC P73-F01-remove-the-administrator-cnpj-field-01] shows only the CNPJ field for a BR FII, fund or ETF` (replaces the `P69-F06-…-02` test) | 1 | Open the form for a BR FII, a BR fund and a BR ETF | A "CNPJ" textbox; no textbox named "Administrator CNPJ" |
| `AssetFormDialog`: existing CNPJ validation, masking and "will be removed" tests | 1 | Kept for the fund CNPJ; the administrator variants and the class-change administrator message are removed | Unchanged for the fund CNPJ |
| `AssetSummaryTab`: `[AC P73-F01-remove-the-administrator-cnpj-field-01] shows the CNPJ and no Administrator CNPJ for a brazilian fii` (the `P69-F06-…-03` test keeps its tag for the masked fund CNPJ) | 1 | Render a BR FII with a CNPJ | "CNPJ" shows the masked value; no "Administrator CNPJ" label |
| `AssetsPage`: create and update request tests | 1 | Submit the form | Create carries `administratorCnpj: null`; update carries the stored value unchanged |
| `cnpj.test`: `acceptsAdministratorCnpj` cases | 1 | Deleted with the helper | — |
| `BrazilianCnpjAcceptanceTests.UpdateAsset_WithAnAdministratorCnpjField_SucceedsAndIgnoresIt` `[Trait AC P73-F01-…-04]` | 2 | PUT an update with `administratorCnpj` set | 200; response has the fund CNPJ and no `administratorCnpj`; a GET of the asset details has none |
| `BrazilianCnpjAcceptanceTests.CreateAsset_WithAnAdministratorCnpjField_SucceedsAndIgnoresIt` `[Trait AC P73-F01-…-04]` | 2 | POST a create with `administratorCnpj` set | 201 (or the existing create status); no `administratorCnpj` in the response |
| `BrazilianCnpjAcceptanceTests`: existing `-03`, `-04`, `-06`, `-07` tests | 2 | Theories lose their `administrator` parameter; asserts cover the fund CNPJ only; `GetAssetDetails_ReturnsBothCnpjs` is deleted (the `-04` update test already reads the details) | Fund CNPJ behaviour unchanged |
| `OpenApiContractTests.OpenApiDocument_HasNoAdministratorCnpjProperty` `[Trait AC P73-F01-…-05]` | 2 | Fetch the generated document | No schema has a property named `administratorCnpj` |
| `AssetAdminServiceTests` and `NavigationServiceTests`: administrator CNPJ cases | 2 | Setup and assertions on the administrator CNPJ removed; fund CNPJ cases kept | — |
| `AssetTests`: `SetAdministratorCnpj_AppliesOnlyToAcceptedBrazilianClasses`, `SetAdministratorCnpj_Blank_ClearsIt`, and the administrator part of the reclassification theory | 3 | Removed; the fund CNPJ assertions of the reclassification theory stay | — |
| `InvestmentSerializerAdapterTests.Migrate_FromVersion10_RemovesEachAssetsAdministratorCnpj(brokerGroup)` `[Trait AC P73-F01-…-02]` | 3 | Theory over `ActiveBrokers` and `HistoricBrokers`: a version 10 document whose asset has `Cnpj` and `AdministratorCnpj` is migrated | Asset node has no `AdministratorCnpj` key |
| `InvestmentSerializerAdapterTests.Deserialize_Version10WithAdministratorCnpj_KeepsTheCnpjAndSavesVersion11` `[Trait AC P73-F01-…-02]` `[Trait AC P73-F01-…-03]` | 3 | Deserialize then serialize the same document | Loads without error; asset `Cnpj` unchanged; output has `"Version": 11` and no `AdministratorCnpj` |
| `InvestmentSerializerAdapterTests`: the CNPJ round-trip and "without CNPJs" tests | 3 | Lose their administrator lines | Fund CNPJ round-trips |

**Definition of Done checks:** `P73-F01-remove-the-administrator-cnpj-field-06` is verified in stage 1 by reading P69's
PRD and by `git grep "P69-F06-brazilian-cnpj-identifiers-02" -- Tests Financial.Web/src` returning nothing. After stage
3, `git grep -i administratorcnpj -- Financial.* Tests` returns only the migration step and its tests. Each stage runs
`dotnet test` (stages 2 and 3), and `npm run lint`, `npm test` and `npm run build` in `Financial.Web` (stages 1 and 2).
