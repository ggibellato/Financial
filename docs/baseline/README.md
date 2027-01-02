# Current State of the System

What the app is today, how it is built and which business rules it follows. Read it before changing the system. It describes only what exists: no plans and no proposals. It is kept in step with the code.

**How sure is each statement?** Most rules were decided by the product owner or are fixed by a PRD or a test, named in parentheses where useful. A rule marked *(observed)* is what the code does, but nobody recorded it as a decision: ask before relying on it as a requirement.

| File | Covers |
|---|---|
| [02-architecture.md](02-architecture.md) | Layers, project dependencies, dependency injection, errors, logging, configuration |
| [05-web-frontend.md](05-web-frontend.md) | The React app: structure, data fetching, pages |
| [06-api.md](06-api.md) | Controllers and routes, contract, health |
| [07-data-persistence.md](07-data-persistence.md) | The JSON files: loading, saving, versions, storage |
| [08-integrations.md](08-integrations.md) | External services and their fallbacks |
| [09-domain-investment.md](09-domain-investment.md) | Investment rules |
| [10-domain-cashflow.md](10-domain-cashflow.md) | CashFlow rules |
| [12-deployment.md](12-deployment.md) | Docker, local deploy, data migrations, import tools |

History: the finished [PRDs](../technical/prd/README.md) and [specs](../technical/specs/README.md) say why something was built. They are frozen, and these pages win when they differ.

Elsewhere: tests in the `testing-guide-Financial` skill, CI in [ci-affected-pipeline.md](../ci-affected-pipeline.md), Google in [google-setup.md](../google-setup.md), UI rules in [docs/ui](../ui/README.md).

## What the system is

A personal financial tool for one household, self-hosted, not built for more tenants. One admin uses it; a viewer can open it and change nothing ([roles](06-api.md#authentication)).

- **Investment** — brokerage holdings in Brazil and the United Kingdom.
- **CashFlow** — income, expenses, accounts, cards, savings pots, recurring bills, the tithe and an informal loan ledger with the user's mother. It started as the workbook `Despesas.xlsx`.

These are two independent bounded contexts. Neither references the other, and each has its own projects, data file and storage settings (`BoundedContextIsolationTests`).

Two figures cross the boundary: the tithe counts investment income, and an asset line can take its suggested value from a broker's portfolios. CashFlow declares the ports `IInvestmentIncomeReader` and `IBrokerHoldingsReader`, and `Financial.Api` implements them over Investment's `ICreditQueryService` and `IBrokerHoldingsQueryService`. Nothing is copied between the data files.

**Same words, different things:** "investment account" and "investment snapshot" belong to CashFlow (quick-access funds), not to Investment. A CashFlow "Bank" and an Investment "Broker" are unrelated, even with the same institution's name.

## What runs

- **`Financial.Web`** — React single-page app, the only front end ([ADR-002](../technical/adr/ADR-002-remove-wpf-front-end.md)). It talks to the backend only over HTTP.
- **`Financial.Api`** — ASP.NET Core. Serves the API and, in production, the built web app from the same process and port.
- **No database.** Three JSON files, loaded into memory at startup.
- **No sign-in of its own.** The installed app stands behind a Google sign-in, with the [access check](06-api.md#authentication) on. Without them, as in development and the test container, anyone who can reach the port can read and change everything. CORS only limits which websites a browser lets call the API.
