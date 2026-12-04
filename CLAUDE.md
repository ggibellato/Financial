# Project

Personal financial management tool consolidating investment transactions (Brazil + UK brokers) and household cash flow (income, expenses, bank/card balances, savings reserve, recurring bills). Single-user, self-hosted — not built to scale to multiple tenants. See `context.md` for full domain/feature context and `README.md` for setup, configuration, storage providers, and deploy tooling.

## Solution layout

The solution (`Financial.slnx`) is organized as two DDD bounded contexts plus shared/presentation layers, each split into Domain → Application → Infrastructure. Project folders sit flat at the repo root (no `DDD/`/`Presentation/` grouping folders):

```
Financial.Investment.{Domain,Application,Infrastructure}   Investment bounded context
Financial.CashFlow.{Domain,Application,Infrastructure}     CashFlow bounded context
Financial.Shared.Infrastructure                             JSON/Google Drive storage primitives shared by both contexts
Financial.Api                                                ASP.NET Core, serves REST API + hosts the built SPA
Financial.Web                                                React + TypeScript SPA, separate from the .slnx
Integrations/       Frankfurter, GoogleCalendar, GoogleCore, GoogleDrive, GoogleFinancialSupport, GoogleSheets, Observability, WebPageParser (vendor SDKs, no bounded-context types)
Tools/              CashFlowSpreadsheetImport, ImportGoogleSpreadSheets, InvestmentSpreadsheetImport, InvestmentCurrencyBackfill, InvestmentDataQualityReport, InvestmentTransactionIncomeVocabularyMigration
Tests/              One test project per Domain/Application/Infrastructure/Presentation project
```

Dependency direction is strict: Domain has no dependencies; Application depends on Domain; Infrastructure depends on Application; Presentation (Api) composes both bounded contexts' Application + Infrastructure. Each layer registers itself into DI via an `Add<Context><Layer>()` extension method (e.g. `AddFinancialCashFlowApplication`, `AddFinancialInfrastructure`) called from `Financial.Api/Program.cs`. The `.claude/agents/architecture-reviewer.md` agent enforces Clean Architecture/DDD/SOLID on every change — expect layer-violation pushback if a Domain or Application project reaches into Infrastructure.

`Financial.Api` both serves the JSON API under `/api/v1/financial` and hosts the compiled React SPA from `wwwroot` (`MapFallbackToFile("index.html")`), so in production there is a single deployed process. `Financial.Web` (React) is the only front end and talks to the backend solely through this API.

## Persistence model

Both bounded contexts read/write a single JSON document each (`data-investment.json` for Investment, `data-cashflow.json` for CashFlow), via `Financial.Shared.Infrastructure`. Storage provider is `LocalJson` or `GoogleDrive`, selected per-context via config (`Investment:Repository:Provider` / `CashFlow:Repository:Provider`). **The JSON file is loaded once at process startup** — after any migration or manual edit to the data file, the app/API process must be restarted (not just re-queried) for changes to take effect. Real data files (`data/data-investment.json`, `data/data-cashflow.json`) are gitignored; only `*.example.json` templates are tracked. Never run import/migration tools against the live data file — verify against a temp copy first.

## Common commands

### .NET (API, Integrations, Tools, all tests)

```
dotnet restore
dotnet build --configuration Release
dotnet test                                    # run all test projects
dotnet test Tests/Financial.CashFlow.Domain.Tests   # run a single test project
dotnet test --filter "FullyQualifiedName~ExpenseTests.Should_Reject_Negative_Value"  # single test
dotnet test --filter "Category=Unit"           # by level: Unit | Integration | Live (Live hits real sites and never runs on a PR)
```

Tests use **xUnit** + **FluentAssertions**.

