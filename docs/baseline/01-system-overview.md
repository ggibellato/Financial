# System Overview

See legend in [README.md](README.md).

## What this is

A personal financial management tool, single-user and self-hosted (not built to scale to multiple tenants — **CONFIRMED**, `CLAUDE.md`). It covers two separate concerns for one household:

- **Investment tracking** — brokerage holdings across Brazil and the United Kingdom.
- **CashFlow tracking** — household income, expenses, account balances, credit card statements, savings pots, recurring bills, the tithe, and an informal loan ledger with the user's mother.

CashFlow was migrated from a personal workbook (`Despesas.xlsx`) — **CONFIRMED**, `context.md`, `docs/prd/P11-prd-cashflow-tracking/cashflow-context.md`. Investment data can be imported from Google Sheets by a separate tool (see [12-deployment.md](12-deployment.md)).

## The two bounded contexts

**CONFIRMED** — Investment and CashFlow are independent DDD bounded contexts. Neither references the other's projects. Each has its own JSON data file, its own storage configuration and its own Domain/Application/Infrastructure projects. `BoundedContextIsolationTests` enforces the isolation.

One figure crosses the boundary: the tithe counts investment income. CashFlow declares the port `IInvestmentIncomeReader`, and `Financial.Api` implements it with an adapter over Investment's `ICreditQueryService`. Nothing is copied between the data files.

They share some vocabulary without being related in code. "Investment account" and "investment snapshot" are CashFlow concepts, not part of the Investment context. A CashFlow "Bank" account and an Investment "Broker" are unrelated, even when both carry the name of the same institution. See [09-domain-investment.md](09-domain-investment.md) and [10-domain-cashflow.md](10-domain-cashflow.md).

## One front end, one API

**CONFIRMED** (`docs/decisions/ADR-002-remove-wpf-front-end.md`):

- **`Financial.Web`** — React + TypeScript SPA. The only front end. Covers both contexts and talks to the backend only over HTTP.
- **`Financial.Api`** — ASP.NET Core. Serves the REST API and, in production, the built SPA from the same process and port.

## No database, no auth

**CONFIRMED** — There is no database. Each bounded context persists to a single JSON document, loaded once at process startup. A third document caches exchange rates (see [07-data-persistence.md](07-data-persistence.md)).

**CONFIRMED** — There is no sign-in and no authorization, by design (`README.md` §Security scanning). Anyone who can reach the port can read and change all data. The CORS allowlist only limits which other websites a browser lets call the API; it does not protect the port.

## Top-level component map

```
Financial.Web (React SPA)  ──HTTP──▶  Financial.Api (ASP.NET Core, composition root)
                                             │
                    ┌────────────────────────┴────────────────────────┐
                    ▼                                                  ▼
     Investment.Infrastructure/Application          CashFlow.Infrastructure/Application
                    │                                                  │
                    ▼                                                  ▼
          Investment.Domain                                   CashFlow.Domain
                    └────────────────────────┬────────────────────────┘
                                             ▼
                              Financial.Shared.Abstractions
                        (shared contracts, currencies, money rounding)

Financial.Api ──▶ Financial.Shared.Infrastructure (JSON storage, FX rate store, retry, shutdown flush)
```

See [02-architecture.md](02-architecture.md) for the full dependency map.

## Where to go next

- Building/changing backend logic → [02-architecture.md](02-architecture.md), [03-backend-dotnet.md](03-backend-dotnet.md)
- Changing the web app → [05-web-frontend.md](05-web-frontend.md)
- Adding/changing an API endpoint → [06-api.md](06-api.md)
- Anything touching how data is stored/saved → [07-data-persistence.md](07-data-persistence.md)
- Anything touching an external price/FX/storage/calendar service → [08-integrations.md](08-integrations.md)
- Understanding a business rule → [09-domain-investment.md](09-domain-investment.md) or [10-domain-cashflow.md](10-domain-cashflow.md)
- Writing tests → [11-testing.md](11-testing.md)
- CI/deploy → [12-deployment.md](12-deployment.md)
