# Purpose and Domains

A personal tool for one household, self-hosted: one person who uses and changes everything, and optionally others who can only read. It has **two independent domains**, each with its own data file and no references between them.

| Domain | What the user does with it | Rules |
|---|---|---|
| **Investment** | Follows holdings across brokers in Brazil and the United Kingdom | [09-domain-investment.md](docs/baseline/09-domain-investment.md) |
| **CashFlow** | Follows income, expenses, account and card balances, savings and debts | [10-domain-cashflow.md](docs/baseline/10-domain-cashflow.md) |

How the system is built: [docs/baseline](docs/baseline/README.md). How to run it: [README.md](README.md).

## Investment

- Record purchases, sales, deposits, withdrawals, dividends and other income.
- Manage brokers, portfolios and assets. Follow holdings with units and a price, and holdings with only a balance, such as a pension.
- Read prices from public sources, or type them.
- See performance, allocation and totals, in each broker's currency and in one reporting currency.
- Prepare the yearly tax figures for Brazil and the UK, whose rules differ.
- Check whether a share's price is worth buying, from its dividend history.

## CashFlow

- Keep every place that holds or owes money as an account: Bank, Credit card, Pots, Settlement or Savings.
- Record incomes, expenses, card charges, transfers and card payments.
- Split savings into pots, each with its own balance.
- Follow the informal loan between the user and their mother.
- Follow recurring bills, and quick-access funds that are more like reserves than investments.
- Calculate the monthly tithe: 10% of net income.
- Compare months and years.

## Principles

- Business rules live in Domain and Application, never in the UI, and can be tested without a UI, a database or an external service.
- Data is stored in JSON files; a database is not needed for one household. Storage sits behind an interface, so it can be replaced with little impact.
- Prefer simple solutions, designed around what the user needs. No abstraction or dependency without a use.

The binding rules are in `CLAUDE.md` and `docs/rules/`.

## Running it

The installed app runs always on, in Docker, closed behind two proxies and a Google sign-in. It opens on its own computer and, from anywhere, on a public address. How it works: [infra/production/README.md](infra/production/README.md). Why: [ADR-004](docs/technical/adr/ADR-004-closed-container.md) and [ADR-006](docs/technical/adr/ADR-006-public-address-with-google-sign-in.md). When something goes wrong: [emergency.md](docs/emergency.md). Still open: [always-on-next-steps.md](docs/pending/always-on-next-steps.md).

## Observability

What is measured today. The stack is described in [infra/observability/README.md](infra/observability/README.md), the app's settings in [README.md](README.md#observability), the reasons in [ADR-003](docs/technical/adr/ADR-003-observability-stack.md) and, for the alert emails, [ADR-005](docs/technical/adr/ADR-005-alert-emails.md).

The app exports OpenTelemetry traces, a few metrics of its own and its log lines. The stack turns them into dashboards and alerts. One stack serves every environment: the label `deployment.environment.name` separates `production` (the deployed install) from `development` (the compose test container).

**The app never depends on the stack:** with the stack down it starts and works normally.

| Golden signal | Measured as |
|---|---|
| Latency | Duration per route |
| Traffic | Requests per route |
| Errors | Requests by status code |
| Saturation | Memory and CPU of the app |

**Objectives**, over 28 days and for `production` only. They are a start, to be reviewed:

| Objective | Target |
|---|---|
| Availability | 99.9% of health checks succeed while the machine is awake |
| Errors | 99.5% of API requests are not 5xx. A 4xx does not count against it |
| Latency, reads | 95% under 300 ms, 99% under 1 s |
| Latency, saves | 95% under 3 s |

A save answers before the file reaches Google Drive, so failed saves are measured apart: the share of saves that reached it, and how long the oldest change has been waiting.

**Five alerts** watch `production`: the app is down, the app is failing, half of the downtime budget is spent, changes are not being saved, and memory is too high. Each is emailed to the owner when it starts and when it ends. Two more watch the sign-in: a new sign-in, and a request that passed without a name. One fires all the time on purpose: its weekly email proves that the emails still arrive.
