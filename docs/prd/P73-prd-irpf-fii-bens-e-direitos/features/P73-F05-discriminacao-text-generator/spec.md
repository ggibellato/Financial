# Spec: Discriminação Text Generator

**Complexity:** medium

## 1. Technical Overview

**What:** A read-only Tax API endpoint that, for one Brazilian FII and one BR tax year, returns:
- the Discriminação text the user pastes into the IRPF program and its variation (A or C);
- the base ticker and the fund CNPJ;
- the fund position on 31/12 of the tax year and of the previous year;
- the combined assets and a list of warnings.

Every asset row of the Tax workbook also says whether the asset is an FII, so F06 knows which rows get the button.

**Why:** the user retypes 17 texts every year and carries typos from one declaration to the next (PRD §2). Everything
the text needs is now in the app:
- broker legal name and CNPJ (F02);
- fund name and administrator from CVM (F03);
- quantity and average cost on 31/12 (F04).

**Scope:**
- Included: everything in §4, in two PRs (§4).
- Excluded:
  - the Tax page button and dialog (F06);
  - generating every text at once, export, or storing texts (PRD §7);
  - fees in the cost and the RBFM11 split mismatch (PRD §7).

**PRD traceability:**

| PRD part | Where in this spec |
|---|---|
| Consumes | §2, §3 |
| Provides | §5 |
| Capabilities | §3, §4, §5 |
| Section 9 `P73-F05-discriminacao-text-generator-01` to `-12` | §7 |
| Cross-feature `P73-CF-cross-feature-01` to `-03` | §7 |

`P73-CF-cross-feature-04` is F06's to test.

