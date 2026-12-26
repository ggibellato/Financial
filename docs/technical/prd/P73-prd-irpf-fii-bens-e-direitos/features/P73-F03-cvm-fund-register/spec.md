# Spec: CVM Fund Register

**Complexity:** medium

## 1. Technical Overview

**What:** A lookup that, for a fund CNPJ and a tax year, returns the fund's name, its administrator's name and CNPJ
as of December of that year, and the status of the CVM copy it used. It reads two CVM open-data files: the FII monthly
report of the year (`inf_mensal_fii_<year>.zip`) and the fund register (`registro_fundo_classe.zip`). Both are kept in
the existing CVM file cache of the daily quota source (P69-F07), which this feature generalises to any CVM file and
gives a readability check before a download replaces the cached copy.

**Why:** F05 builds the IRPF Discriminação text from these values, and the user files in March or April, so the
values must describe the fund on 31/12 of the tax year. The monthly report holds the administrator per month; its name
fields are abbreviated, so the fund's full legal name comes from the register.

**Scope:**
- Included: everything in §4, in two PRs. Stage 1: the generalised cache and the two CVM file readers (Integrations).
  Stage 2: the Application lookup interface, its Infrastructure adapter and its registration.
- Excluded: the text and its warnings (F05), the dialog (F06), any endpoint (F05 adds one), the fund name as of 31/12
  (PRD §7: the register holds only the current name), tidying old yearly files out of the cache.

**PRD traceability:** Provides → §5; Capabilities → §3 and §4; Error Handling → §3 and §5 "Outcomes"; Section 9
`P73-F03-cvm-fund-register-01` to `-08` → §7. `P73-CF-cross-feature-02` is F05's to test, once the text exists.

**Decisions taken with the user (2026-12-07):** the fund name comes from the register (class record, else fund record)
and the monthly report's name is only the fallback; the administrator comes from the December report of the tax year,
else the latest month of that year; both files reuse the CVM cache (checked at most every 12 hours, If-Modified-Since)
with a readability check before replace; the interface lives in Application, the readers in
`Integrations/WebPageParser`, the adapter in Infrastructure; F03 ships on its own before F05, in two stages; the cache
is generalised and renamed `CvmFileStore` rather than copied.

## 2. Architecture Impact

Inside the Investment bounded context plus its vendor integration. No new project, endpoint, configuration key or
package. Dependency direction is unchanged: Integrations knows nothing of the Investment types; the Infrastructure
adapter maps the readers' records onto the Application DTO.

```mermaid
graph TD
    S1["Stage 1: Integrations/WebPageParser CvmFileStore (generalised cache + readability check), CvmFiiMonthlyReport, CvmFundRegister"] --> S2["Stage 2: Application IFundRegisterLookup + DTO, Infrastructure CvmFundRegisterLookup, DI"]
    S2 --> F05["F05 text builder (later)"]
```

**Interim behaviour:** after stage 1 the daily quota source runs on the renamed, generalised cache with unchanged
behaviour (it passes a readability check that accepts any file), and the two readers are used only by their tests.
After stage 2 the lookup is resolvable from the container and used only by its tests until F05.

## 3. Technical Decisions

