# Project

Personal financial management tool consolidating investment transactions (Brazil + UK brokers) and household cash flow (income, expenses, bank/card balances, savings reserve, recurring bills). Single-user, self-hosted — not built to scale to multiple tenants. See `context.md` for full domain/feature context and `README.md` for setup, configuration, storage providers, and deploy tooling.

## Solution layout

The solution (`Financial.slnx`) is organized as two DDD bounded contexts plus shared/presentation layers, each split into Domain → Application → Infrastructure. Project folders sit flat at the repo root (no `DDD/`/`Presentation/` grouping folders):

```
Financial.Investment.{Domain,Application,Infrastructure}   Investment bounded context
Financial.CashFlow.{Domain,Application,Infrastructure}     CashFlow bounded context
Financial.Shared.Abstractions                               Interfaces and basic types shared by both contexts (storage, currency, telemetry)
Financial.Shared.Infrastructure                             JSON/Google Drive storage primitives shared by both contexts
Financial.Api                                                ASP.NET Core, serves REST API + hosts the built SPA
Financial.Web                                                React + TypeScript SPA, separate from the .slnx
Integrations/       Frankfurter, GoogleCalendar, GoogleCore, GoogleDrive, GoogleSheets, Observability, WebPageParser (vendor SDKs, no bounded-context types)
Tools/              CashFlowSpreadsheetImport, ImportGoogleSpreadSheets, InvestmentBalanceHoldingMigration, InvestmentDataQualityReport, InvestmentSpreadsheetImport
Tests/              One test project per Domain/Application/Infrastructure/Presentation project
observability/      Containers that collect and show traces, metrics and logs (configuration only); described in its README.md
```

Dependency direction is strict: Domain has no dependencies; Application depends on Domain; Infrastructure depends on Application; Presentation (Api) composes both bounded contexts' Application + Infrastructure. Each layer registers itself into DI via an `Add<Context><Layer>()` extension method (e.g. `AddFinancialCashFlowApplication`, `AddFinancialInfrastructure`) called from `Financial.Api/Program.cs`. The `.claude/agents/architecture-reviewer.md` agent enforces Clean Architecture/DDD/SOLID on every change — expect layer-violation pushback if a Domain or Application project reaches into Infrastructure.

`Financial.Api` both serves the JSON API under `/api/v1/financial` and hosts the compiled React SPA from `wwwroot` (`MapFallbackToFile("index.html")`), so in production there is a single deployed process. `Financial.Web` (React) is the only front end and talks to the backend solely through this API.

## Persistence model

Both bounded contexts read/write a single JSON document each (`data-investment.json` for Investment, `data-cashflow.json` for CashFlow), via `Financial.Shared.Infrastructure`; exchange rates are kept in a third file, `data-fx-rates.json`. Storage provider is `LocalJson` or `GoogleDriveJson` (any other value stops the app at startup), selected per file via config (`Investment:Repository:Provider` / `CashFlow:Repository:Provider` / `FxRates:Repository:Provider`). **The JSON file is loaded once at process startup** — after any migration or manual edit to the data file, the app/API process must be restarted (not just re-queried) for changes to take effect. Real data files (`data/data-investment.json`, `data/data-cashflow.json`) are gitignored; only `*.example.json` templates are tracked. Never run import/migration tools against the live data file — verify against a temp copy first.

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

Coverage is collected on every CI run and gated: a job fails when line coverage is below 90% or when line or
branch coverage drops more than 0.5 points below its entry in `coverage-baseline.json` (refreshed only with
`.github/scripts/coverage-baseline.ps1`, never by hand). Reproduce locally with
`dotnet test --settings coverlet.runsettings --results-directory TestResults`. Details (collector, exclusions,
PR comment, ratchet): `docs/ci-affected-pipeline.md` §Safeguards.

The public API's shape is pinned by `Tests/Financial.Api.Tests/Contract/openapi-v1.snapshot.json`
(`OpenApiContractTests`); controllers return Application DTOs directly, so reshaping one is a wire-format change.
`Financial.Web/src/api/types.ts` aliases the generated `src/api/generated/openapi.ts`. When an API change is
intended, regenerate both and commit the result:

```powershell
$env:UPDATE_OPENAPI_SNAPSHOT=1; dotnet test Tests/Financial.Api.Tests; Remove-Item Env:\UPDATE_OPENAPI_SNAPSHOT
cd Financial.Web; npm run generate-api-types
```

The `Remove-Item` matters: left set, every later run silently rewrites the snapshot instead of checking it.
Details (numeric schema transformer, freshness test, hand-written types, bash form):
`.claude/skills/testing-guide-Financial/artifacts/api-contract-snapshot.md`.

Run the API locally (serves API only, expects the SPA dev server separately):
```
dotnet run --project Financial.Api
```
Dev config points `Investment:DataJsonFile` at `../../../../data/data-investment.json` and `CashFlow:DataJsonFile` at `../../../../data/dev/data-cashflow.json` (repo-root `data/`; never at `data/data-cashflow.json`, the live copy parity reads) and CORS allows `localhost:5173`/`5174`. Do not run against `.env` values or ports that overlap the live install (8080) or the compose test container (8081) — check `netstat` before smoke-testing locally.

