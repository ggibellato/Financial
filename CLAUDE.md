# Project

Personal tool to follow investments (Brazil + UK brokers) and household cash flow. One household, self-hosted: one admin, and a viewer who can only read.

| Look in | For |
|---|---|
| `context.md` | What the app is for, service level objectives |
| `docs/baseline/` | How the system is built today; business rules in `09-domain-investment.md` and `10-domain-cashflow.md` |
| `README.md`, `docs/google-setup.md` | Running and configuring the app |
| `docs/baseline/12-deployment.md` | Docker, deploy, data migrations, import tools |
| `infra/production/README.md`, `docs/emergency.md` | The installed app: sign-in, public address, people; what to do when something goes wrong |
| `docs/technical/` | Design records: ADRs (`adr/`), PRDs with their feature specs (`prd/`), Spec Kit specs (`specs/`) |
| `docs/ci-affected-pipeline.md` | CI, coverage gates, nightly run, security scans |
| `docs/pending/pending-work.md` | The one list of open work: how a session takes an item and closes it |

## Which document is right

1. The code and its tests show what the app does. `docs/baseline/` describes it.
2. A PRD or spec that is being built is the plan for that work.
3. **A finished PRD or spec is frozen history**: use it only to learn why something was decided. Never build from it or edit it, except for the dated note described in `docs/technical/prd/README.md`, which also lists the statuses. A later change goes in `docs/baseline/`.
4. When a document and the code disagree, say so; don't change the code to match the document.

## Solution layout

All source sits under `src/`: back end, front end and tests. `src/Financial.slnx` holds every project except `Financial.Web`.

```
src/
  Financial.Investment.{Domain,Application,Infrastructure}   Investment bounded context
  Financial.CashFlow.{Domain,Application,Infrastructure}     CashFlow bounded context
  Financial.Shared.Abstractions    Interfaces and basic types shared by both (storage, currency, telemetry)
  Financial.Shared.Infrastructure  JSON and remote storage shared by both
  Financial.Api                    ASP.NET Core: REST API under /api/v1/financial, and the built SPA from wwwroot
  Financial.Web                    React + TypeScript SPA, the only front end; uses only the API
  Integrations/                    One project per vendor (Google, Frankfurter, scraping, Observability); no bounded-context types
  Tools/                           Import, migration and report programs, not deployed
  Tests/                           One test project per project, plus the architecture rules
infra/                             Compose files: production/ (the installed app, port 8480), test/ (port 8081) and observability/ (traces, metrics, logs); keep their README.md files in step with any change there
```

Each layer registers itself with an `Add<Context><Layer>()` extension method called from `src/Financial.Api/Program.cs`.

## Live data (strict, highest priority)

**Changing live data is unacceptable.** Never add, change or remove anything in it, however small, unless the user asked for that exact change or gave permission for it first.

- Live data is everything the installed app uses: the app on port 8480, its files on Google Drive and in `E:\apps\financial`, and the "Financial Backups" folder on Drive. The files in `data/` are test data.
- **Do not call the installed app's API without permission, not even with GET.** Some GETs save. The deploy script's `/health` check is the only exception.
- To test or compare, use a copy of the data and a local app on its own port. To compare with production, ask first, and say which addresses you will call and what the code behind each one saves.
- If live data was changed by mistake, stop and tell the user at once: what changed, how, and how to undo it. Undo nothing without permission.

## Data files