| Decision | Choice | Alternative | Why |
|---|---|---|---|
| One cache for every CVM file | `CvmMonthFileStore` becomes `CvmFileStore`; `GetAsync(CvmRemoteFile)` takes the file's address, its cache file name and a readability check. `CvmDailyReport.MonthFile(year, month)` returns the descriptor of a daily file; the tidy of months outside the kept window still applies only to `inf_diario_fi_*.zip` | A second store for the new files | User decision: one cache, one set of tests; the download, If-Modified-Since, staging, retry memory and single-flight logic stay in one place |
| Readability check | After the staged `.download` file is complete and before it replaces the cached copy, the store calls the descriptor's check on it. A file that fails is deleted, the previous copy stays, the failure is remembered for the retry delay with its kind (a later call with no copy rethrows `FormatNotRecognised`, not `Unavailable`), and a warning is logged (`{Operation} discarded {CvmFile}: format not recognised`, operation `DownloadCvmFile`; `CvmFile` joins the `LogRedactionTests` allow-list) | Check only when reading | PRD Error Handling and criterion `-05`; checking at read time would already have overwritten the good copy |
| Daily files keep their behaviour | Their descriptor's check accepts any file | Apply the new check to daily files too | Not asked for; the quota fetcher already handles an unreadable month file when reading it |
| Copy date | `CvmCachedFile.CheckedAt`: when the copy was last downloaded or confirmed current by CVM (the cached file's last-write time, which a 304 answer already moves forward). `Version` keeps its meaning (changes only when new content arrives), so parsed results stay memoised across 304s | Use `Version` as the copy date | A copy CVM has just confirmed is current is as good as a new download; `Version` does not move on a 304 |
| Stale copy | Unchanged store behaviour: a copy older than 12 hours is returned at once and a background download refreshes it, so the first lookup after 12 hours reports the older copy date | Wait for the download | Keeps the dialog fast; the next lookup sees the new copy |
| Old yearly files | Never removed: about 1 MB per looked-up year plus the 7 MB register | Prune like the daily months | A handful of files; past tax years are looked up again when a declaration is rectified |
| Monthly report reader | `CvmFiiMonthlyReport.ReadFund(zipPath, cnpjDigits, year)` reads the zip's `inf_mensal_fii_geral_<year>.csv` (`;`, Latin-1), keeps the rows whose `CNPJ_Fundo_Classe` digits match and whose `Data_Referencia` is in the year, keeps the highest `Versao` per month, and returns the latest month's row (December when present) or null. Rows with an unparsable date or version are skipped | Return every month | F03 needs one month; the selection is a parsing rule best tested next to the parser |
| Register reader | `CvmFundRegister.ReadName(zipPath, cnpjDigits)` returns `Denominacao_Social` of the `registro_classe.csv` row whose `CNPJ_Classe` matches, else of the `registro_fundo.csv` row whose `CNPJ_Fundo` matches, else null. When several rows share the CNPJ (8,180 CNPJs repeat in `registro_fundo.csv`), the last row whose `Situacao` is not `Cancelado` wins, else the last row | First match | A cancelled earlier registration of the same CNPJ carries an old name |
| Readability rules | Monthly: the zip opens, has one `inf_mensal_fii_geral_*.csv`, and its header has `CNPJ_Fundo_Classe`, `Data_Referencia`, `Versao`, `Nome_Fundo_Classe`, `Nome_Administrador`, `CNPJ_Administrador`. Register: the zip opens and has `registro_classe.csv` (`CNPJ_Classe`, `Denominacao_Social`, `Situacao`) and `registro_fundo.csv` (`CNPJ_Fundo`, `Denominacao_Social`, `Situacao`). Each reader exposes `IsReadable(path)` | Check only that the zip opens | PRD: "replaced only after a complete download that opens and has every required column" |
| Reading cost | Each reader scans its CSV for one CNPJ, skipping non-matching lines on the CNPJ cell without splitting them (the daily reader's `CellAt`/`HasDigits`, moved into `DelimitedText`). The adapter memoises results per file name, version and CNPJ, dropping older versions | Index the whole register once | Same pattern as `CvmQuotaPriceFetcher`; one dialog asks for one fund; the register is about 44 MB uncompressed |
| Addresses | `https://dados.cvm.gov.br/dados/FII/DOC/INF_MENSAL/DADOS/inf_mensal_fii_<year>.zip` and `https://dados.cvm.gov.br/dados/FI/CAD/DADOS/registro_fundo_classe.zip`, constants in each reader | Configuration keys | Fixed public addresses, like the daily `BaseAddress` |
| HTTP client and settings | The existing named client (`CvmFileStore.HttpClientName`, same value `CvmDailyReport`, 60-second timeout) and the existing `Investment:PriceQuotes:Cvm:*` settings | New client and keys | Same host and rules; the PRD's 60-second timeout is the configured default |
| Lookup interface | `IFundRegisterLookup.FindAsync(string fundCnpj, int taxYear)` in `Financial.Investment.Application/Interfaces`, returning `FundRegisterEntryDTO` | Synchronous, as the price fetchers | F05's builder will be an async Application service behind an async endpoint |
| Statuses | `FundRegisterStatus`: `Found` (the year's report lists the fund), `NotListed` (a copy exists but has no row for the fund in that year), `NoCopy` (no readable copy of the year's report: never downloaded and CVM unreachable, not published (404), or the cached copy unreadable) | A nullable result | F05 picks its variation and warnings from the status |
| Fund name per status | `Found`: the register's name, else the monthly report's. `NotListed`: the register's name, else null. `NoCopy`: null, whatever the register holds | Use the register's name with no monthly copy too | F05 criterion `-04`: with no report copy the text uses the asset name and warns that the fund name and administrator are missing |
| Administrator CNPJ check | The adapter checks the reported digits with `CnpjRules.IsValid` (made public in stage 2); a failing or blank CNPJ makes both administrator fields null | Check in Integrations | Integrations holds no Investment rules; PRD: "treated as no administrator" |
| Both files at once | The adapter starts both cache reads together and awaits both | One after the other | First use downloads up to 8 MB; neither depends on the other |
| Unreadable cached copy | A reader's `FormatNotRecognised` (or an `IOException`) on a cached file counts as no copy of that file, logged once per file version at error level (as the quota fetcher does); a file the cache cannot supply (`CvmReportException`) is logged as a warning (`{Operation} has no copy of {CvmFile} after {ErrorType}`, operation `ReadCvmFundFile`) | Throw | The lookup never fails F05; the status says what is missing |
| Input | `fundCnpj` goes through `CnpjRules.Normalize`: 14 digits after removing the mask with valid check digits, else `ArgumentException` | Accept anything | F05 passes the stored, already-valid asset CNPJ; a wrong call is a bug |

## 4. Component Overview

**Stage 1 — CVM files and cache** (branch `feat/p73-f03-cvm-files`)

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Integrations/WebPageParser/CvmFileStore.cs` | Renamed from `CvmMonthFileStore.cs`, modified | CVM file cache | `GetAsync(CvmRemoteFile)`; records `CvmRemoteFile(Uri Source, Func<string, bool> IsReadable)` (its `FileName` is the last segment of `Source`) and `CvmCachedFile(FileName, LocalPath, Version, CheckedAt)` (renamed from `CvmMonthFile`); settings record renamed `CvmFileStoreSettings`; readability check before the staged file replaces the cached one; daily-month tidy unchanged |
| `Integrations/WebPageParser/CvmDailyReport.cs` | Modified | Daily report reader | `MonthFile(year, month)` returns the daily descriptor (check accepts any file); uses the shared helpers in `DelimitedText` |
| `Integrations/WebPageParser/DelimitedText.cs` | Modified | Shared CSV helpers | `CellHasDigits(line, index, separator, digits)` (the daily reader's `CellAt`/`HasDigits`), `FindColumns(header, columns)` (one column resolution for each reader's readability check and parse), `OpenLatin1(entry)`, `RequireCnpjDigits(cnpj)` |
| `Integrations/WebPageParser/CvmFiiMonthlyReport.cs` | New | FII monthly report reader | `FileFor(year)` descriptor; `IsReadable(path)`; `ReadFund(zipPath, cnpjDigits, year)` returning `CvmFiiMonthlyEntry(DateOnly ReferenceMonth, string? FundName, string? AdministratorName, string? AdministratorCnpjDigits)` (blank values null) or null; rejects a CNPJ that is not 14 digits |
| `Integrations/WebPageParser/CvmFundRegister.cs` | New | Fund register reader | `RemoteFile` descriptor; `IsReadable(path)`; `ReadName(zipPath, cnpjDigits)` returning the legal name or null; rejects a CNPJ that is not 14 digits |
| `Financial.Investment.Infrastructure/Services/CvmQuotaPriceFetcher.cs` | Modified | Daily quota source | Uses `CvmFileStore` and `CvmDailyReport.MonthFile`; behaviour unchanged |
| `Financial.Investment.Infrastructure/Configuration/PriceQuoteOptions.cs` | Modified | CVM settings | `CvmStoreSettings()` returns `CvmFileStoreSettings` |
| `Financial.Investment.Infrastructure/DependencyInjection/InvestmentInfrastructureServiceCollectionExtensions.cs` | Modified | Registration | Registers `CvmFileStore` under the same named client |

Tests: `CvmFileStoreTests` (renamed from `CvmMonthFileStoreTests`, plus the readability cases), new
`CvmFiiMonthlyReportTests`, `CvmFundRegisterTests` and `CvmFiiFilesVerificationTests` (Live) in
`Tests/Financial.WebPageParser.Tests`; new zip builders `CvmFiiMonthlyReportZip` and `CvmFundRegisterZip` in
`Tests/Financial.TestUtilities`; `CvmQuotaPriceFetcherTests`, `CvmDailyReportVerificationTests` and `ApiTestFactory` follow the rename;
`LogRedactionTests` allows `CvmFile`; three real-data samples in `Tests/Financial.WebPageParser.Tests/TestData`
(`inf_mensal_fii_geral_sample.csv`, `registro_classe_sample.csv`, `registro_fundo_sample.csv`) pin the layouts. Eight code
files, eleven test files and three samples.

**Stage 2 — Lookup** (branch `feat/p73-f03-fund-register-lookup`)

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.Investment.Domain/Rules/CnpjRules.cs` | Modified | CNPJ rules | `IsValid(digits)` becomes public |
| `Financial.Investment.Application/Interfaces/IFundRegisterLookup.cs` | New | Port | `Task<FundRegisterEntryDTO> FindAsync(string fundCnpj, int taxYear)` |
| `Financial.Investment.Application/DTOs/FundRegisterEntryDTO.cs` | New | Lookup result | See §5; a sealed record with a static `NoCopy` value |
| `Financial.Investment.Application/Enums/FundRegisterStatus.cs` | New | Lookup status | `Found`, `NotListed`, `NoCopy` |
| `Financial.Investment.Infrastructure/Services/CvmFundRegisterLookup.cs` | New | Adapter | Reads both files through `CvmFileStore`, applies §3's rules, memoises per file version and CNPJ, converts `CheckedAt` to a local date through `TimeProvider` |
| `Financial.Investment.Infrastructure/DependencyInjection/InvestmentInfrastructureServiceCollectionExtensions.cs` | Modified | Registration | `IFundRegisterLookup` → `CvmFundRegisterLookup`, singleton |
| `Integrations/WebPageParser/CvmReportException.cs` | Modified | CVM failure | Deferred from stage 1: neutral messages ("CVM file format not recognised.", "The CVM file could not be downloaded.") and `MonthFile` renamed `FileName` |

Tests: new `Tests/Financial.Investment.Infrastructure.Tests/Services/CvmFundRegisterLookupTests.cs` and
`Tests/Financial.Api.Tests/Acceptance/CvmFundRegisterAcceptanceTests.cs`; `CnpjRulesTests` for `IsValid`;
`InvestmentInfrastructureServiceCollectionExtensionsTests` for the registration; `CvmDailyReportTests` for the exception rename. Seven code files,
five test files. Follow-up done after F04: the parsed-file memo and log-once set are shared by `CvmQuotaPriceFetcher` and
`CvmFundRegisterLookup` through `CvmParsedFiles<T>`; a shared `CvmFileStore` test factory was dropped, since
`Financial.TestUtilities` would need a WebPageParser reference to save five constructor calls.

## 5. API Contracts

No endpoint and no change to the OpenAPI snapshot: the DTO is internal to the Investment context until F05 exposes
its own response.

**`FundRegisterEntryDTO`**

| Property | Type | Rule |
|---|---|---|
| `Status` | `FundRegisterStatus` | `Found`, `NotListed` or `NoCopy` |
| `ReferenceMonth` | `DateOnly?` | First day of the month used; set only when `Found` |
| `CopyDate` | `DateOnly?` | Local date of the monthly report copy's `CheckedAt`; null when `NoCopy` |
| `FundName` | `string?` | As CVM writes it (case and accents kept; F05 formats) |
| `IsFundNameFromRegister` | `bool` | True when `FundName` came from the register |
| `AdministratorName` | `string?` | Set only when `Found` and the reported CNPJ passes the check digits |
| `AdministratorCnpj` | `string?` | 14 digits; same condition |

**Example** (BTCI11, tax year 2025, both copies cached):

```json
{
  "status": "Found",
  "referenceMonth": "2025-12-01",
  "copyDate": "2026-03-14",
  "fundName": "BTG PACTUAL CRÉDITO IMOBILIÁRIO - FUNDO DE CRI - FI IMOBILIÁRIO RESPONSABILIDADE LIMITADA",
  "isFundNameFromRegister": true,
  "administratorName": "BTG PACTUAL SERVICOS FINANCEIROS S.A. DISTRIBUIDOR",
  "administratorCnpj": "59281253000123"
}
```

**Outcomes**

| Case | Status | Names |
|---|---|---|
| December row in the year's report | `Found`, December | Register name, else monthly name; administrator if its CNPJ is valid |
| Latest row is an earlier month (criterion `-06`) | `Found`, that month | Same |
| Report copy has no row for the fund in that year | `NotListed` | Register name or null; no administrator |
| No readable copy of the year's report (CVM down and nothing cached, 404, unreadable copy) | `NoCopy` | All null |
| Register not listed, not cached and unreachable, or unreadable | Unchanged | Monthly name, `IsFundNameFromRegister` false |
| Download fails with a cached copy | Unchanged | From the cached copy; `CopyDate` is its date |

## 6. Data Model

No change to `data-investment.json`. New files in the CVM cache folder (`Investment:PriceQuotes:Cvm:CacheDirectory`,
default `data/cvm-cache`): `inf_mensal_fii_<year>.zip` per year looked up, and `registro_fundo_classe.zip`, each
replaced in place through its `.download` staging file. Nothing removes them.

## 7. Testing Strategy

| Test File | Type | Stage | Target |
|---|---|---|---|
| `Tests/Financial.WebPageParser.Tests/CvmFileStoreTests.cs` | Integration (temp folder) | 1 | Existing cache cases on the renamed class; readability check; descriptor address |
| `Tests/Financial.WebPageParser.Tests/CvmFiiMonthlyReportTests.cs` | Unit | 1 | Month selection, versions, readability |
| `Tests/Financial.WebPageParser.Tests/CvmFundRegisterTests.cs` | Unit | 1 | Class over fund record, duplicates, readability |
| `Tests/Financial.WebPageParser.Tests/CvmFiiFilesVerificationTests.cs` | Live | 1 | The real files still have the columns; BTCI11 2025 (criterion `-01`) |
| `Tests/Financial.Investment.Infrastructure.Tests/Services/CvmFundRegisterLookupTests.cs` | Integration (temp folder, `FakeCvmServer`) | 2 | Statuses, name fallbacks, administrator check, memoisation |
| `Tests/Financial.Api.Tests/Acceptance/CvmFundRegisterAcceptanceTests.cs` | Integration (AC, host container) | 2 | Criteria `-01` to `-08` with `IFundRegisterLookup` resolved from the host |
| `Tests/Financial.Investment.Domain.Tests/Rules/CnpjRulesTests.cs` | Unit | 2 | `IsValid` |
| `Tests/Financial.Investment.Infrastructure.Tests/DependencyInjection/InvestmentInfrastructureServiceCollectionExtensionsTests.cs` | Integration (container) | 2 | Registration |

| Test Function | Stage | Description | Assertions |
|---|---|---|---|
| `CvmFileStoreTests.GetAsync_DownloadFailsTheReadabilityCheck_KeepsThePreviousCopyAndLogs` `[Trait AC -05]` | 1 | Cached copy older than 12 h; CVM serves a file the check rejects | Cached bytes unchanged; no `.download` left; warning logged with the file name; next call within the retry delay makes no request |
| `CvmFileStoreTests.GetAsync_NoCopyAndTheDownloadFailsTheCheck_ThrowsFormatNotRecognised` | 1 | Nothing cached | `CvmReportException` `FormatNotRecognised`; nothing cached |
| `CvmFileStoreTests.GetAsync_NotModified_MovesCheckedAtAndKeepsTheVersion` | 1 | 304 answer | `CheckedAt` = now; `Version` unchanged |
| `CvmFileStoreTests.GetAsync_AnyDescriptor_RequestsItsAddressAndCachesUnderItsFileName` | 1 | A register descriptor | Request URI is the descriptor's; cached under its file name (each reader's address is pinned in its own tests) |
| `CvmFileStoreTests.TidyAfterADownload_LeavesYearlyAndRegisterFilesAlone` | 1 | Old daily months plus `inf_mensal_fii_2024.zip` and the register | Only daily months outside the window removed |
| `CvmFiiMonthlyReportTests.ReadFund_DecemberPresent_ReturnsDecember` | 1 | Jan–Dec rows | December values |
| `CvmFiiMonthlyReportTests.ReadFund_LatestIsOctober_ReturnsOctober` | 1 | Jan–Oct rows | `ReferenceMonth` 2025-10-01 |
| `CvmFiiMonthlyReportTests.ReadFund_Resubmission_UsesTheHighestVersion` | 1 | December v1 and v2 | v2 administrator |
| `CvmFiiMonthlyReportTests.ReadFund_MasksAndBlanks` | 1 | Masked fund CNPJ, digits-only administrator, blank administrator | Match on digits; administrator CNPJ null when blank |
| `CvmFiiMonthlyReportTests.ReadFund_FundAbsent_ReturnsNull` | 1 | Other funds only | Null |
| `CvmFiiMonthlyReportTests.IsReadable` (theory: good, missing `CNPJ_Administrador`, no geral CSV, truncated zip) | 1 | Each file | True only for the good one |
| `CvmFundRegisterTests.ReadName_ClassRecordPresent_ReturnsItsName` | 1 | Class and fund rows differ | Class name |
| `CvmFundRegisterTests.ReadName_OnlyAFundRecord_ReturnsItsName` | 1 | Fund row only | Fund name |
| `CvmFundRegisterTests.ReadName_CancelledAndActiveRows_ReturnsTheActiveOne` | 1 | Same CNPJ twice | Not-cancelled name |
| `CvmFundRegisterTests.ReadName_NotListed_ReturnsNull` | 1 | — | Null |
| `CvmFundRegisterTests.IsReadable` (theory: good, missing `registro_fundo.csv`, missing `Denominacao_Social`) | 1 | Each file | True only for the good one |
| `CvmFiiFilesVerificationTests.Btci11_2025_HasTheRegisterNameAndADecemberAdministrator` `[Category Live]` `[Trait AC -01]` | 1 | Real CVM files | Both readable; register name as in criterion `-01`; December 2025 row with an administrator CNPJ that passes the check digits |
| `CvmFundRegisterLookupTests.FindAsync_AdministratorCnpjMissingOrFailingTheCheckDigits_ReturnsNoAdministrator` | 2 | Check digits fail | Both administrator fields null; status `Found` |
| `CvmFundRegisterLookupTests.FindAsync_ReportDoesNotListTheFund_ReturnsNotListedWithTheRegisterName` | 2 | Register lists, report does not | `NotListed`; register name |
| `CvmFundRegisterLookupTests.FindAsync_ReportNotPublished_ReturnsNoCopyEvenWithTheRegister` | 2 | Register cached, report 404 | `NoCopy`; all names null |
| `CvmFundRegisterLookupTests.FindAsync_UnreadableCachedReport_ReturnsNoCopyAndLogsOnce` | 2 | Corrupt cached file, two calls | `NoCopy`; one error log |
| `InvestmentInfrastructureServiceCollectionExtensionsTests.AddInvestmentInfrastructure_ResolvesTheFundRegisterLookup` | 2 | Real container | `IFundRegisterLookup` resolves to `CvmFundRegisterLookup`, one instance |
| `CvmFundRegisterLookupTests.FindAsync_InvalidFundCnpj_Throws` (theory) and the masked input of `FindAsync_ReportAndRegisterListTheFund_ReturnsBothAndTheLocalCopyDate` | 2 | 13 digits, bad check digit, blank; masked | Invalid throws `ArgumentException` with no request; masked works; copy date is the local (London) date |
| `CvmFundRegisterLookupTests.FindAsync_CvmUnreachableWithNoCopy_ReturnsNoCopyAndLogsEachFile` | 2 | CVM down, nothing cached | `NoCopy`; one warning per file |
| `CvmFundRegisterLookupTests.FindAsync_RegisterUnavailable_ReturnsTheMonthlyName` | 2 | Register 404 | Monthly name, not from the register |
| `CvmFundRegisterAcceptanceTests.FindAsync_Btci11For2025_ReturnsTheRegisterNameAndTheDecemberAdministrator` `[Trait AC -01]` | 2 | Fixture files with BTCI11's real names and administrator CNPJ `59281253000123` | `Found`, 2025-12-01, register name, `IsFundNameFromRegister`, administrator CNPJ valid |
| `CvmFundRegisterAcceptanceTests.TwoLookupsWithin12Hours_DownloadEachFileOnce` `[Trait AC -02]` | 2 | Lookup, advance 11 h, lookup | `FakeCvmServer.Requests` holds each file once |
| `CvmFundRegisterAcceptanceTests.CvmDownWithACachedCopy_SucceedsAndReportsTheCopyDate` `[Trait AC -03]` | 2 | Lookup, server down, advance 13 h, lookup | Same values; `CopyDate` = first lookup's date |
| `CvmFundRegisterAcceptanceTests.CvmDownWithNoCopy_ReturnsNoCopy` `[Trait AC -04]` | 2 | Server down from the start | `NoCopy` |
| `CvmFundRegisterAcceptanceTests.DownloadWithoutCnpjAdministrador_KeepsThePreviousCopy` `[Trait AC -05]` | 2 | Cached copy; advance 13 h; server serves a report without the column; lookup, let the refresh finish, lookup | Second lookup returns the first copy's administrator |
| `CvmFundRegisterAcceptanceTests.LatestReportIsOctober_ReturnsOctober` `[Trait AC -06]` | 2 | 2025 file with Jan–Oct rows | `Found`, 2025-10-01 |
| `CvmFundRegisterAcceptanceTests.AdministratorChangedInJanuary_ReturnsTheDecemberOne` `[Trait AC -07]` | 2 | December 2025 row administrator A; 2026 file January row administrator B | 2025 lookup returns A |
| `CvmFundRegisterAcceptanceTests.RegisterMissingTheFundOrUnavailable_ReturnsTheMonthlyName(registerPublishedWithoutTheFund)` `[Trait AC -08]` | 2 | Register without the fund; register 404 with no copy | Monthly name; `IsFundNameFromRegister` false |
| `CnpjRulesTests.IsValid` (theory) | 2 | Valid, wrong check digit, 13 digits, all equal | True only for the valid one |

`-NN` above abbreviates `P73-F03-cvm-fund-register-NN`; every tag uses the full ID. The acceptance tests swap only the
CVM transport (`ApiTestFactory`'s `cvmHandlerOverride` with `FakeCvmServer`) and the clock; the cache folder is the
factory's temp folder.

**Definition of Done checks:** each stage runs `dotnet build` and `dotnet test` (non-Live) with coverage; stage 1 also
runs the new Live test once by hand (`--filter "Category=Live&FullyQualifiedName~CvmFiiFiles"`) and records the result
in the PR; stage 1 checks the daily quota acceptance tests pass unchanged. No web, contract or data-file change, so no
browser check. The PRD's F03 boxes are ticked in stage 2, in their own commit; `P73-CF-cross-feature-02` stays open for
F05.