Coverage is collected on every CI run; `backend` and `web` each publish their own
coverage table to the workflow run's step summary (`.github/workflows/build.yml`, each job's
`Publish coverage summary` step) and post one combined sticky PR comment (the
`coverage-comment` job) — a row per project with its line and branch coverage %, each behind a
traffic-light icon, its delta against `coverage-baseline.json`, the coverage of the lines and branches the PR changed (advisory) and the job verdict, a warning when the PR adds coverage exclusions, plus a link to the run's coverage-report artifacts. `coverlet.runsettings` declares the `XPlat code
coverage` collector; passing `--settings` is what turns collection on, so there is no
`--collect` argument anywhere. To reproduce it locally:

```
dotnet test --settings coverlet.runsettings --results-directory TestResults
```

Both jobs share one step, `.github/actions/coverage-gate` (a local composite action): it
reads a `reportgenerator` `Summary.json`'s `summary.linecoverage` and `summary.branchcoverage`
and shows each behind the same traffic-light icon (green ≥90%, yellow ≥85%, amber ≥80%, red
below); the icon is only a visual cue. The step fails when line coverage is below 90%, and when
line **or** branch coverage drops more than 0.5 points below the job's entry in
`coverage-baseline.json` (a missing baseline, entry or branch figure fails closed). The baseline is
refreshed with `.github/scripts/coverage-baseline.ps1` from a green `main` run's reports, never by
hand; see `docs/ci-affected-pipeline.md`. `web` runs
`reportgenerator` against the `lcov` report vitest's `coverage.reporter` also produces
(`Financial.Web/vite.config.ts`), so both jobs' gates read the identical report shape.
`coverage.exclude` there also drops the test-support folders `src/test/**` and `src/test-utils/**`,
so the web number measures product code only.
**The 90% line tripwire is enforced**: a red line result fails its job, which fails `ci-status` — the sole
required check — and blocks merge.

`coverlet.runsettings`' `<Exclude>` is what keeps the % meaningful: it excludes non-app
assemblies (test fixtures, vendor wrappers, rarely-run migration and diagnostic tools) — see
the file's own comments for the full list and rationale. `backend`'s `Publish coverage summary`
step aggregates every remaining assembly (`-assemblyfilters:+*`).

The public API's shape is pinned by a committed OpenAPI snapshot
(`Tests/Financial.Api.Tests/Contract/openapi-v1.snapshot.json`, asserted by `OpenApiContractTests`).
Domain-facing controllers return Application DTOs directly, so reshaping one is a wire-format change.
`Program.cs` registers a schema transformer that strips the spurious `["number","string"]` alternative
.NET's built-in generator adds to every decimal/int property — the wire format is always a plain JSON
number (no `JsonNumberHandling.WriteAsString` is configured anywhere), so this keeps the document
accurate rather than just permissive; `OpenApiContractTests.OpenApiDocument_NumericProperties_...`
pins that it stays stripped. When a change to the API is intended, regenerate the snapshot and review
the diff:

```powershell
$env:UPDATE_OPENAPI_SNAPSHOT=1; dotnet test Tests/Financial.Api.Tests; Remove-Item Env:\UPDATE_OPENAPI_SNAPSHOT
```

The `Remove-Item` matters: leave the variable set and every later run silently rewrites the snapshot
instead of checking it. In bash it is a one-shot prefix, so there is nothing to unset:

```bash
UPDATE_OPENAPI_SNAPSHOT=1 dotnet test Tests/Financial.Api.Tests
```

`Financial.Web/src/api/types.ts` is **not** hand-written — it's a thin layer of type aliases
(`export type ExpenseDto = Schema<'ExpenseDTO'>`, keeping the names every existing import already uses)
over `Financial.Web/src/api/generated/openapi.ts`, generated from the snapshot above via
`openapi-typescript`. After regenerating the backend snapshot, regenerate the frontend types the same
way — `cd Financial.Web && npm run generate-api-types` — and commit the result; a small handful of
frontend-only types with no backend counterpart (`SelectedNode`, `NodeType`, `InvestmentScope`) stay
hand-written above the aliases. `src/api/generated/__tests__/openapiFreshness.test.ts` (run by
`npm test`) fails if the committed generated file drifts from the snapshot, so forgetting this step is
caught in the same PR rather than at runtime. From there, `tsc -b` (part of `npm run build`, already in
the `web` CI job) is what actually tells you what to fix in the app: renaming or removing a field is a
type error at every call site that reads it, naming file:line.

Run the API locally (serves API only, expects the SPA dev server separately):
```
dotnet run --project Financial.Api
```
Dev config points `Investment:DataJsonFile` at `../../../../data/data-investment.json` and `CashFlow:DataJsonFile` at `../../../../data/dev/data-cashflow.json` (repo-root `data/`; never at `data/data-cashflow.json`, the live copy parity reads) and CORS allows `localhost:5173`/`5174`. Do not run against `.env` values or ports that overlap a live Docker deployment (default Docker port is 8080) — check `netstat` before smoke-testing locally.

### Financial.Web (React + TypeScript + Vite)

```
cd Financial.Web
npm install
npm run dev            # Vite dev server on 5173, proxies /api to localhost:5190 (API_PROXY_TARGET in .env overrides it)
npm run lint
npm run build           # tsc -b && vite build — run this (not just vitest) to catch type errors
npm test                 # vitest run
npm run test:watch
npm run test:coverage   # vitest run --coverage — same command the web CI job's coverage gate uses
npm run smoke-test      # Playwright @smoke specs (needs SMOKE_APP_URL: a published app on the test data, see e2e-environment.md)
npm run test:e2e        # every Playwright spec; add --headed, --ui or --debug to watch or step through one
npm run generate-api-types  # regenerate src/api/generated/openapi.ts from the OpenAPI snapshot; commit the result
```

`API_BASE_URL` is read from `.env` (non-`VITE_`-prefixed, so it's explicitly wired into `vite.config.ts` via `define`) and must always be a relative path in Docker/production (`/api/v1/financial`) — never empty, or the SPA fallback route returns HTML instead of JSON for API calls.

### Worktrees

A worktree made by plain `git worktree add` has only tracked files: no `node_modules`, no `.env` files and no `data/` JSON,
so web lint/test/build and running the app all fail there. Create and remove worktrees with the scripts instead (run from
the repo folder):

```powershell
./scripts/new-worktree.ps1 -Topic <topic> -Branch <branch>   # ../financial-wt-<topic> on <branch> off origin/main
./scripts/new-worktree.ps1 -Topic pr<n> -Branch review/pr<n> -StartPoint origin/<pr-branch>   # a runnable copy of an open PR
./scripts/delete-branches.ps1                                # after the PR merges: removes merged branches and their worktrees
./scripts/tidy-local.ps1                                     # switches to main, pulls, then runs delete-branches.ps1 (-WhatIf to preview)
```

`new-worktree.ps1` copies the gitignored local files listed in `.worktreeinclude` from the repo folder and runs `npm ci`
(`-SkipNpmInstall` only for backend- or docs-only work). Worktrees Claude Code creates itself (`claude -w`, a subagent's
`isolation: "worktree"`, desktop parallel sessions) copy the same `.worktreeinclude` files but do not run `npm ci`, so
run it there before any web check. Add a new gitignored file the app needs to `.worktreeinclude` (gitignore syntax) so
both routes pick it up. The data files are copies, so nothing the worktree's app saves
reaches the repo folder's data. To browse or smoke-test from the worktree, run its own API and SPA with the two commands
the script prints: they use ports that do not clash with the repo folder's 5190/5173 (defaults API 5191, SPA 5176;
`-ApiPort`/`-WebPort` to change), and the script sets `API_PROXY_TARGET` in the worktree's `Financial.Web/.env` so its
SPA talks to its own API.

### Docker

```
docker-compose up
```
Builds the React SPA and the API into a single image (`Dockerfile`), API serves both from port 8080. Volumes mount `./data` for the JSON files, so it serves the live `data/data-cashflow.json`: it is the user's local install, not a test environment. For local testing and browsing use `dotnet run --project Financial.Api` (Development, `data/dev/`) plus `npm run dev`.

The `Dockerfile`'s base images are pinned to exact patch tags (`dotnet/sdk`, `dotnet/aspnet`, `node`) so rebuilds reuse them; see README §Build caching. CI builds with a floating `10.0.x` SDK and never builds the image, so bump those tags in the same change that needs a newer .NET or Node version.

## CI

`.github/workflows/build.yml` runs only the jobs a change can affect: a `changes` job classifies the
diff with `.github/scripts/detect-changes.sh`, then `backend` (Windows, API build + all non-E2E, non-Live
tests with coverage), `web` (Ubuntu lint+test+build) and `web-e2e` (publishes the full app
against seeded test JSON and runs the Playwright smoke specs) run conditionally. Docs-only changes run
nothing; unknown paths or a missing base commit run everything, and every push to `main` always runs the
full pipeline. On pull requests `changes` also scans the added lines for test-hygiene violations
(`.github/scripts/test-hygiene.sh`: wall-clock reads, fixed delays, skipped or focused tests; exempt a line with
`// hygiene-allow: <reason>`). `ci-status` is the single required
check and passes when every job succeeded or was skipped. Rules and extension steps are in
`docs/ci-affected-pipeline.md`. A separate scheduled `nightly.yml` (never part of `ci-status`) runs mutation testing,
the full E2E suites, the live verifications and an acceptance-criteria traceability report, and opens one
`nightly-failure` issue when a blocking-class job fails; see the same document. PR titles are enforced as Conventional Commits
(`feat|fix|docs|chore|refactor|test|perf|ci|build`) by `semantic-pr.yml`.

## GIT Policy

**Commit (conventional format):**
```bash
git commit -m "short description

Detailed description if there are many files or changes"
```

**Always:**
- Branch per change; never commit to `main`.
- "Commit" means a local commit. Push only when the user asks.
- Work on a branch in the repo folder (`git fetch`, then `git switch -c <branch> origin/main`). Switching branches there for quick side work is fine as long as the two branches are not being worked on at the same time: check `git status` first and commit what belongs to the current branch before switching.
- Use a worktree outside the repo (`./scripts/new-worktree.ps1 -Topic <topic> -Branch <branch>`, see "Worktrees" above) only for parallel work, when another session or background agent is using the repo folder at the same time. Never switch branches in a checkout someone else is working in. Remove it with `./scripts/delete-branches.ps1` after its PR merges.
- Run `git branch --show-current` before any merge, fast-forward or reset.
- The user merges every PR (branch protection requires review). Wait for the user to confirm a merge before starting work that depends on it.

**Never:**
- Update git config
- Run destructive commands (force push, hard reset) without explicit request
- Skip hooks (--no-verify) unless requested
- Use `git commit --amend` unless explicitly safe
- Force push to main/master
- Use `git stash`; compare through a worktree or `git show` instead
- Approve your own PR, merge with `--admin`, or enable auto-merge

## Architecture invariants

These bind at every stage — discovery, design, implementation, review. Everything else is in the rule files below.

1. **Dependency direction.** Presentation → Application → Domain. Domain depends on nothing. Infrastructure implements interfaces declared by Domain or Application. Domain must never reference Infrastructure.

2. **Where code lives.**

   | Layer | Owns | Never contains |
   |---|---|---|
   | Domain | Entities, value objects, domain rules, domain events | Framework code, persistence, I/O |
   | Application | Use cases, services, commands/queries, DTOs, validators | Persistence implementation details |
   | Infrastructure | Repositories, storage, external APIs, file system access | Business logic |
   | Presentation | Controllers, endpoints, API contracts, UI | Business logic |

3. **Bounded contexts stay isolated.** Investment and CashFlow never reference each other; anything genuinely shared goes in `Financial.Shared.*`.

4. **Vertical slices only.** Every change ships as a complete working increment — implementation, configuration, tests and docs together. Never scaffolding, placeholders, or disconnected infrastructure.

5. **`main` is always deployable.** After every merge it builds, passes the required tests, and starts under `docker-compose up` with existing functionality intact.

6. **Right-sized, not over-engineered.** Single-user, self-hosted, one install per person. Follow the standards; don't build for scale that will never arrive.

## UI / UX invariants

These bind whenever a change affects `Financial.Web`, shared presentation
components, user-facing API error/validation contracts, or a user-visible
workflow.

1. **One React front end.** `Financial.Web` (React) is the only front end
   (ADR-002, `docs/decisions/ADR-002-remove-wpf-front-end.md`). Define,
   validate, and improve every user workflow there; do not plan or build a
   second client.

2. **Standards stack.** Use Microsoft Fluent 2 as the primary visual and
   component design system; WCAG 2.2 AA as the accessibility baseline where
   applicable; and Nielsen Norman Group usability heuristics to evaluate
   workflow quality. Product/domain decisions in `docs/ui/` override general
   design guidance. Accessibility, security, and confirmed product requirements
   override visual preference and screenshot references.

3. **Task-first financial UX.** Optimize for fast, accurate, low-friction
   single-user financial workflows. Preserve context, prevent accidental data
   loss, make loading/saving/errors visible, keep financial values and totals
   unambiguous, and support dense data views without sacrificing readability.

4. **No competing UI systems.** Reuse established React components, themes,
   tokens, and resource systems. Do not add Material, Bootstrap, Ant
   Design, Carbon, another UI framework, or another styling system without
   explicit approval and an ADR.

5. **Mandatory state design.** Every applicable user-facing change defines
   initial, loading, empty, validation, server-error, saving/progress, success,
   disabled, and unsaved-changes behavior. Do not implement only the happy path.

6. **Accessibility is implementation work.** UI changes must be keyboard
   operable, show visible focus, have accessible names and labels, avoid
   color-only meaning, support zoom/text scaling, and provide accessible
   equivalents for important charts and status information.

## Code comments policy (strict, high priority)

- Default rule: DO NOT ADD CODE COMMENTS.
- Allowed comments ONLY when ALL of these are true:
  - The comment explains a non-obvious WHY (hidden constraint, subtle invariant, workaround for a specific bug, behaviour that would surprise a reader).
  - The reason cannot be made obvious by renaming, extracting a method, or improving types.
- Forbidden comments:
  - Any comment that restates what the code does or how it works.
  - “Explain the logic” comments above or inside methods.
  - TODO/FIXME that just describes the current task (use commits/PRs instead).
- If logic needs explanation, refactor instead of commenting:
  - Better names
  - Smaller functions
  - Clearer structure and types
- When in doubt: NO COMMENT.
- This rule applies to:
  - All C#, TypeScript, SQL, config, and script files.
  - Inline comments, block comments, and XML/doc comments.
- Violating this rule will cause the code to be rejected in review. Comply strictly.

## Writing code (anti-bloat)

- Don’t add features, refactor, or introduce abstractions beyond what the task requires.
- Default to writing no comments. Only add one when the WHY is non-obvious:
  - a hidden constraint
  - a subtle invariant
  - a workaround for a specific bug
  - behaviour that would surprise a reader
- Don’t explain WHAT the code does. Well-named identifiers already do that.
- Don’t reference the current task, fix, or callers in comments; those belong in the PR description.

## Rule files

Mandatory, not advisory. Read the file for the stage you are in **before producing output** — do not work from memory of it.

| When you are… | Read |
|---|---|
| Writing a PRD, spec or plan; deciding where a feature goes or how to slice it | `docs/rules/design.md` |
| Writing or changing any source file | `docs/rules/implementation.md` |
| Writing or changing tests | `testing-guide-Financial` skill, then `docs/rules/implementation.md` §Tests |
| Finishing a change | `docs/rules/implementation.md` §Definition of Done |
| Designing, changing, reviewing, or refactoring any user-facing UI/workflow | `docs/rules/ui.md`, then the relevant documents in `docs/ui/`; use the `fluent-ui` skill for significant UI work |
| Finishing a UI-affecting change | Every item in `docs/ui/review-checklist.md` against each touched view/component (not only the items tied to the change's original trigger — see `docs/rules/ui.md` §Scope of compliance), then `docs/rules/implementation.md` §Definition of Done |

`.claude/agents/architecture-reviewer.md` reviews every change against these files. `.claude/agents/ui-reviewer.md` reviews every UI-affecting change against `docs/rules/ui.md` and `docs/ui/*.md` in full — not only the rule that motivated the change.

## Compact Instructions

When compacting context, always preserve:

- The user's original requirements and acceptance criteria.
- Current implementation status.
- Important technical decisions and their rationale.
- Files changed and their responsibilities.
- API contracts, data structures and important code snippets.
- Test results, including failures that remain unresolved.
- Outstanding questions and next steps.

Never:
- Mark unfinished work as completed.
- Replace explicit requirements with assumptions.
- Forget rejected approaches if they explain an important constraint.
- Remove information needed to continue the implementation.

Prioritise task continuity over conversation history.