- `data-investment.json`, `data-cashflow.json` and `data-fx-rates.json`, stored as `LocalJson` or `GoogleDriveJson` per file (`<Section>:Repository:Provider`).
- **Each file is loaded once, at startup.** After a migration or a manual edit, restart the API.
- `data/` holds test data, not production. The user sometimes puts a copy of production there to check a migration, try out values or look into an issue. Git ignores its files, except `*.example.json`.
- **Never run import or migration tools against live data or the files in `data/`.** Work on a temp copy.
- `dotnet run` and the compose test container save to the same files in `data/`. Don't run both at once: each keeps the data in memory and overwrites the other's changes. For an automated check in the repo folder, copy the three files to a temp folder and add `-- --Investment:DataJsonFile=<copy> --CashFlow:DataJsonFile=<copy> --FxRates:DataJsonFile=<copy>` (absolute paths) to `dotnet run`.
- Port 8480 is the live install and 8081 the user's compose test container. Check `netstat` before a local smoke test, and don't run on those ports.

## Common commands

### .NET

```
dotnet build src/Financial.slnx --configuration Release
dotnet test src/Financial.slnx                          # all test projects
dotnet test src/Tests/Financial.CashFlow.Domain.Tests   # one project
dotnet test src/Financial.slnx --filter "FullyQualifiedName~ExpenseTests.Should_Reject_Negative_Value"
dotnet test src/Financial.slnx --filter "Category=Unit"   # Unit | Integration | Live (Live hits real sites, never on a PR)
dotnet test src/Financial.slnx --settings coverlet.runsettings --results-directory TestResults   # with coverage
dotnet run --project src/Financial.Api                  # API only, http://localhost:5190
```

Tests use **xUnit** + **FluentAssertions**. CI fails when line coverage is below 90%, or when line or branch coverage drops more than 0.5 points below `coverage-baseline.json`. Refresh that file only with `.github/scripts/coverage-baseline.ps1`, never by hand.

**API contract.** Controllers return Application DTOs, so reshaping one changes the wire format. `openapi-v1.snapshot.json` pins it and `src/Financial.Web/src/api/generated/openapi.ts` is generated from it. After an intended API change, regenerate both and commit them:

```powershell
$env:UPDATE_OPENAPI_SNAPSHOT=1; dotnet test src/Tests/Financial.Api.Tests; Remove-Item Env:\UPDATE_OPENAPI_SNAPSHOT
cd src/Financial.Web; npm run generate-api-types
```

The `Remove-Item` matters: left set, every later run rewrites the snapshot instead of checking it. Details: `.claude/skills/testing-guide-Financial/artifacts/api-contract-snapshot.md`.

### Financial.Web

```
cd src/Financial.Web
npm install
npm run dev             # http://localhost:5173, sends /api to localhost:5190 (API_PROXY_TARGET in .env overrides it)
npm run lint
npm run build           # tsc -b && vite build: run it, not only vitest, to catch type errors
npm test                # vitest run; also test:watch and test:coverage
npm run smoke-test      # Playwright @smoke specs; needs SMOKE_APP_URL (see the testing guide's e2e-environment.md)
npm run test:e2e        # every Playwright spec; add --headed, --ui or --debug
```

`API_BASE_URL` (in `.env`, wired in by `vite.config.ts`) must be a relative path in Docker and production (`/api/v1/financial`), never empty: otherwise API calls get HTML instead of JSON.

### Worktrees

A plain `git worktree add` lacks `node_modules`, `.env` and the data files, so the web checks and the app fail there. Use the scripts, from the repo folder:

```powershell
./scripts/new-worktree.ps1 -Topic <topic> -Branch <branch>   # ../financial-wt-<topic> on <branch> off origin/main
./scripts/new-worktree.ps1 -Topic pr<n> -Branch review/pr<n> -StartPoint origin/<pr-branch>   # a runnable copy of an open PR
E:/dev/scripts/delete-branches.ps1   # after the PR merges and its session is closed: removes merged branches and their worktrees
E:/dev/scripts/tidy-local.ps1        # switches to main, pulls, then runs delete-branches.ps1 (-WhatIf to preview)
```

