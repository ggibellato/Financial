# Documentation Baseline — Current State

This folder is the durable, current-state reference for the Financial application: what exists today, how it's built, and what business rules govern it. It is written for future AI-assisted development sessions (and humans) who need to understand the system before changing it.

It describes **only** what currently exists. It does not describe an ideal architecture, does not propose refactoring, and does not invent requirements beyond what's documented or confirmed by the product owner.

## Relationship to `docs/discovery-*.md`

Three discovery documents (`discovery-repository-map.md`, `discovery-architecture.md`, `discovery-business-domains.md`) preceded this baseline and record the investigation itself — including open questions, contradictions, and the clarification log where the product owner resolved them. A fourth, `discovery-development-status.md`, followed it. They remain as historical record and are not updated: where they differ from this folder, this folder is right.

This baseline is the **distilled result**, kept in step with the code since then. Read this folder first; consult the discovery docs only if you need the "why" behind a question resolved at that time.

## Classification legend

Every factual claim in this baseline is tagged with one of:

- **CONFIRMED** — explicitly documented in a PRD/`context.md`/spreadsheet-origin doc, backed by an explicit test, or explicitly confirmed by the product owner during the discovery/clarification pass.
- **OBSERVED** — implemented in code; no document or product-owner statement frames it as a deliberate requirement, but it is current, real behavior.
- **INFERRED** — a reasonable interpretation of intent from the implementation shape, not directly stated anywhere.
- **UNKNOWN** — cannot be established from the repository or the clarification pass. Treat as a question to raise, not an assumption to build on.

Untagged prose is structural/descriptive (file locations, naming, "what's where") rather than a business or architectural claim.

## Index

| File | Covers |
|---|---|
| [01-system-overview.md](01-system-overview.md) | What the system is, who it's for, the two bounded contexts, the front end and the API, top-level component map |
| [02-architecture.md](02-architecture.md) | Clean Architecture layering, project dependency map, composition root, cross-cutting concerns |
| [03-backend-dotnet.md](03-backend-dotnet.md) | Domain/Application/Infrastructure shape, DI, logging, error handling, configuration |
| [05-web-frontend.md](05-web-frontend.md) | Financial.Web — React/TypeScript structure, routing, state, testing |
| [06-api.md](06-api.md) | Financial.Api — controllers, routes, DTOs, middleware, health, auth |
| [07-data-persistence.md](07-data-persistence.md) | JSON-document persistence model, file versions, storage providers, sync/debounce behavior |
| [08-integrations.md](08-integrations.md) | External services consumed by each bounded context |
| [09-domain-investment.md](09-domain-investment.md) | Investment bounded context's business capabilities and rules |
| [10-domain-cashflow.md](10-domain-cashflow.md) | CashFlow bounded context's business capabilities and rules |
| [11-testing.md](11-testing.md) | Test levels, architecture rules, style per layer, coverage and mutation testing |
| [12-deployment.md](12-deployment.md) | CI pipeline, Docker, local deploy tooling, import tools |

There is no file 04: it described the WPF client, which was removed (`docs/decisions/ADR-002-remove-wpf-front-end.md`).
