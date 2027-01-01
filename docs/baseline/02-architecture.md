# Architecture

## Layers and dependencies

Each bounded context is split into Domain → Application → Infrastructure, and dependencies point inward. `Financial.Architecture.Tests` enforces it. Direct project references:

| Project | References |
|---|---|
| `Financial.Shared.Abstractions` | none |
| `Financial.{Investment,CashFlow}.Domain` | `Shared.Abstractions` |
| `Financial.{Investment,CashFlow}.Application` | own Domain, `Shared.Abstractions` |
| `Financial.Investment.Infrastructure` | own Application and Domain, `src/Integrations/WebPageParser` |
| `Financial.CashFlow.Infrastructure` | own Application and Domain, `src/Integrations/GoogleCalendar` |
| `Financial.Shared.Infrastructure` | `Shared.Abstractions`, `src/Integrations/Frankfurter` |
| `src/Integrations/WebPageParser` | none |
| `src/Integrations/Frankfurter`, `GoogleCore`, `Observability` | `Shared.Abstractions` |
| `src/Integrations/GoogleDrive`, `GoogleCalendar` | `Shared.Abstractions`, `GoogleCore` |
| `src/Integrations/GoogleSheets` | `GoogleCore` |
| `src/Integrations/GoogleSignIn` | No project |
| `Financial.Api` | both contexts' Application and Infrastructure, `Investment.Domain`, `Shared.Infrastructure`, `GoogleDrive`, `GoogleCalendar`, `GoogleSignIn`, `Observability` |
| `Financial.Web` | none: a separate npm project that uses only the HTTP API |

Context Infrastructure and the integrations reach shared code only through `Financial.Shared.Abstractions`. Projects under `src/Tools/` are separate programs, not part of the running app.

## Folders in each layer

| Layer | Folders |
|---|---|
| Domain | `Entities`, `Rules`, `ValueObjects`; also `Enums` (CashFlow), `Exceptions` (Investment) |
| Application | `Interfaces`, `Services`, `DTOs`, `Validation`, `Exceptions`, `Configuration`, `DependencyInjection`; also `Models` (CashFlow), `Enums` (Investment) |
| Infrastructure | `Persistence`, `Repositories`, `Services` (external adapters), `Configuration`, `DependencyInjection` |
| `Shared.Abstractions` | Contracts and small types: storage, currencies and exchange rates, money rounding, tracing, retry, sync status, time |
| `Shared.Infrastructure` | Their implementations: `Persistence`, `Repositories`, `Resilience`, `Hosting`, `Configuration`, `DependencyInjection` |

Each context has one repository (`InvestmentJsonRepository`, `CashFlowJsonRepository`) that keeps the whole document in memory. See [07-data-persistence.md](07-data-persistence.md).

## Dependency injection

`src/Financial.Api/Program.cs` is the only composition root of the app. Each layer registers itself with one extension method, called in this order:

```
AddObservability()                   // or a no-op tracer when off
AddFinancialApplication()            // Investment
AddGoogleDriveFileClient()
AddGoogleCalendarOAuthClient()
AddGoogleProofChecker()
AddFinancialInfrastructure()         // Investment
AddFinancialCashFlowApplication()
AddFinancialCashFlowInfrastructure()
AddFinancialFxRateInfrastructure()   // Shared.Infrastructure
```

`Program.cs` also registers what no context may reference: the storage factory, the `InvestmentIncomeReader` and `BrokerHoldingsReader` adapters, one shutdown flush per data file and the unsaved-changes metric. It binds `WatchlistOptions` and `DividendOptions`, and sets up the access check (`AccessOptions`, `AccessFileReader`); each layer loads its other options itself. Services and repositories are singletons, because the data lives in memory for the whole process.

## Errors

`DomainExceptionMappingMiddleware` turns the exceptions of both contexts into ProblemDetails, so controllers need no try/catch for these:

| Exception | Status |
|---|---|
| CashFlow: `OverdraftConfirmationRequiredException`, `ReserveMovementLinkedToIncomeException`, `StatementPaymentConflictException`, `LinkedOperationConflictException`, `EntityInUseException`, `DuplicateNameException` | 409 |
| Investment: `InvestmentRuleViolationException` and its subclass `InvestmentDuplicateNameException` | 409 |
| Investment: `UnsupportedAssetClassException` | 422 |
| `KeyNotFoundException`; Investment: `DividendNotFoundException` | 404 |
| `ArgumentException` | 400 |
| Investment: `PriceSourceUnavailableException` | 503 |
| `TransientStorageException` | 503, with `Retry-After` |

Overdraft, duplicate-name and price-source problems also carry a `code` for the web app. The log line names only the exception type, because messages can hold amounts and names. Any other exception goes to `UseExceptionHandler()`, or to the developer exception page in Development.

## Logging, tracing and time

- **Logging** — Serilog, set up only in `Financial.Api`: one file per day, the last 14 kept, in `LogFiles:Directory`. Application services log their public operations through `ILogger`; `ReportingCurrencySettingService` and `XirrCalculationService` do not. Domain never logs.
- **Tracing** — services open spans through `ITelemetryTracer`; `src/Integrations/Observability` exports them when turned on. Settings are in the [README](../../README.md#observability), the stack in [infra/observability/README.md](../../infra/observability/README.md).
- **Time** — read only through an injected `TimeProvider`.

## Configuration

`appsettings.json` → `appsettings.{Environment}.json` → environment variables (`Investment__DataJsonFile`). Each data file has its own section, `Investment`, `CashFlow` or `FxRates`, never the config root, and its own default file name, so two documents cannot share a file by accident. The settings are listed in the [README](../../README.md#settings).

## Accepted trade-offs

- Application DTOs are the wire format; there is no separate contract layer ([06-api.md](06-api.md)).
- Every save rewrites the whole document.
- One process is assumed to write each data file. Two processes do not coordinate: the last write wins.
- Commands and queries are not split ([ADR-001](../technical/adr/ADR-001-cqrs-not-adopted.md)).
