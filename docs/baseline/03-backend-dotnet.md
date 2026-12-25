# Backend (.NET) — Domain / Application / Infrastructure

See legend in [README.md](README.md). See [02-architecture.md](02-architecture.md) for layering rules and the dependency map.

## Folder shape

**CONFIRMED** — the two contexts follow the same shape, with small differences:

- **Domain**: `Entities`, `Rules`, `ValueObjects`; CashFlow also has `Enums`, Investment also has `Exceptions`. No framework code, no persistence.
- **Application**: `Interfaces`, `Services` (use-case orchestration), `DTOs`, `Validation`, `Exceptions`, `Configuration` (options classes), `DependencyInjection`; CashFlow also has `Models`, Investment also has `Enums`.
- **Infrastructure**: `Persistence` (serializers, converters, loaders), `Repositories` (repository and its factory), `Services` (external adapters), `Configuration`, `DependencyInjection`.
- **`Financial.Shared.Abstractions`**: contracts and small shared types — configuration keys, currencies and exchange rates, money rounding, tracing, storage interfaces, retry, sync status, time.
- **`Financial.Shared.Infrastructure`**: their implementations — `Persistence` (local, remote and debounced JSON storage, FX rate store), `Repositories`, `Resilience` (`TransientRetryPolicy`), `Hosting` (`ShutdownFlushHostedService`), `Configuration`, `DependencyInjection`.

Each context has one JSON repository (`InvestmentJsonRepository`, `CashFlowJsonRepository`) holding the whole deserialized document in memory. Reads are in-memory queries; every change goes through `ApplyAndSaveAsync`, which rewrites the whole document (see [07-data-persistence.md](07-data-persistence.md)).

## Dependency injection

**CONFIRMED** — each layer exposes one extension method. `Financial.Api/Program.cs` calls them in this order:

```
AddObservability()                   // Integrations/Observability, or a no-op tracer when off
AddFinancialApplication()            // Investment.Application
AddGoogleDriveFileClient()           // Integrations/GoogleDrive
AddGoogleCalendarOAuthClient()       // Integrations/GoogleCalendar
AddFinancialInfrastructure()         // Investment.Infrastructure
AddFinancialCashFlowApplication()    // CashFlow.Application
AddFinancialCashFlowInfrastructure() // CashFlow.Infrastructure
AddFinancialFxRateInfrastructure()   // Shared.Infrastructure
```

It also registers the storage factory, the `InvestmentIncomeReader` adapter, one shutdown flush per data document and the unsaved-changes metric. Services and repositories are singletons, because the data lives in memory for the whole process.

`WatchlistOptions` and `DividendOptions` are bound in `Program.cs`; the other options are loaded by the layer that uses them.

## Logging

**CONFIRMED — Serilog at the host level only**, in `Financial.Api` (daily files `app-<date>.log`, the last 14 kept, in the folder set by `LogFiles:Directory`, default `logs`). With `Observability:ExportLogs` on, the lines also go to the OpenTelemetry Collector with the trace ID of their request; see `README.md` §Observability and `observability/README.md`.

**CONFIRMED — Application services log their public operations** through `ILogger`, beside the span they open (`docs/rules/implementation.md` §Public service methods must make failure observable). Two do not: `ReportingCurrencySettingService` and `XirrCalculationService`. The Domain projects never log.

## Error handling

**CONFIRMED — one custom middleware for both contexts.** `Financial.Api/Middleware/DomainExceptionMappingMiddleware.cs` turns exceptions into ProblemDetails responses, so controllers do not need their own try/catch for these cases:

| Exception | HTTP status |
|---|---|
| CashFlow: `OverdraftConfirmationRequiredException`, `ReserveMovementLinkedToIncomeException`, `StatementPaymentConflictException`, `LinkedOperationConflictException`, `EntityInUseException`, `DuplicateNameException` | 409 |
| Investment: `InvestmentRuleViolationException` (and `InvestmentDuplicateNameException`, which derives from it) | 409 |
| Investment: `UnsupportedAssetClassException` | 422 |
| `KeyNotFoundException`; Investment: `DividendNotFoundException` | 404 |
| `ArgumentException` | 400 |
| Investment: `PriceSourceUnavailableException` | 503 |
| `TransientStorageException` | 503, with `Retry-After` |

Overdraft, duplicate-name and price-source problems also carry a `code` the web app can recognise. The log line names only the exception type, never its message, because messages can hold amounts and names.

Any other exception goes to the built-in `UseExceptionHandler()` (the developer exception page in Development).

## Configuration and environment handling

**CONFIRMED** — standard ASP.NET Core layering: `appsettings.json` → `appsettings.{Environment}.json` → environment variables (double-underscore syntax, e.g. `Investment__DataJsonFile`).

Storage settings live under one section per data document — `Investment:*`, `CashFlow:*` and `FxRates:*` — never at the config root (**CONFIRMED**, `README.md`). Each has its own default file name, so leaving them unset cannot make two documents share a file.

Key settings (details in `README.md`):

- `<Section>:DataJsonFile` — path to the JSON document.
- `<Section>:Repository:Provider` — `LocalJson` (default) or `GoogleDriveJson`, selected per section.
- `<Section>:GoogleDrive:*` — credentials path and file path, used only with `GoogleDriveJson`.
- `Investment:PriceQuotes:*` — quote cache, provider cooldown and the CVM file cache.
- `CashFlow:GoogleCalendar:*` — optional calendar connection.
- `Observability:*`, `LogFiles:Directory` — telemetry export and log folder.
- `Cors:AllowedOrigins` — present only in `appsettings.Development.json` (Vite dev server origins). Without it every cross-origin browser request is refused.
- `Watchlist:Items`, `Dividends:DefaultExchange` — dividend check settings.
