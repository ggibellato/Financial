# Architecture

See legend in [README.md](README.md).

## Layering (Clean Architecture)

**CONFIRMED, enforced by tests.** Each bounded context is split Domain → Application → Infrastructure, with strict inward dependency:

- Domain references only `Financial.Shared.Abstractions`. It uses no web framework, serializer or Infrastructure code.
- Application references its own Domain and `Financial.Shared.Abstractions`.
- Infrastructure references its own Application and Domain, plus the integrations it needs. It reaches shared code only through `Financial.Shared.Abstractions`.

`Financial.Architecture.Tests` enforces these rules, the isolation between the two contexts, and the list of projects `Financial.Api` may reference. See [11-testing.md](11-testing.md) for the full list.

## Project dependency table

**CONFIRMED**, from `.csproj` files (direct project references):

| Project | References |
|---|---|
| `Financial.Shared.Abstractions` | none |
| `Financial.Investment.Domain` / `Financial.CashFlow.Domain` | `Shared.Abstractions` |
| `Financial.Investment.Application` / `Financial.CashFlow.Application` | own `*.Domain`, `Shared.Abstractions` |
| `Financial.Investment.Infrastructure` | own `*.Application` and `*.Domain`, `Integrations/WebPageParser` |
| `Financial.CashFlow.Infrastructure` | own `*.Application` and `*.Domain`, `Integrations/GoogleCalendar` |
| `Financial.Shared.Infrastructure` | `Shared.Abstractions`, `Integrations/Frankfurter` |
| `Integrations/WebPageParser` | none |
| `Integrations/Frankfurter`, `GoogleCore`, `Observability` | `Shared.Abstractions` |
| `Integrations/GoogleDrive`, `GoogleCalendar` | `Shared.Abstractions`, `GoogleCore` |
| `Integrations/GoogleSheets` | `GoogleCore` |
| `Financial.Api` | both contexts' `.Application` + `.Infrastructure`, `Investment.Domain`, `Shared.Infrastructure`, `GoogleDrive`, `GoogleCalendar`, `Observability` |
| `Financial.Web` | none (separate npm project; talks to `Financial.Api` over HTTP only) |

The projects under `Tools/` are separate programs that reference the contexts they work on. They are not part of the running app; see [12-deployment.md](12-deployment.md).

## Composition root

**CONFIRMED** — `Financial.Api/Program.cs` is the only composition root of the running app. Each layer registers itself through an `Add<Context><Layer>()` extension method; the order is in [03-backend-dotnet.md](03-backend-dotnet.md). The API supplies what no context may reference directly: the Google Drive client, the observability implementation, and `InvestmentIncomeReader`, the adapter that lets CashFlow read investment income.

**OBSERVED** — two processes that use the same data file or Drive file do not coordinate: the last write wins. See [07-data-persistence.md](07-data-persistence.md).

## Cross-cutting concerns (summary — see [03-backend-dotnet.md](03-backend-dotnet.md) for detail)

- **Logging** — Serilog configured at the host level in `Financial.Api` (daily rolling file, 14 files kept). The Application services of both contexts log their operations through `ILogger`. The lines can also be sent to an OpenTelemetry Collector; see [03-backend-dotnet.md](03-backend-dotnet.md).
- **Error handling** — one custom middleware (`DomainExceptionMappingMiddleware`) in `Financial.Api` maps the exceptions of both contexts to HTTP statuses.
- **Configuration** — standard ASP.NET Core layering (`appsettings.json` → `appsettings.{Environment}.json` → env vars), with separate `Investment:*`, `CashFlow:*` and `FxRates:*` sections.
- **Tracing** — services record spans through `ITelemetryTracer` in `Financial.Shared.Abstractions`; `Integrations/Observability` exports them when it is turned on.
- **Time** — code reads the time only through an injected `TimeProvider`.
- **Authentication** — none, anywhere (see [01-system-overview.md](01-system-overview.md)).

## Dependency map

```
              Financial.Web (React/TS, separate npm project)
                                │  HTTP only (/api/v1/financial)
                                ▼
┌───────────────────────────────────────────────────────────────────────┐
│ Financial.Api  (ASP.NET Core controllers, composition root)           │
│   - DomainExceptionMappingMiddleware (both contexts)                  │
│   - InvestmentIncomeReader (CashFlow port over Investment credits)    │
│   - No auth.                                                          │
└───────────────────────────────────────────────────────────────────────┘
        │                                                  │
        ▼                                                  ▼
┌─────────────────────────────┐          ┌─────────────────────────────┐
│ Investment.Infrastructure   │          │ CashFlow.Infrastructure     │
│  repository, serializer,    │          │  repository, serializer,    │
│  price services             │          │  calendar adapter           │
│  → WebPageParser            │          │  → GoogleCalendar           │
└──────────────┬──────────────┘          └──────────────┬──────────────┘
               ▼                                        ▼
┌─────────────────────────────┐          ┌─────────────────────────────┐
│ Investment.Application      │          │ CashFlow.Application        │
└──────────────┬──────────────┘          └──────────────┬──────────────┘
               ▼                                        ▼
┌─────────────────────────────┐          ┌─────────────────────────────┐
│ Investment.Domain           │          │ CashFlow.Domain             │
└──────────────┬──────────────┘          └──────────────┬──────────────┘
               └────────────────────┬───────────────────┘
                                    ▼
                     Financial.Shared.Abstractions
      (IJsonStorage, IRemoteFileClient, ISyncStatusProvider, currencies,
       IExchangeRateProvider, ITelemetryTracer, money rounding)

Financial.Api → Financial.Shared.Infrastructure → Integrations/Frankfurter
                (local, remote and debounced JSON storage, FX rate store,
                 retry policy, shutdown flush)
Financial.Api → Integrations/GoogleDrive (IRemoteFileClient)
Financial.Api → Integrations/Observability (ITelemetryTracer)
```

## Known architectural trade-offs (descriptive, not a to-do list)

- No API-owned DTO/contract layer — Application DTOs are the wire format (see [06-api.md](06-api.md)).
- The whole document is rewritten on every save, whatever the size of the change (see [07-data-persistence.md](07-data-persistence.md)).
- A single process is assumed to write each data file.
- `docs/decisions/ADR-001-cqrs-not-adopted.md` records why commands and queries are not split.
