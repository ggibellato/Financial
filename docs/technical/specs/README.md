# Spec Kit specs

**A finished spec is frozen.** It says what was asked for and why, at that time. It does not say how the app works today: the code, its tests and [docs/baseline](../../baseline/README.md) do. Never build from a finished spec.

- **While it is being built,** it is the plan: keep it in step with the code.
- **Once it is complete,** its text does not change, and neither do its plan, tasks and contracts. A later change goes in `docs/baseline/`.
- **When later work replaces part of it,** the same pull request adds one dated note under its title, saying what replaced it, and changes its row here.
- **Never move, rename or delete one.** Tests, skills and other documents refer to them by path.

| Status | Meaning |
|---|---|
| Being built | The plan for current work |
| Complete | Built. What it asked for was not replaced, though details may differ |
| Partly replaced | Built, then changed in the parts named in the last column |
| Replaced | Built, then replaced in full |
| Withdrawn | Built, then removed from the app |

A new spec gets its row when it is written. Statuses were set on 2027-01-02. The "Status: Draft" line inside each spec was never updated: this table is right.

Most features were written as [PRDs](../prd/README.md) instead.

| Spec | Title | Status | How it works today | What changed |
|---|---|---|---|---|
| [001](001-application-observability/spec.md) | Application observability | Partly replaced | [Logging, tracing and time](../../baseline/02-architecture.md#logging-tracing-and-time), [ADR-003](../adr/ADR-003-observability-stack.md) | ADR-003 and `infra/observability/README.md` describe the monitoring of today. The WPF parts are gone (ADR-002). |
| [002](002-move-assets-between-portfolios/spec.md) | Move assets between portfolios | Complete | [Brokers, portfolios and assets](../../baseline/09-domain-investment.md#brokers-portfolios-and-assets) | Built. The WPF parts are gone (ADR-002). |
| [003](003-investment-calculation-core/spec.md) | Investment calculation core (P46) | Complete | [Transactions](../../baseline/09-domain-investment.md#transactions), [Performance](../../baseline/09-domain-investment.md#performance) | Built as P46. The WPF parts are gone (ADR-002). |
| [004](004-transaction-income-vocabulary/spec.md) | Transaction and income vocabulary (P47) | Complete | [Transactions](../../baseline/09-domain-investment.md#transactions), [Credits](../../baseline/09-domain-investment.md#credits-income-entered-by-hand) | Built as P47. Deposits and withdrawals were added later (P69). The WPF parts are gone (ADR-002). |
| [005](005-valuation-methods-provenance/spec.md) | Valuation methods and provenance (P48) | Partly replaced | [Asset prices](../../baseline/09-domain-investment.md#asset-prices), [Tracking by quantity or by balance](../../baseline/09-domain-investment.md#tracking-by-quantity-or-by-balance-p69) | Built as P48. Holdings without a market price are now tracked by balance, with deposits and withdrawals (P69). The WPF parts are gone (ADR-002). |
