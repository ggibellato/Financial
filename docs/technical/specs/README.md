# Spec Kit specs

The rules and statuses are the same as for the [PRDs](../prd/README.md): a finished spec is frozen. Most features were written as PRDs instead.

The "Status: Draft" line inside each spec was never updated: this table is right. Anything about the WPF desktop app is history ([ADR-002](../adr/ADR-002-remove-wpf-front-end.md)).

| Spec | Title | Status | How it works today | Replaced by |
|---|---|---|---|---|
| [001](001-application-observability/spec.md) | Application observability | Partly replaced | [Logging, tracing and time](../../baseline/02-architecture.md#logging-tracing-and-time), [ADR-003](../adr/ADR-003-observability-stack.md) | ADR-003 |
| [002](002-move-assets-between-portfolios/spec.md) | Move assets between portfolios | Complete | [Brokers, portfolios and assets](../../baseline/09-domain-investment.md#brokers-portfolios-and-assets) |  |
| [003](003-investment-calculation-core/spec.md) | Investment calculation core (P46) | Complete | [Transactions](../../baseline/09-domain-investment.md#transactions), [Performance](../../baseline/09-domain-investment.md#performance) |  |
| [004](004-transaction-income-vocabulary/spec.md) | Transaction and income vocabulary (P47) | Complete | [Transactions](../../baseline/09-domain-investment.md#transactions), [Credits](../../baseline/09-domain-investment.md#credits-income-entered-by-hand) |  |
| [005](005-valuation-methods-provenance/spec.md) | Valuation methods and provenance (P48) | Partly replaced | [Asset prices](../../baseline/09-domain-investment.md#asset-prices), [Tracking by quantity or by balance](../../baseline/09-domain-investment.md#tracking-by-quantity-or-by-balance-p69) | P69 |