### Financial.Web (React + TypeScript + Vite)

```
cd Financial.Web
npm install
npm run dev            # Vite dev server on 5173, proxies /api to localhost:5190 (API_PROXY_TARGET in .env overrides it)
npm run lint
npm run build           # tsc -b && vite build — run this (not just vitest) to catch type errors
npm test                 # vitest run
npm run test:watch
npm run test:coverage   # vitest run --coverage — the whole suite in one run; CI gets the same figures from three shards merged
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
E:/dev/scripts/delete-branches.ps1                           # after the PR merges and its session is closed: removes merged branches and their worktrees
E:/dev/scripts/tidy-local.ps1                                # switches to main, pulls, then runs delete-branches.ps1 (-WhatIf to preview)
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

Windows can't delete a worktree folder while a session, dev server or terminal is open in it, even when the session is
idle or the folder is empty. Close those first, then run `delete-branches.ps1`, which skips folders in use. Never empty or
`git worktree remove` a folder whose session is still open. Steps:
`.claude/skills/multi-session-implementation/references/cleanup.md`.

### Docker

```
docker-compose up
```
Builds the React SPA and the API into a single image (`Dockerfile`), published on `http://localhost:8081` (this machine only) so the user can test a branch beside the deployed install on 8080; pass `--build` to run the current code. Volumes mount `./data` for the JSON files, so it saves to the user's `data/data-cashflow.json` and `data/data-investment.json`: it is the user's own test container, not one for automated checks. It sends traces, metrics and logs labelled `development` to the shared observability stack (`observability/README.md`; keep that file in step with any change in `observability/`). For local testing and browsing use `dotnet run --project Financial.Api` (Development, `data/dev/`) plus `npm run dev`.

The `Dockerfile`'s base images are pinned to exact patch tags (`dotnet/sdk`, `dotnet/aspnet`, `node`) so rebuilds reuse them; see README §Build caching. CI builds with a floating `10.0.x` SDK and builds the image only for the Trivy scan, so bump those tags in the same change that needs a newer .NET or Node version.

## CI

`.github/workflows/build.yml` runs only the jobs a change can affect: a `changes` job classifies the
diff with `.github/scripts/detect-changes.sh`, then `backend` (Windows, API build + all non-E2E, non-Live
tests with coverage), `web-tests` (Ubuntu, the Vitest suite with coverage in three shards, lint in the
first), `web` (merges the shards' coverage, gate, build) and `web-e2e` (publishes the full app
against seeded test JSON and runs the Playwright smoke specs) run conditionally, while `ci-scripts`
self-tests the CI scripts on every run. Docs-only changes run nothing else; unknown paths or a missing base commit run everything, and every push to `main` always runs the
full pipeline. On pull requests `changes` also scans the added lines for test-hygiene violations
(`.github/scripts/test-hygiene.sh`: wall-clock reads, fixed delays, skipped or focused tests; exempt a line with
`// hygiene-allow: <reason>`). `ci-status` is the single required
check and passes when every job succeeded or was skipped. Rules and extension steps are in
`docs/ci-affected-pipeline.md`. A separate scheduled `nightly.yml` (never part of `ci-status`) runs mutation testing,
the full E2E suites, the live verifications and an acceptance-criteria traceability report, and opens one
`nightly-failure` issue when a blocking-class job fails; see the same document. PR titles are enforced as Conventional Commits
(`feat|fix|docs|chore|refactor|test|perf|ci|build`) by `semantic-pr.yml`. `security.yml` (PRs, pushes to `main`, weekly)
runs CodeQL, the NuGet/npm audits, Gitleaks over the full history and Trivy on the built image, failing on High/Critical
with `security-status` as its single check; suppressions need a written reason (same document, §Security scanning).

## GIT Policy

**Commit (conventional format):**
```bash
git commit -m "short description

Detailed description if there are many files or changes"
```

**Always:**
- Branch per change; never commit to `main`.
- "Commit" means a local commit. Push only when the user asks.
- Before every push, small fixes and docs included, run `/code-review` and then `/simplify` with the Skill tool on the branch diff, and re-run the checks their fixes touch. A hand-made review replaces neither.
- Work on a branch in the repo folder (`git fetch`, then `git switch -c <branch> origin/main`). Switching branches there for quick side work is fine as long as the two branches are not being worked on at the same time: check `git status` first and commit what belongs to the current branch before switching.
- Use a worktree outside the repo (`./scripts/new-worktree.ps1 -Topic <topic> -Branch <branch>`, see "Worktrees" above) only for parallel work, when another session or background agent is using the repo folder at the same time. Never switch branches in a checkout someone else is working in: check for other sessions there, not only `git status`. Remove it after its PR merges as described in "Worktrees" above.
- Run `git branch --show-current` before any merge, fast-forward or reset.
- The user merges every PR (branch protection requires review). Wait for the user to confirm a merge before starting work that depends on it.

**Never:**
- Update git config
- Run destructive commands (force push, hard reset) without explicit request
- Skip hooks (--no-verify) unless requested
- Use `git commit --amend` unless explicitly safe
- Force push to main/master
- Merge `main` into a PR branch (the user rebase-merges): rebase its own commits on `origin/main`, and ask before the `--force-with-lease` push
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