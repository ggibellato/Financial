# External Integrations

See legend in [README.md](README.md). Vendor code lives in `Integrations/*` projects, one per vendor or concern.

## Overview

| Integration | Used by | Used for | Mechanism |
|---|---|---|---|
| Google Finance | Investment | Prices of listed assets and crypto; the price on the dividend check | HTML scrape (`WebPageParser`) |
| Yahoo Finance | Investment | Fallback for listed assets and crypto | Public HTTP endpoint, no key |
| Status Invest | Investment | Bond prices, by asset **name** | HTML scrape |
| Tesouro Transparente | Investment | First bond fallback, by name | Public CSV file |
| Redentia | Investment | Second bond fallback, by name | HTML scrape |
| CVM (Brazil's securities regulator) | Investment | Quota values of Brazilian funds, by CNPJ; fund name and administrator for tax text | Public files, cached on disk |
| Dados de Mercado | Investment | Dividend history, by ticker | HTML scrape |
| Frankfurter (`api.frankfurter.dev`) | Both | Exchange rates | HTTP |
| Google Drive | All three data documents | `GoogleDriveJson` storage — see [07-data-persistence.md](07-data-persistence.md) | `Google.Apis.Drive.v3`, service account |
| Google Calendar | CashFlow | Optional sync of card due dates | OAuth web client |
| Google Sheets | Import tool only | `Tools/InvestmentSpreadsheetImport`, run from `Tools/ImportGoogleSpreadSheets` | `Google.Apis.Sheets.v4` |
| OpenTelemetry (`Observability`) | API host | Optional export of traces, metrics and logs | OTLP |

**CONFIRMED** — only `Integrations/Observability` and the API host use the OpenTelemetry SDK or Serilog (`ObservabilityIsolationRuleTests`). The app works normally with the backend absent. See `README.md` §Observability.

## Price fetch dispatch

**CONFIRMED** (P08/P09 and tests). `AssetPriceService` uses the first fetcher that supports the holding:

- Brazilian fund with a CNPJ → `CvmQuotaPriceFetcher`. This is the only fetcher that also gives the price on a past date and a monthly series.
- Listed classes (equity, real estate, fund, ETF, and unknown) or valuation method `MarketPrice` → `StandardAssetPriceFetcher`, by exchange and ticker.
- `Cryptocurrency` → `CryptocurrencyAssetPriceFetcher`, by the broker's currency and ticker.
- `Bond` or valuation method `BondQuote` → `BondAssetPriceFetcher`, by name.
- Anything else → `UnsupportedAssetClassException` (HTTP 422).

Holdings tracked by balance are never fetched (see [09-domain-investment.md](09-domain-investment.md)).

## Fallback, cache and cooldown

**CONFIRMED** — two fallback chains, both built from `FallbackFinanceService`:

- Listed assets and crypto: Google Finance → Yahoo Finance. Yahoo supports the exchanges `BVMF`, `NASDAQ`, `NYSE` and `LON`, and crypto as `{Ticker}-{Currency}` (for example `BTC-GBP`).
- Bonds: Status Invest → Tesouro Transparente → Redentia.

A successful quote is reused in memory for `Investment:PriceQuotes:CacheDuration` (default 5 minutes). After a provider fails for a ticker, its fallback is tried first for `ProviderFailureCooldown` (default 30 minutes).

Google can answer automated requests with a verification page instead of the quote. The scraper reports it as `GoogleVerificationRequiredException` and the chain moves on.

**CONFIRMED** (P09 §2) — Status Invest was chosen over Tesouro Direto's own site, which serves a challenge page the scraper cannot pass.

The dividend check reads its price from Google Finance directly, with no fallback (**OBSERVED**, `AssetSnapshotSourceAdapter`).

## Exchange rates

**CONFIRMED** — both contexts use `IExchangeRateProvider` from `Financial.Shared.Abstractions`. `UsdBasedExchangeRateProvider` works from the USD rates of BRL and GBP. Past rates are read from the FX rate document first, fetched from Frankfurter when missing, and then stored. A rate for today or later is always fetched and not stored in the document. When a date has no rate, Frankfurter is asked for up to 10 earlier days. An in-memory cache sits in front.

## Google Calendar

**CONFIRMED** — CashFlow defines `ICalendarProvider`; Google is the only implementation. It is optional: with no client id and secret the rest of the app is unaffected. Once connected, each active card has one event on its due date in a dedicated calendar. Syncs run in the background and never block or fail the save that caused them. Setup steps are in `README.md` §Calendar integration.
