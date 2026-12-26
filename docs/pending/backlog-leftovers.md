# Leftovers from the closed backlogs

Written 2026-12-26, when `docs/completed/app-known-issues-backlog.md` and `docs/completed/app-simplify-backlog-2026-08-24.md` were closed. These two items are all that was left open.

**How to use it:** each item is its own small piece of work. When an item is done, delete it here. When the last one is gone, delete this file.

## 1. Check the Bitcoin price by hand

Three criteria in the P07 PRD (`docs/technical/prd/P07-prd-cryptocurrency-asset-type/prd-cryptocurrency-asset-type.md`, §9) need a look at the running app with the real data; no test can settle them.

- F02: the Bitcoin asset under Coinbase has class Cryptocurrency, ticker `BTC`, and no exchange or ISIN.
- F03: fetching its current price returns a value in GBP.
- F06: the price check on the "Read assets current values" page shows a GBP price for Bitcoin.

Do it after the deploy that carries the Yahoo fallback for crypto prices (#1745). Then tick the three boxes in the PRD.

## 2. Pin the TASA4 return with credits

The P34 PRD (`docs/technical/prd/P34-prd-investment-return-and-price-recording-accuracy/prd-investment-return-and-price-recording-accuracy.md`, §9) expects TASA4 to report XIRR w/ Credits of -30.94% within 0.05 percentage points. No test asserts that figure; only the -32.21% without credits is pinned, in `src/Tests/Financial.Investment.Domain.Tests/Domain/XirrCalculatorTests.cs`.

Add a credits fixture beside `DeeplyNegativePositionCashFlows` there and assert the figure, then tick the box in the PRD. If the real credit dates and amounts are not worth digging out, drop this item and strike the criterion instead.
