# API (Financial.Api)

## Style

MVC controllers, not Minimal APIs: one per resource or use-case group, with relative routes. `Program.cs` maps them all under `/api/v{version}/financial`. Only version 1 exists (`Asp.Versioning`), so every address starts with `/api/v1/financial`.

The OpenAPI document is served at `/openapi/v1.json` and the Swagger UI at `/swagger`, in every environment.

## Controllers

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
| `CardStatementsController` | `card-statements` | Mark/unmark paid, unmark a statement settled in the past |
| `ExpensesController`, `IncomesController` | `expenses`, `incomes` | Create/update/delete, move a charge to another statement, confirm a pending charge, refund application, month category totals |
| `ReserveController` | `reserve/movements` | Update/delete of older single pot movements |
| `AssetLinesController`, `CategoriesController`, `IncomeSourcesController`, `InvestmentAccountsController` | `asset-lines`, `categories`, `income-sources`, `investment-accounts` | Reference data CRUD; asset lines also move up and down, and `asset-lines/brokers` lists the brokers one can be linked to |
| `InvestmentSnapshotsController` | `investment-snapshots` | Month snapshots and suggested values |
| `AssetRecordsController` | `asset-records` | Dated records of assets and insurance; `new` gives the lines of a new one with the newest record's values, `suggestions` the values suggested on a date |
| `MensaisController`, `PaymentsDueController` | `mensais`, `payments-due` | Recurring bills, payments due soon |
| `TitheController`, `AnnualSummaryController` | `tithe`, `annual-summary` | Tithe by month and year, tithe settings, yearly rollups, asset records up to a year side by side |
| `CalendarIntegrationController` | `integrations/calendar` | Calendar connection and card due-date sync |

**Both contexts:** `DiagnosticsController` (`health`) and `SyncStatusController` (`sync-status`). **Neither:** `AccessController` (`access`), who is signed in and whether they can save (§Authentication).

`AnnualSummaryController`, `InvestmentSnapshotsController`, `InvestmentAccountsController` and `TitheController` belong to CashFlow, whatever their names suggest. Place a new endpoint by the context that owns it, not by its name.

## Contract

- Controllers return Application DTOs directly, so changing one changes the wire format. `src/Financial.Api/DTOs` holds only the health, sync-status and access types.
- `openapi-v1.snapshot.json` pins the API's shape (`OpenApiContractTests`), and the web app's types are generated from it. An intended change regenerates both (`CLAUDE.md` §Common commands).
- JSON uses the System.Text.Json defaults, plus limits on what a request may hold (`RequestLimits`): numbers from -1,000,000,000 to 1,000,000,000, texts of up to 2,000 characters, and no empty entry in a list. Anything else is refused with 400 before a service sees it. Without the limit on numbers, one absurd amount stopped every page that adds it up. Several Investment DTOs opt into string enums property by property; other DTOs carry enum names as plain strings *(observed)*. An OpenAPI transformer describes numbers as numbers only, not "number or string".

## Middleware and static files

