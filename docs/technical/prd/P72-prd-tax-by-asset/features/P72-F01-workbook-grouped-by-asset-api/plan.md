# Implementation Plan: Workbook Grouped by Asset (API)

**Prerequisites:**
- .NET 10 SDK, `dotnet restore` done
- `Financial.Web` dependencies installed (`npm ci`) to regenerate the web API types
- Branch off `origin/main`; one PR for the whole feature

### Stage 1: Application

**1. Asset group DTO** - Add the per-asset workbook DTO with the identity, count, categories, six totals and entries described in spec §5, and add the asset list to the workbook DTO.

**2. Grouping in the workbook service** - While walking brokers, portfolios and assets, keep each asset's matching entries together, then build one group per asset that has entries, with its totals, categories and the ordering set out in spec §3. The flat entries, category totals and aggregate status stay exactly as they are.

### Stage 2: API contract

**3. Contract snapshot and web types** - Regenerate the OpenAPI snapshot with the update switch, clear the switch, and regenerate the web's generated API types so both match the new response shape. Commit both.