**Decisions taken with the user:**
- **PRD review (2026-12-08, PR #1578):**
  - the FII flag on Tax rows;
  - the base ticker as the leading B3 code;
  - the copy-date warning only for a copy last checked before yesterday;
  - the neutral short-name warning;
  - no fund name instead of repeating the ticker;
  - the endpoint names the asset as the Assets API does;
  - average-cost rounding half away from zero.
- **Spec interview (2026-12-08):**
  - two PRs, because one PR would be about 10 code files: the FII flag first, then the text generator and its endpoint. The PRD's "Delivered in one change" line is corrected in this spec's PR;
  - workbook-style endpoint on `TaxWorkbookController` with `jurisdiction`, `taxYear` and `scope` query parameters;
  - the response carries the fund CNPJ as 14 digits and both positions in full (F04's `FundPositionOnDateDTO`).

## 2. Architecture Impact

Additive, inside the Investment bounded context. No new project, configuration key, package or data change. One new
endpoint and one new field on an existing response, both intended wire-format changes: the OpenAPI snapshot and the
generated web types are regenerated in each PR.

```mermaid
graph TD
    C["TaxWorkbookController GET bens-e-direitos"] --> S["Application BensEDireitosService"]
    S --> R["IInvestmentRepository (asset, broker)"]
    S --> P["IFundPositionService (F04)"]
    S --> L["IFundRegisterLookup (F03)"]
    S --> T["Domain DiscriminacaoText (text + variation)"]
    L --> K["IsCopyOutdated (copy last checked before yesterday)"]
    W["TaxWorkbookService"] --> A["Asset.IsFii"]
    S --> A
```

**Interim behaviour:** after PR 1 the Tax workbook rows carry `isFii` and nothing reads it. After PR 2 the endpoint
works, but no page calls it until F06.

## 3. Technical Decisions

### FII flag (PR 1)

| Decision | Choice | Alternative | Why |
|---|---|---|---|
| Where "is an FII" lives | `Asset.IsFii` read-only property: `Country == CountryCode.BR && Class == GlobalAssetClass.RealEstate` | A check in each service | Two call sites (workbook and generator); `docs/rules/implementation.md` §Domain rules: a rule belongs on the entity that owns it |
| Row field | `TaxWorkbookAssetDTO.IsFii` (`bool`, `required`) set from `Asset.IsFii` | Send class and country | F06 needs one yes or no; UK REITs (class RealEstate, country UK) stay false |

### Text and variation (PR 2)

| Decision | Choice | Alternative | Why |
|---|---|---|---|
| Where the text is built | `Domain/Rules/DiscriminacaoText`: a stateless rule taking the parts of the text and returning the text and its variation, with its own Domain test class | Private methods of the service | A stateless algorithm with its own tests qualifies for `Rules/` (§Domain rules); the service stays an orchestrator |
| Variation | Domain enum `DiscriminacaoVariation { A, C }`, serialised as a string | `"A"` / `"C"` strings | Typed in OpenAPI; the DTOs already use Domain enums (`Jurisdiction`) |
| Variation A | When F03 returns `Found` and an administrator name and CNPJ (F03 already drops an administrator whose CNPJ fails the check digits): `{TICKER}, {FUND NAME}, {ADMINISTRATOR NAME} {ADMINISTRATOR CNPJ}{BROKER PART}. CUSTO MEDIO: R$ {AVERAGE COST} TOTAL DE COTAS: {QUANTITY}` | — | PRD §6 |
| Variation C | Every other case (no administrator, `NotListed`, `NoCopy`): `{TICKER}, {FUND NAME} {FUND CNPJ}{BROKER PART}. …` | — | PRD §6 |
| No fund name | When F03 gives no name (`NoCopy`, or `NotListed` with no register name), the name and its comma are left out: `{TICKER}, {FUND CNPJ}{BROKER PART}. …` | Use the asset name | PRD review decision; FII assets are named by ticker |
| Broker part | `, {BROKER LEGAL NAME} {BROKER CNPJ}` when the asset's broker record has both, else empty | — | PRD §6; F02 keeps the active and historic records in step |
| Base ticker | The leading match of `^[A-Z0-9]{4}[0-9]{2}` in the asset's ticker after `ToUpperInvariant`; a ticker without one is used as it is | Strip after `-` | PRD §6: `HGLG11-2` → `HGLG11`, `VILG11-1` → `VILG11`, `RBRR11(OLD)` → `RBRR11` |
| Upper case and accents | Unicode `FormKD` with non-spacing marks removed (`Ç` → `C`, `É` → `E`, `ª` → `A`, `º` → `O`), recomposed, then `ToUpperInvariant` | A replacement table | Covers every accented letter CVM uses, including those not yet seen |
| Numbers | Average cost: `Math.Round(value, 2, MidpointRounding.AwayFromZero)` with a fixed `NumberFormatInfo` (decimal `,`, group `.`), `N2` → `1.234,56`. Quantity: a count of quotas without a thousand separator (`365`, `1250`), with a decimal comma and no trailing zeros when fractional (`12,5`) | `CultureInfo("pt-BR")` | The text must not depend on the server's culture (`docs/rules/implementation.md` item 8) |
| CNPJs | `CnpjRules.Format` (existing) for the administrator, fund and broker CNPJs | — | One mask rule in the app |

### Service, warnings and endpoint (PR 2)

| Decision | Choice | Alternative | Why |
|---|---|---|---|
| Service | `IBensEDireitosService.GetAsync(brokerName, portfolioName, assetName, scope, jurisdiction, taxYear)` returning `Task<BensEDireitosDTO>` | Synchronous | F03's lookup is asynchronous |
| Inputs | Blank names → `ArgumentException` (400). `jurisdiction` not `BR` (parsed as the workbook does) → `ArgumentException`. `taxYear` not a 4-digit year → `ArgumentException`. Asset not found through `IInvestmentRepository.GetAsset(…, scope)` → `KeyNotFoundException` (404). `asset.IsFii` false → `ArgumentException` | A 422 for non-FII | PRD: "rejected as a bad request"; the existing middleware already maps these |
| No fund CNPJ | `200` with `message` "Set the fund CNPJ in the asset form to generate this text.", `ticker` set, every other field null or empty; F03 and F04 are not called | `400` | PRD §6 and criterion `-07` |
| Position | `IFundPositionService.GetPosition(asset.Cnpj, brokerName, taxYear)` (F04): `yearEnd`, `previousYearEnd`, `combinedAssets` passed through unchanged | — | Cross-feature `-03` |
| Lookup | `IFundRegisterLookup.FindAsync(asset.Cnpj, taxYear)` (F03) | — | Cross-feature `-02` |
| Outdated copy | F03's lookup sets `IsCopyOutdated` when the copy was last checked before yesterday (`CvmFundRegisterLookup.CurrentCopyMaxAgeDays`, from its `TimeProvider`); the service only reads the flag | The service compares the copy date with today | The lookup is the adapter that reads the cache metadata (`CheckedAt`), so the age rule lives next to it (moved after F05 shipped). The one-day threshold assumes the store's `RevalidateAfter` stays at or under a day (12 hours today, `Investment:PriceQuotes:Cvm:RevalidateAfter`) |
| Warnings | A list of strings, in this order, each added at most once (§5 table) | Codes for the web to translate | The web shows them as they are; no other language is planned |
| Endpoint | `GET tax-workbook/bens-e-direitos/{brokerName}/{portfolioName}/{assetName}?jurisdiction=BR&taxYear=2025&scope=Historic` on `TaxWorkbookController`, individual `[FromQuery] string?` parameters, `scope` through `InvestmentScopeParser.ParseOrDefault` | Own controller | User decision; matches the workbook GET and the Assets routes |
| Observability | `StartServiceSpan("Investment", nameof(BensEDireitosService), "Get", "BensEDireitos")`, `MarkSuccess` / `MarkFailed` and rethrow | — | `docs/rules/implementation.md` §Public service methods |
| Registration | `IBensEDireitosService` → `BensEDireitosService`, singleton, like `IFundPositionService` | Scoped | Its dependencies are singletons |

## 4. Component Overview

### PR 1: FII flag on Tax rows (branch `feat/p73-f05-fii-flag`)

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.Investment.Domain/Entities/Asset.cs` | Modified | Asset | `public bool IsFii => …` (§3) |
| `Financial.Investment.Application/DTOs/TaxWorkbookAssetDTO.cs` | Modified | Row | `public required bool IsFii { get; set; }` |
| `Financial.Investment.Application/Services/TaxWorkbookService.cs` | Modified | Workbook | Sets `IsFii` in `ToAssetDto` |

Generated:
- `Tests/Financial.Api.Tests/Contract/openapi-v1.snapshot.json`
- `Financial.Web/src/api/generated/openapi.ts`

Tests:
- `Tests/Financial.Investment.Domain.Tests/Domain/AssetTests.cs` (existing class, new tests)
- `Tests/Financial.Api.Tests/Acceptance/BensEDireitosAcceptanceTests.cs` (criterion `-12`)

Three code files.

### PR 2: Text generator and endpoint (branch `feat/p73-f05-text-generator`)

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.Investment.Domain/Rules/DiscriminacaoText.cs` | New | Text rule | `DiscriminacaoText.Build(parts)` returns `(string Text, DiscriminacaoVariation Variation)`; `BaseTicker(string ticker)`; the formatting of §3. `parts` is a record `DiscriminacaoParts(Ticker, FundName?, FundCnpj, AdministratorName?, AdministratorCnpj?, BrokerLegalName?, BrokerCnpj?, AverageCost, Quantity)` in the same file |
| `Financial.Investment.Domain/Entities/DiscriminacaoVariation.cs` | New | Enum | `A`, `C` |
| `Financial.Investment.Application/Interfaces/IBensEDireitosService.cs` | New | Port | `Task<BensEDireitosDTO> GetAsync(…)` (§3) |
| `Financial.Investment.Application/DTOs/BensEDireitosDTO.cs` | New | Response | Record of §5 |
| `Financial.Investment.Application/Services/BensEDireitosService.cs` | New | Service | Validates; reads the asset and its broker record; calls F04, F03 and the text rule; builds the warnings; span |
| `Financial.Investment.Application/DependencyInjection/InvestmentApplicationServiceCollectionExtensions.cs` | Modified | Registration | Singleton |
| `Financial.Api/Controllers/TaxWorkbookController.cs` | Modified | Endpoint | `GetBensEDireitos` (§5), with `///` docs and `ProducesResponseType` 200/400/404 like its neighbours |

Generated: the OpenAPI snapshot and `openapi.ts`.

Tests:
- `Tests/Financial.Investment.Domain.Tests/Rules/DiscriminacaoTextTests.cs`
- `Tests/Financial.Investment.Application.Tests/Services/BensEDireitosServiceTests.cs`
- `Tests/Financial.Api.Tests/Acceptance/BensEDireitosAcceptanceTests.cs` (extended)

Seven code files.

## 5. API Contracts

### PR 1

`GET tax-workbook?jurisdiction=BR&taxYear=2025`: each item of `assets` gains `isFii`. It is `true` for BTCI11 and false
for a share, an ETF, a fund or a UK REIT.

### PR 2

`GET /api/v1/financial/tax-workbook/bens-e-direitos/XPI/FII/BTCI11?jurisdiction=BR&taxYear=2025&scope=Historic`,
with BTCI11 held as 365 quotas at an average of 10,26, the XPI broker fields set, and a December 2025 report cached
today:

```json
{
  "ticker": "BTCI11",
  "fundCnpj": "09552812000114",
  "variation": "A",
  "text": "BTCI11, BTG PACTUAL CREDITO IMOBILIARIO - FUNDO DE CRI - FI IMOBILIARIO RESPONSABILIDADE LIMITADA, BTG PACTUAL SERVICOS FINANCEIROS S.A. DISTRIBUIDOR 59.281.253/0001-23, XP INVESTIMENTOS CCTVM S/A 02.332.886/0001-04. CUSTO MEDIO: R$ 10,26 TOTAL DE COTAS: 365",
  "message": null,
  "yearEnd": { "date": "2025-12-31", "quantity": 365, "averageCost": 10.26, "situationValue": 3744.90 },
  "previousYearEnd": { "date": "2024-12-31", "quantity": 365, "averageCost": 10.26, "situationValue": 3744.90 },
  "combinedAssets": ["BTCI11"],
  "warnings": []
}
```

`BensEDireitosDTO(string Ticker, string? FundCnpj, DiscriminacaoVariation? Variation, string? Text, string? Message,
FundPositionOnDateDTO? YearEnd, FundPositionOnDateDTO? PreviousYearEnd, IReadOnlyList<string> CombinedAssets,
IReadOnlyList<string> Warnings)`

**Warnings**, in this order:

| Case | Text |
|---|---|
| F03 `NoCopy` | `CVM report unavailable: fund name and administrator are missing.` |
| F03 `NotListed` | `{FUND NAME} has no CVM monthly report for {year}.` (the formatted name, or `{TICKER}` when no name is known) |
| `Found` with a reference month other than December of the tax year | `Using CVM's {MM/yyyy} report: December {year} is not available for this fund.` |
| `Found` with a fund name not from the register | `Using CVM's short fund name from the monthly report.` |
| F03 says the copy is outdated (last checked before yesterday) | `Using a CVM copy from {dd/MM/yyyy}.` |
| Broker record without a legal name or without a CNPJ | `The broker has no legal name or CNPJ. Add them on the Brokers page.` |

**Status codes:**

| Case | Status |
|---|---|
| FII with a fund CNPJ | 200 with a text |
| FII without a fund CNPJ | 200 with `message`, no text |
| Jurisdiction not `BR`, `taxYear` not a 4-digit year, blank name | 400 |
| Asset is not an FII | 400 |
| No asset with that broker, portfolio, name and scope | 404 |
| CVM unreachable | 200: F03 falls back to its cache or `NoCopy`, never an error |

## 6. Data Model

No change. Reads:
- the asset's `Name`, `Ticker`, `Country`, `Class` and `Cnpj`;
- the broker record's `LegalName` and `Cnpj`;
- through F04 and F03, the transactions and the cached CVM files.

## 7. Testing Strategy

| Test File | Type | Target |
|---|---|---|
| `Tests/Financial.Investment.Domain.Tests/Domain/AssetTests.cs` | Unit | `IsFii` |
| `Tests/Financial.Investment.Domain.Tests/Rules/DiscriminacaoTextTests.cs` | Unit | Text, variation, formatting, base ticker |
| `Tests/Financial.Investment.Application.Tests/Services/BensEDireitosServiceTests.cs` | Unit | Validation, warnings, wiring of F03 and F04. Uses `StubInvestmentRepository`, stub `IFundPositionService` and `IFundRegisterLookup` in the test class and `RecordingTelemetryTracer` |
| `Tests/Financial.Api.Tests/Acceptance/BensEDireitosAcceptanceTests.cs` | Integration (AC, host) | Criteria `-01` to `-12` and cross-feature `-01` to `-03` through HTTP. Brokers, assets and transactions are created through the API on the seeded test data; CVM is served by `FakeCvmServer` with `CvmFiiMonthlyReportZip` and `CvmFundRegisterZip`; the clock is pinned with `TestClock.At` |

**AssetTests**

| Test Function | Description | Assertions |
|---|---|---|
| `IsFii_IsTrueOnlyForBrazilianRealEstate` (theory) | BR RealEstate; UK REIT; BR share; BR ETF | `true` for the first only |

**DiscriminacaoTextTests**

| Test Function | Description | Assertions |
|---|---|---|
| `Build_WithAdministrator_IsVariationA` | Every part | The full variation A text, literal; `A` |
| `Build_WithoutAdministrator_IsVariationCWithTheFundCnpj` | No administrator | `{TICKER}, {NAME} {FUND CNPJ}, …`; `C` |
| `Build_WithoutFundName_LeavesTheNameOut` | No name, no administrator | `BTCI11, 09.552.812/0001-14, …` |
| `Build_WithoutBrokerLegalNameOrCnpj_LeavesTheBrokerPartOut` (theory) | Name missing; CNPJ missing | No broker part and no comma before `.` |
| `Build_RemovesAccentsAndUppercases` | `Crédito Imobiliário`, `Serviços` | `CREDITO IMOBILIARIO`, `SERVICOS`; no lowercase letter |
| `Build_AverageCost_HasTwoDecimalsADecimalCommaAndThousandDots` (theory) | 10,26; 1234,5; 1234567,891; 10,125 | `10,26`; `1.234,50`; `1.234.567,89`; `10,13` (half away from zero) |
| `Build_Quantity_HasNoDecimalsWhenWholeAndADecimalCommaOtherwise` (theory) | 365; 1250; 12,5; 10,09000000 | `365`; `1250`; `12,5`; `10,09` |
| `BaseTicker_IsTheLeadingB3Code` (theory) | `HGLG11-2`, `VILG11-1`, `RBRR11(OLD)`, `hglg11`, `AB` | `HGLG11`, `VILG11`, `RBRR11`, `HGLG11`, `AB` |

**BensEDireitosServiceTests**

| Test Function | Description | Assertions |
|---|---|---|
| `GetAsync_Found_PassesF03AndF04Through` | Stubs return a position and an entry | Text built from them; positions and combined assets unchanged; fund CNPJ digits |
| `GetAsync_NoCopy_WarnsAndBuildsVariationCWithoutAName` | Lookup `NoCopy` | Variation C, no name, the unavailable warning only |
| `GetAsync_NotListed_WarnsWithTheNameOrTheTicker` (theory) | With and without a register name | `{NAME} has no CVM monthly report for 2025.`, `BTCI11 has no …` |
| `GetAsync_EarlierReferenceMonth_Warns` | Reference month 10/2025 | `Using CVM's 10/2025 report: …` |
| `GetAsync_ShortName_Warns` | `IsFundNameFromRegister` false | The short-name warning |
| `GetAsync_OutdatedCopy_WarnsWithItsDate` (theory) | `IsCopyOutdated` false; true | No warning; `Using a CVM copy from dd/MM/yyyy.` (the day boundary is tested in `CvmFundRegisterLookupTests.FindAsync_CopyCheckedBeforeYesterday_IsOutdated`) |
| `GetAsync_FoundWithoutAName_DoesNotWarnAboutTheShortName` | Found, no name at all | No short-name warning |
| `GetAsync_BrokerWithoutLegalName_WarnsAndLeavesTheBrokerOut` | Broker fields empty | Brokers page warning; no broker part |
| `GetAsync_NoFundCnpj_ReturnsTheMessageOnly` | Asset without `Cnpj` | Message, ticker, no text; F03 and F04 not called |
| `GetAsync_InvalidRequest_ThrowsAndFailsTheSpan` (theory) | UK; `2025/26`; `25`; `0001` (before 1900); blank asset; non-FII | `ArgumentException`; `ShouldHaveFailedSpan<ArgumentException>("Investment.BensEDireitosService.Get")` |
| `GetAsync_UnknownAsset_ThrowsKeyNotFound` | No such asset | `KeyNotFoundException`; failed span |

**BensEDireitosAcceptanceTests**

| Test Function | Criterion | Setup → Assertions |
|---|---|---|
| `Workbook_MarksFiiRowsOnly` | `-12` | BR 2025 workbook with an FII, a share, an ETF, a fund; a UK REIT on a UK workbook → `isFii` true only for the FII |
| `Btci11_2025_IsVariationAWithTheBrokerPart` | `-01`, CF `-01`, CF `-02` | Broker fields saved through the Brokers API; December report and register served → variation A ending with `XP INVESTIMENTOS CCTVM S/A 02.332.886/0001-04. CUSTO MEDIO: R$ 10,26 TOTAL DE COTAS: 365` |
| `Bcia11_2025_HasTheAdministratorCnpj` | `-02` | An asset `BCIA11-1` (the seeded data already has a `BCIA11`) with a report row naming a Bradesco administrator and CNPJ → name followed by a masked CNPJ |
| `FundWithoutAdministrator_IsVariationCWithTheFundCnpj` | `-03` | Row with an empty administrator → variation C, fund CNPJ after the name |
| `NoReportCopy_IsVariationCWithoutAName` | `-04` | CVM down, no cache → `BTCI11, 09.552.812/0001-14, …`; unavailable warning |
| `BrokerWithoutLegalName_HasNoBrokerPart` | `-05` | Broker fields empty → no broker part; Brokers page warning |
| `Text_HasNoLowercaseOrAccents` | `-06` | Register name with accents → no `[a-z]`, no character outside ASCII |
| `FiiWithoutCnpj_ReturnsTheMessage` | `-07` | FII without a fund CNPJ → 200, message, no text |
| `NonFiiOrUkYear_IsABadRequest` | `-08` | A share → 400; `jurisdiction=UK` → 400 |
| `NoRegisterCopy_UsesTheShortNameAndWarns` | `-09` | Register not served → monthly report name; short-name warning |
| `Hglg11Dash2_UsesTheBaseTicker` | `-10` | HGLG11-2 with the HGLG11 CNPJ → ticker `HGLG11` |
| `CopyDate_WarnsOnlyWhenCheckedBeforeYesterday` | `-11` | CVM down, clock advanced 1 day → no warning; 2 days → copy-date warning |
| (traits on `-01` and `-04`) | CF `-02` | `-01` asserts the register name, administrator name and CNPJ uppercased without accents; `-04` asserts the `NoCopy` warning |
| `F04Values_AreReturned` | CF `-03` | Quantity, average, both situation values and `combinedAssets` equal `IFundPositionService.GetPosition` resolved from the host |

`-NN` abbreviates `P73-F05-discriminacao-text-generator-NN` and `CF -NN` abbreviates `P73-CF-cross-feature-NN`; every
tag uses the full ID. In PR 1 the acceptance class holds `-12` only; PR 2 adds the rest.

**Definition of Done checks (each PR):**
- `dotnet build` and `dotnet test` (non-Live) with coverage.
- OpenAPI snapshot regenerated; `npm run generate-api-types`; `npm run build`.
- No UI change and no browser check (F06 adds the UI).

The PRD's F05 boxes and cross-feature `-01` to `-03` are ticked in PR 2, in their own commit.