- Exceptions become HTTP statuses in one middleware; see [02-architecture.md](02-architecture.md#errors).
- With observability and request capture on, the masked JSON request body is recorded on the request's trace. The installed app has request capture off.
- Every response has `X-Content-Type-Options: nosniff`.
- The API serves the web app from `wwwroot`, with no proxy in front. Files under `/assets` have a hash in their name and are cached for a year. Everything else is revalidated, so a deploy shows up at once. JavaScript and CSS are compressed. API responses are neither cached nor compressed.
- An unknown `/api/...` address returns 404; any other unknown address returns `index.html`.

## Health

- `GET /api/v1/financial/health` answers 200 whenever the process is serving, so a probe does not restart the app over a storage problem a restart cannot fix. The body gives, per context, the storage provider, sync state, last error and last successful save, without a new storage read.
- `GET /api/v1/financial/sync-status` returns both contexts' sync state. The web app polls it every 15 seconds.
- **No endpoint returns the data file paths, on purpose.** The health address needs no sign-in, nor does the whole port while the access check is off, and a guard on the environment name is one variable away from being off.

## Authentication

The app has no sign-in page. It can check who sends each request (`src/Financial.Api/Access`), and the check is **off by default**: anyone who can reach the port can then read and change the data, and the log says so once at startup. The [installed app](../../infra/production/README.md) has it on, behind a Google sign-in; development and the test container have it off.

With `Access:RequirePerson` on, a request passes only with both headers:

| Header | Added by | Rule |
|---|---|---|
| `X-Door-In-Secret` | `door-in` | Exactly one, equal to the secret in the access file |
| `X-Google-Id-Token` | The sign-in in front of the app | Exactly one proof, the ID token Google signed, with an email that is in the access file |

**The app checks the proof itself** (`src/Integrations/GoogleSignIn`): Google's signature, made for the client of `GoogleSignIn:ClientId`, not expired (one minute of difference between the clocks is allowed), and an email Google verified. It takes the email only from there and never reads the `X-Forwarded-Email` that the sign-in also sends.

**Google's public keys** are read through `door-out`, kept in memory and read again every hour, or when a proof names an unknown key, at most every 10 seconds. If they can't be read, the last ones stay in use. An app that has none yet refuses everyone.

A third header, `X-Door-In-Address`, says which address was used: `local` for this computer, `public` for the public one. Missing, repeated or anything but exactly `local` counts as public. It matters only for the switch below.

- **Closed by default.** `AccessMiddleware` runs first and refuses every endpoint without the `AllowAnonymous` mark, Swagger and the OpenAPI document included. Only health and the fallback to `index.html` have the mark, and the web app's files need no headers either. A new endpoint is protected by itself.
- **Refusals** are ProblemDetails with a `code`: 401 `signInRequired` (secret or proof missing or wrong), 403 `accessDenied` (email not in the file), 503 `accessUnavailable` (access file missing or broken, or no Google keys). The log says the reason, never an email, the secret or the proof.
- **The person** is kept on the request: `SignedInPerson.Of(context)` gives the email and the role. While the check is off, everyone is an admin with no email.
- **The answer for the web app:** `GET /api/v1/financial/access` returns `email` (null while the check is off), `role` (`admin` or `viewer`), `canSave`, and `readOnlyReason` (`readOnlyAccess` for a viewer, `publicReadOnly` for an admin stopped by the switch of the public address, otherwise null).
- **The web app** asks for that answer before it shows anything (`context/AccessContext.tsx`). A 403 `accessDenied`, then or on any later request, replaces the app with "This account can't open this app." and the email. With `canSave` false it shows no control that saves. It asks once, so a new role changes the screens the next time the app is opened; the server applies it at once.
- **An expired sign-in** never reaches the app: the sign-in in front of it answers 401 with no `code`, and the web app shows a bar (`docs/ui/react.md` §Errors). Every request asks for JSON (`Accept`): otherwise the answer is the sign-in page.
- **A viewer only reads.** Every request of a viewer that isn't GET or HEAD gets 403 `readOnlyAccess`, before its body is read. An address whose method doesn't say what it does carries `[Saves(false)]` (the account transactions search, a POST that only reads) or `[Saves(true)]` (the calendar's `connect` and `callback`, GETs that change something). A new address needs no mark to be protected, unless it is a GET that performs an action.
- **The public address can be read-only for everyone.** With `publicAddressReadOnly` on in the access file, an admin who comes through the public address is treated like a viewer: every save gets 403 `publicReadOnly`, a read changes nothing, and the web app shows the read-only screens with the label "Read only: public address". A viewer keeps `readOnlyAccess`. The app has no button for the switch. Turned on before `door-in` sends the address header, it also stops saves on this computer.
- **A viewer's read changes nothing.** Some reads save something by themselves, such as the current price of a holding, the tithe, an exchange rate not stored yet and the calendar status. The four places that write the user's data (both JSON repositories, `FxRateJsonStore` and `CalendarConnectionStore`) ask `ISavePermission.CanSave` before the change, so for a viewer it is skipped in memory and on disk, with no error and no log line. `RequestSavePermission` answers for the request and for the work it started, also after the answer was sent. Work that no request started may save. New code that writes the user's data must go through one of the four, or ask too.

The access file (`Access:FilePath`) is JSON, kept outside the repository. The app never writes it:

```json
{
  "doorInSecret": "<at least 32 random characters>",
  "publicAddressReadOnly": false,
  "people": [
    { "email": "admin@example.com", "role": "admin" },
    { "email": "viewer@example.com", "role": "viewer" }
  ]
}
```

It needs at least one admin. `publicAddressReadOnly` may be left out, which means off. A value that isn't `true` or `false`, an unknown key, a repeated email or an unknown role makes the whole file unusable, and everyone is refused until it is corrected. A change to the file counts from the next request. The settings `Access:RequirePerson`, `Access:FilePath` and `GoogleSignIn:ClientId` are read only at startup. A wrong value, a misspelt key under `Access` or a missing client stops the app from starting, so a typing mistake never leaves the check off.

`Cors:AllowedOrigins` is set only in `appsettings.Development.json`; without it every cross-origin browser request is refused. CORS does not stop any other client.