- The script copies the ignored files listed in `.worktreeinclude` and runs `npm ci` (`-SkipNpmInstall` only for backend or docs work). Add any new ignored file the app needs to `.worktreeinclude`.
- Worktrees Claude Code creates itself (`claude -w`, a subagent's `isolation: "worktree"`, desktop parallel sessions) copy those files too, but run `npm ci` there yourself before any web check.
- The data files are copies: nothing saved in a worktree reaches the repo folder. Run its API and SPA with the two commands the script prints. They use their own ports (5191 and 5176; `-ApiPort`/`-WebPort` to change), and the script sets `API_PROXY_TARGET` in the worktree's `src/Financial.Web/.env` so its SPA talks to its own API.
- Windows can't delete a folder while a session, dev server or terminal is open in it, even an idle one. Close those first, then run `delete-branches.ps1`, which skips folders in use. Never empty or `git worktree remove` a folder whose session is still open. Steps: `.claude/skills/multi-session-implementation/references/cleanup.md`.

### Docker

`docker compose -f infra/test/docker-compose.yml up --build` starts the user's own test container on `http://localhost:8081`. It saves to the user's files in `data/`, so never use it for automated checks: use `dotnet run` on copies (§Data files) and `npm run dev`. The `Dockerfile`'s base images are pinned: update their tags in the same change that needs a newer .NET or Node (`docs/baseline/12-deployment.md` §Build caching).

## CI

- A pull request runs only the jobs its changes can affect; a push to `main` runs everything. `ci-status` is the required check.
- Added lines are scanned for wall-clock reads, fixed delays and skipped or focused tests. Exempt a line with `// hygiene-allow: <reason>`.
- PR titles follow Conventional Commits: `feat|fix|docs|chore|refactor|test|perf|ci|build`.
- `security.yml` fails on High or Critical findings; suppressing one needs a written reason.
- Rules, nightly run and how to extend it: `docs/ci-affected-pipeline.md`.

## GIT Policy

Commit messages use the conventional format: a short description, and a longer one below when there are many files or changes.

**Always:**
- Branch per change; never commit to `main`.
- "Commit" means a local commit. Push only when the user asks.
- Before every push, small fixes and docs included, run `/code-review` and then `/simplify` with the Skill tool on the branch diff, and re-run the checks their fixes touch. A hand-made review replaces neither.
- Work on a branch in the repo folder (`git fetch`, then `git switch -c <branch> origin/main`). Switching there for quick side work is fine when the two branches are not worked on at the same time: check `git status` and commit what belongs to the current branch first.
- Use a worktree outside the repo only for parallel work, when another session or background agent uses the repo folder at the same time. Never switch branches in a checkout someone else is working in: check for other sessions there, not only `git status`. Remove the worktree after its PR merges.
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

5. **`main` is always deployable.** After every merge it builds, passes the required tests, and starts with `docker compose -f infra/test/docker-compose.yml up` with existing functionality intact.

6. **Right-sized, not over-engineered.** One household, self-hosted, one install. Follow the standards; don't build for scale that will never arrive.

## UI / UX invariants

These bind whenever a change affects `Financial.Web`, shared presentation
components, user-facing API error/validation contracts, or a user-visible
workflow.

1. **One React front end.** `Financial.Web` (React) is the only front end
   (ADR-002, `docs/technical/adr/ADR-002-remove-wpf-front-end.md`). Define,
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

**Default: do not add code comments.** It applies to every C#, TypeScript, SQL, config and script file, and to inline, block and XML/doc comments. Breaking it gets the code rejected in review.

- A comment is allowed only when it explains a non-obvious WHY (a hidden constraint, a subtle invariant, a workaround for a specific bug, behaviour that would surprise a reader) **and** renaming, extracting a method or better types cannot make it obvious.
- Never write a comment that says what the code does or how it works, or a TODO/FIXME that describes the current task. References to the task, fix or callers belong in the PR description.
- If logic needs explaining, refactor: better names, smaller functions, clearer structure and types.
- When in doubt: no comment.

## Writing code (anti-bloat)

Don't add features, refactor or introduce abstractions beyond what the task requires.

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