# API (Financial.Api)

See legend in [README.md](README.md).

## Style

**CONFIRMED — controller-based MVC**, not Minimal APIs. Resource-oriented routes, one controller per resource or use-case group. Controllers use relative routes (for example `[Route("expenses")]`), and `Program.cs` maps them all under one group: `/api/v{version}/financial`.

**CONFIRMED — versioned with `Asp.Versioning`.** The version is a URL segment. Only version 1 exists, so every address starts with `/api/v1/financial`. Responses report the supported versions.

The OpenAPI document is served at `/openapi/v1.json` and the Swagger UI at `/swagger`, in every environment.

## Controllers, grouped by bounded context

**CONFIRMED**, by their `using` statements.

**Investment**

| Controller | Route | Covers |
|---|---|---|
| `NavigationController` | `navigation` | Broker → portfolio → asset tree, broker list |
| `BrokersController`, `PortfoliosController`, `AssetsController` | `brokers`, `portfolios`, `assets` | Admin create/update, delete for brokers and portfolios, cost basis method, asset details, open lots, move, archive |
| `TransactionsController` | `transactions` | Transaction create/update/delete, lists, withdrawal preview, quota recalculation, type effects |
| `CreditsController` | `credits` | Income create/update/delete, lists by broker and portfolio |
| `AssetPricesController` | `prices` | Current price, price on a date, monthly series, manual price entries |
| `PriceCheckController` | `price-check` | Lists active assets, reads one price without saving it, saves the reviewed prices together |
| `SummaryController` | `summary` | Broker and portfolio summaries, holdings, ARCA, breakdown |
| `DashboardController`, `AllocationBreakdownController`, `UpcomingIncomeController`, `DataQualityReportController` | `dashboard`, `allocation-breakdown`, `upcoming-income`, `data-quality-report` | Dashboard panels |
| `TaxWorkbookController` | `tax-workbook` | Tax year options, workbook, "Bens e Direitos" text |
| `ReportingCurrencyController` | `reporting-currency` | Reporting currency setting |
| `DividendsController`, `WatchlistController` | `dividends`, `watchlist` | Dividend history and summary, configured tickers |

**CashFlow**

| Controller | Route | Covers |
|---|---|---|
| `AccountsController`, `AccountGroupsController` | `accounts`, `accounts/groups` | Account CRUD, templates, month detail, transactions, statements, card breakdown, group totals |
| `AccountTransfersController` | `accounts` | Transfers, card payments, card credit refunds |
| `BalanceAdjustmentsController`, `ExternalPaymentsController`, `PotsController`, `SettlementController`, `StatementDueDatesController`, `StatementMinimumPaymentsController` | `accounts` | Records and settings that belong to one account |
| `CardStatementsController` | `card-statements` | Mark/unmark paid, settle/unsettle pot withdrawals |
| `ExpensesController`, `IncomesController` | `expenses`, `incomes` | Create/update/delete, move a charge to another statement, confirm a pending charge, refund application, month category totals |
| `ReserveController` | `reserve/movements` | Update/delete of older single pot movements |
| `CategoriesController`, `IncomeSourcesController`, `InvestmentAccountsController` | `categories`, `income-sources`, `investment-accounts` | Reference data CRUD |
| `InvestmentSnapshotsController` | `investment-snapshots` | Month snapshots and suggested values |
| `MensaisController`, `PaymentsDueController` | `mensais`, `payments-due` | Recurring bills, payments due soon |
| `TitheController`, `AnnualSummaryController` | `tithe`, `annual-summary` | Tithe by month and year, tithe settings, yearly rollups |
| `CalendarIntegrationController` | `integrations/calendar` | Calendar connection and card due-date sync |

**Both contexts:** `DiagnosticsController` (`health`) and `SyncStatusController` (`sync-status`).

> **Naming note (CONFIRMED):** `AnnualSummaryController`, `InvestmentSnapshotsController`, `InvestmentAccountsController` and `TitheController` belong to CashFlow, whatever their names suggest. CashFlow's "investment accounts" are quick-access funds, separate from the Investment context — see [10-domain-cashflow.md](10-domain-cashflow.md). Route new endpoints by context ownership, not by name.

## DTOs — no API-owned contract layer

**CONFIRMED.** Controllers return Application-layer DTOs directly. `Financial.Api/DTOs` holds only the health and sync-status types. Changing an Application DTO therefore changes the wire format.

**CONFIRMED** — `Tests/Financial.Api.Tests/Contract/openapi-v1.snapshot.json` pins the API's shape (`OpenApiContractTests`), and the web client's types are generated from it. An intended change regenerates both (`CLAUDE.md` §Common commands).

## Middleware and static files

**CONFIRMED** — `DomainExceptionMappingMiddleware` maps exceptions of both contexts to HTTP statuses; see [03-backend-dotnet.md](03-backend-dotnet.md). Everything else falls to `UseExceptionHandler()` and ProblemDetails, or to the developer exception page in Development. When observability and request capture are on, the masked JSON request body is also recorded on the request's trace.

**CONFIRMED** — the API serves the SPA from `wwwroot`. Files under `/assets` are cached for a year, everything else is revalidated. JavaScript and CSS are compressed; API responses are not. An unknown `/api/...` address returns 404; any other unknown address returns `index.html`.

## Health / diagnostics

**CONFIRMED.** `GET /api/v1/financial/health` answers 200 whenever the process is serving. The body gives, per context, the storage provider, the sync state, the last error and the last successful save, taken from what the repository already tracks rather than from a new storage read. No endpoint returns repository paths, on purpose.

`GET /api/v1/financial/sync-status` returns both contexts' sync state. The SPA polls it every 15 seconds.

## Authentication / authorization

**CONFIRMED — absent.** No `[Authorize]` attribute and no authentication middleware. `Cors:AllowedOrigins` is set only in `appsettings.Development.json`; without it every cross-origin browser request is refused. CORS does not stop any other client.

## Serialization

**CONFIRMED** — default System.Text.Json behaviour for controllers, with no global options in `Program.cs`. **OBSERVED** — several Investment DTOs opt into string enums property by property (`JsonStringEnumConverter`); other DTOs carry enum names as plain strings. An OpenAPI schema transformer describes numbers as numbers only, not as "number or string".

## Consumers

**CONFIRMED** — `Financial.Web` is the only client in this repository.
