# CI: affected-only pipeline

`.github/workflows/build.yml` runs only the jobs a pull request can affect. The mapping from paths to
jobs lives in one place, `.github/scripts/detect-changes.sh`; the workflow just consumes its outputs.

Every push to `main` (i.e. every merge) runs the full pipeline regardless of the diff: `main` must
always be deployable, and the merge commit is what gets deployed.

## Path groups

The repo keeps its flat layout. These are the groups the detection script recognises, in the order it
checks them (first match wins):

| Group | Paths | Why it is its own group |
|---|---|---|
| Docs | `docs/`, `dev-util/`, `.claude/`, `.specify/`, `LICENSE`, `.gitignore`, `.editorconfig`, `.dockerignore`, `.worktreeinclude`, and `*.md` outside the source directories below | Nothing here reaches a build. A Markdown file inside `Financial.*`, `Tests/`, `Tools/` or `Integrations/` follows that directory's rule |
| Contract (server side) | `Financial.Api/`, `Tests/Financial.Api.Tests/` (includes the OpenAPI snapshot) | The HTTP surface `Financial.Web` is compiled against |
| Contract (DTOs) | `Financial.*.Application/DTOs/` | Wire format the SPA is compiled against |
| Contract (client side) | `Financial.Web/src/api/` | Hand-written TypeScript mirror of the DTOs (`types.ts`, client) |
| Web | `Financial.Web/` | React SPA; nothing else depends on it |
| Backend core | `Financial.*.Domain/`, `Financial.*.Application/`, `Financial.*.Infrastructure/`, `Financial.Shared.*/`, `Integrations/`, `Tools/`, `Tests/`, `coverlet.runsettings` | Shared libraries the API hosts |
| Infra | `.github/`, `Dockerfile*`, `docker-compose*`, `Financial.slnx`, `global.json`, `nuget.config`, `Directory.*`, `scripts/`, `deploy/`, `data/` | Build/deploy plumbing and data templates; can affect anything |
| Unclassified | anything else | Treated as Infra (fail-safe) |

## Affected rules

| Change in… | backend | web | web-e2e |
|---|:-:|:-:|:-:|
| Docs | – | – | – |
| Contract (server side) | ✔ | ✔ | ✔ |
| Contract (DTOs) | ✔ | ✔ | ✔ |
| Contract (client side) | – | ✔ | ✔ |
| Web | – | ✔ | ✔ |
| Backend core | ✔ | – | ✔ |
| Infra / unclassified / no base commit / diff failure | ✔ | ✔ | ✔ |
| Any push to `main` | ✔ | ✔ | ✔ |

Jobs:

- **ci-scripts** (Ubuntu) — the self-tests of the PowerShell CI scripts (coverage gate, diff coverage, exclusion guard, baseline reminder, mutation score, test results summary, AC traceability, nightly issue) and of the parity toolkit, about 50 s. It runs on every run, in parallel with `changes` so it no longer delays the jobs after change detection, and `ci-status` needs it. The two self-tests `changes` depends on itself (the classifier and the test-hygiene scanner, about 1 s) stay in `changes`.
- **backend** (Windows) — builds `Financial.Api` and runs every `Tests/*.Tests.csproj` listed in `Financial.slnx` (so `Financial.Architecture.Tests` run here, and only here), with coverage and a blocking 90% coverage gate (see `CLAUDE.md`). The run filters out `Category=E2E` and `Category=Live`: every test class declares a `Category` trait (`Unit`, `Integration`, `Live`, `E2E`, `Smoke`), enforced by `CategoryTraitCoverageTests`, and `Live` tests (real web-parser sites) never run on a PR.
- **web** (Ubuntu) — `npm run lint`, `npm run test:coverage`, `npm run build`, with the same blocking coverage gate as `backend`.
- **coverage-comment** (Ubuntu) — posts one combined sticky PR comment: per project the line and branch coverage, the delta against `coverage-baseline.json`, the diff coverage, the job verdict, a warning when the PR changes the baseline file, and a link to the run's coverage-report artifacts. Each job's reports include a Cobertura file (`coverage-report-*` artifacts) for the diff-coverage stage. Not in `ci-status`'s `needs`, so a failure here (e.g. the comment action itself erroring) never blocks merge.
- **web-e2e** (Ubuntu) — publishes the API with the built SPA and runs the `@playwright/test` `@smoke` specs (`npm run smoke-test`; `playwright-report/` and `test-results/` are uploaded as `web-e2e-artifacts` on failure). The suite refuses to start unless `SMOKE_APP_URL` is set and the app reports the `E2E-TEST-DATA` sentinel category. Runs whenever either side of the HTTP boundary changed, starting right after `changes` in parallel with `backend` and `web`: it builds and publishes its own app, so it does not wait for them, and when they fail `ci-status` still fails (the E2E run costs about 2 runner minutes then).
- **ci-status** — always runs; the only check branch protection should require. Passes when every job succeeded or was skipped by `changes`; fails if change detection failed or any job failed/was cancelled — including a red coverage gate, since that now fails its job.

Security-relevant configuration (`Financial.Api/appsettings*.json`, `Program.cs`, auth/CORS setup) sits under `Financial.Api/` and therefore hits the Contract rule; `Dockerfile`, compose files and anything under `deploy/` hit Infra and run everything.

## Safeguards

- `.github/scripts/detect-changes.test.sh` pins which jobs each kind of path triggers. It sources the classifier and runs as the first step of the `changes` job, so a rule mistake that would silently skip jobs fails `changes` and `ci-status`.
- `.github/scripts/test-hygiene.sh` runs in `changes` on pull requests and scans only the lines the change adds (`git diff -U0`) for `DateTime.Now/Today/UtcNow` in tests or in any `Financial.*` production file (the permanent `ProductionClockReadsTests` architecture test also checks every compiled backend assembly and allows `TimeProvider.System` only in `DependencyInjection` registrations and `DebouncedJsonStorage`), `Task.Delay(`/`Thread.Sleep(`/`Skip =` in `Tests/`, and `.only(`/`.skip(`/`waitForTimeout(` in the web sources (`new Date()` in a web test with no fake clock is a warning). Legacy violations on unchanged lines are never reported. Append `// hygiene-allow: <reason>` to exempt one line; the reason is mandatory and exemptions are listed in the job summary. `.github/scripts/test-hygiene.test.sh` pins every rule against a throwaway repository and runs in `changes` first. ESLint backs it up in `npm run lint`: `vitest/no-focused-tests` and `vitest/no-disabled-tests` on web test files, and the `eslint-plugin-playwright` recommended rules on `Financial.Web/tests/e2e/**`. Run it locally with `bash .github/scripts/test-hygiene.test.sh`, or scan a branch with `bash .github/scripts/test-hygiene.sh main HEAD`.
- **Coverage collection and gate.** `coverlet.runsettings` declares the `XPlat code coverage` collector, so passing `--settings` is what turns collection on (there is no `--collect` argument anywhere); reproduce it locally with `dotnet test --settings coverlet.runsettings --results-directory TestResults`. Its `<Exclude>` keeps the figure meaningful by dropping non-app assemblies (test fixtures, vendor wrappers, rarely-run migration and diagnostic tools; rationale in the file's comments), and `backend`'s `Publish coverage summary` step aggregates every remaining assembly (`-assemblyfilters:+*`). `web` runs `reportgenerator` over the `lcov` report vitest also produces (`Financial.Web/vite.config.ts`, whose `coverage.exclude` drops `src/test/**` and `src/test-utils/**`), so both jobs' gates read the same `Summary.json` shape. Both jobs share `.github/actions/coverage-gate`: it shows line and branch coverage behind a traffic-light icon (green ≥90%, yellow ≥85%, amber ≥80%, red below; a visual cue only) and fails the job when line coverage is below 90%, which fails `ci-status` and blocks merge. Each job also publishes its table to the run's step summary.
- **Coverage ratchet.** `coverage-baseline.json` (repo root) holds each job's line and branch coverage. `.github/scripts/coverage-gate.ps1`, called by the `coverage-gate` action, fails a job when line or branch coverage is more than 0.5 points below its baseline entry (`backend`, `web`), on top of the 90% line floor, and fails closed (`coverage-baseline.json missing or invalid`) when the file, the job's entry or the report's branch figure is missing. `.github/scripts/coverage-gate.test.ps1` pins every branch of that logic and runs in `changes`. The numbers are the `summary.linecoverage`/`summary.branchcoverage` figures of each job's reportgenerator `Summary.json` (one decimal). A job skipped by `changes` skips its ratchet.
- **Diff coverage (advisory).** On pull requests the `coverage-comment` job runs `.github/scripts/diff-coverage.ps1` over each job's Cobertura report and the `git diff -U0` against the merge base, and shows the covered/total changed lines and branches (Diff line, Diff branch). It counts only changed `.cs`/`.ts`/`.tsx` files under `Financial.*.Domain`, `Financial.*.Application`, `Financial.Api` and `Financial.Web/src/{hooks,utils,components,pages}`; the thresholds are 80% of lines and 70% of branches. Changed C# `const` declaration lines are left out, since the report lists them as uncovered although they hold no code. `diff-cover` was not used: it counts partially covered branch lines, not covered/total branches, and cannot read the web report. A missing merge base or report shows `not computed` and never blocks. `diff-coverage.test.ps1` pins the logic and runs in `changes`.
- **Diff coverage stays advisory.** The observation window closed on 2026-11-23: of about 450 PRs merged from 2026-10-06 to 2026-11-22, 8 were flagged and at least half of those were false positives, against the 10% that blocking needed. Every flag came from a change of 6 branches or fewer, so a minimum-size rule would never block either. `DIFF_COVERAGE_BLOCKING` stays `false`.
- **Exclusion guard.** On pull requests the ``coverage-comment`` job runs ``.github/scripts/coverage-exclusions.ps1``, which compares the ``<Exclude>`` patterns in ``coverlet.runsettings`` and the ``coverage.exclude`` entries in ``Financial.Web/vite.config.ts`` between the merge base and the head, and puts a ``⚠ Coverage exclusions added: ...`` line in the comment when the PR adds any. It is advisory: removing a pattern is silent, and nothing fails. ``coverage-exclusions.test.ps1`` pins it and runs in ``changes``.
- **Updating the baseline.** Never by hand: download the two `coverage-report-*` artifacts of a green `main` run and run `pwsh .github/scripts/coverage-baseline.ps1 -Backend <Summary.json> -Web <Summary.json>`, then commit the file in its own PR. Raise it when coverage has genuinely improved; lowering it needs a stated reason in the PR.
- **Baseline reminder.** After a push to ``main`` the ``baseline-reminder`` job (not in ``ci-status``'s ``needs``) runs ``.github/scripts/baseline-reminder.ps1`` over the line and branch deltas the two jobs publish. When any is more than 0.5 above ``coverage-baseline.json`` it comments on the merged PR, naming the figures and the command to raise the baseline. It is raise-only and never edits the file; it stays silent when nothing rose, when a job was skipped, or when the commit has no PR. ``baseline-reminder.test.ps1`` runs in ``changes``.
- A path no rule recognises runs everything, and the step summary names it — add a rule rather than living with the full run.
- No base commit (first push, force-push that orphaned `github.event.before`) or a failing `git diff` runs everything.
- The `changes` job uses the merge-base with the PR base, so a stale branch is diffed against the commit it forked from, not the current `main` tip.
- Skipped jobs are still reported on the PR as *skipped*; required-check status comes from `ci-status` alone, so a skipped job can never leave a PR stuck on "expected" checks.

## Branch protection

Replace the three per-job required checks with the gate:

```bash
gh api -X PATCH repos/ggibellato/Financial/branches/main/protection/required_status_checks \
  --input - <<'EOF'
{ "strict": true, "contexts": ["ci-status", "semantic-pr"] }
EOF
```

Do this after the workflow is merged, otherwise PRs opened before the merge will wait on a check that never reports.

## Merge-gate bypass

`main` is protected: `ci-status` and `semantic-pr` are required, and one approving review is needed.
`enforce_admins` is deliberately `false`. This is a single-owner repository and administrator
override is the escape hatch for an emergency (for example, a broken `ci-status` that blocks its own
fix). Any administrator merge on a red build must be followed by a fix PR that restores green; do
not leave `main` red.

## Nightly pipeline

`.github/workflows/nightly.yml` runs on a cron (03:17 UTC, off the hour because GitHub delays or drops scheduled runs at :00) and on `workflow_dispatch`. It is **not** a required check and is not in `ci-status`'s `needs`; it only reports. Scheduled workflows run from the default branch, so use `workflow_dispatch` on a branch to try a change.

- **stryker-dotnet** (`windows-latest`, one matrix entry per production project the mutation review covered: both Domains, both Applications, both Infrastructures, `Shared.Abstractions`, `Shared.Infrastructure` and `Api`) — runs Stryker.NET (`.config/dotnet-tools.json`, config `.config/stryker-config.json`) from the production project's folder against its own test project only (`--test-project`; from the repository root Stryker scans `Financial.slnx` and tests every mutant against every test project that references the assembly, about 15 times slower), excluding `Category=Live` and `Category=E2E`. The config's `ignore-methods` skips `ArgumentNullException.ThrowIfNull` calls: method-argument null guards are not tested (testing guide), so their mutants would only count as survivors. An entry can add another test project (`also-tested-by`: `Investment.Application` is also tested from `Financial.Investment.Infrastructure.Tests`) and a `mutate` filter (`!**/DependencyInjection/**`: DI registrations are proven by the `Financial.Api.Tests` host tests, not the project's own). Each entry passes its own `--break-at`. `.github/scripts/mutation-score.ps1` turns the JSON report into a score (Killed + Timeout over Killed + Timeout + Survived + NoCoverage; Ignored, CompileError and RuntimeError are excluded) in the step summary, and the HTML and JSON reports are uploaded as `stryker-dotnet-<name>`. Reproduce one entry locally with `pwsh scripts/stryker.ps1 -Target <name>` (plus `-AlsoTestedBy` and `-Mutate` as in the matrix).
- **stryker-js** (`ubuntu-latest`, two matrix entries) — runs StrykerJS with the TypeScript checker; `ignoreStatic` skips mutants in code that runs once at module load, which would otherwise take most of the time. **Web.Logic** (`Financial.Web/stryker.config.json`) mutates `src/utils/**/*.ts` and `src/hooks/**/*.ts` (no `.tsx` components, generated code or test helpers) against the utils and hooks tests only (`vitest.mutation.config.ts`), so its score stays comparable night to night; a full run takes about 30 minutes. **Web.Components** (`Financial.Web/stryker.components.config.json`) mutates the component and page files the mutation review covered (listed one by one; a new component or page with its own logic joins the list in the PR that creates it) against the whole unit suite (`vite.config.ts`, `dryRunTimeoutMinutes` 20 for its initial run); a full run took 166 minutes on one local test runner, so the job allows 240 minutes for a night that starts without a usable incremental file. Each entry keeps its own incremental file (`reports/stryker-incremental.json`, `reports/stryker-components-incremental.json`) in its own cache entry; it is saved after every run that is not cancelled, including one below its break, so the next night resumes from it. A run cut off by the timeout writes no file, so the next night starts from the same older one. The score (same script, name `Web.Logic` or `Web.Components`) goes to the step summary and the report is uploaded as `stryker-js-<name>`. Reproduce with `npm run test:mutation` in `Financial.Web`, adding `-- stryker.components.config.json` for the components.
- **e2e-web** (`ubuntu-latest`) — the whole Playwright suite (`npm run test:e2e`, not only `@smoke`) through `.github/actions/web-e2e`, the same composite action the PR `web-e2e` job uses with `npm run smoke-test`: it builds the SPA, publishes the API, seeds the test JSON, starts the app and waits for `/health`. The caller checks out the repository and uploads `web-e2e-artifacts` (report, traces, screenshots, videos) on failure.
- **live** (`windows-latest`) — `dotnet test Financial.slnx --filter "Category=Live"`, the verifications against the real sites. The test step has `continue-on-error`, so a changed or unreachable site never turns the run red; `.github/scripts/test-results-summary.ps1` reads the trx and lists every failed test with its message in the step summary. Fixing a stale verification is a normal PR, not part of the nightly. Known failure as of 2026-10-08: `StatusInvestVerificationTests` gets a 403 from GitHub-hosted runners (it passes from a normal connection, so it is the runner IP being blocked, not the page). The bond price chain is Status Invest, then the Tesouro Transparente price list, then Redentia, so that block does not stop bond prices in production.
- **ac-traceability** (`ubuntu-latest`) — `.github/scripts/ac-traceability.ps1` reads every checkbox in `docs/prd/**/prd-*.md` whose text starts with an id (`**P52-F02-name-01**`) and looks for that id in the tests: `[Trait("AC", "<id>")]` under `Tests/**/*.cs` and `[AC <id>]` in the `Financial.Web/src` test titles. The step summary lists, per PRD, the ids no test carries; tags naming an id no PRD has are listed as orphans; PRDs with no ids at all get one collapsed line each (criteria count, "no ids"), because they cannot be traced. A PRD whose first line after its title is a `> **Withdrawn …**` blockquote is left out of the counts and the untraced list and named in its own collapsed section; tags naming its ids are not reported as orphans. Advisory: untraced criteria never fail the job, only a script error does. To make a criterion traceable, give its checkbox an id and tag the test that proves it.
- **report** (`ubuntu-latest`, the only job with `issues: write`) — runs after the blocking-class jobs (`stryker-dotnet`, `stryker-js`, `e2e-web`, `ac-traceability`; never `live`) and, when any of them failed or was cancelled (a job that hits its timeout ends as cancelled), calls `.github/scripts/nightly-issue.ps1`: it creates the `nightly-failure` label if missing, then comments the failed job names and the run link on the single open `nightly-failure` issue, or opens it when none is open. The issue is never closed automatically: close it by hand once the cause is fixed, and the next failure opens a new one. The job is skipped on a fully green night. Tests of the script run against a fake `gh`.
- **Running it locally.** `pwsh scripts/stryker.ps1` runs both Domain projects, prints the same score line and opens the HTML reports; `-Target CashFlow|Investment` picks one, and `-Target` also takes any production project with its own test project (`CashFlow.Application`, `Investment.Infrastructure`, `Shared.Abstractions`, `Api`, …). `-Mutate "**/Expense.cs"` re-runs a single file in seconds after adding tests (several patterns separated by commas), `-AlsoTestedBy Investment.Infrastructure` adds another project's tests for code they cover from outside, `-DisableBail` runs every test against every mutant (slower) so the report lists all the tests that kill each one, `-NoOpen` skips the browser. Reports go to `TestResults/stryker/<target>/<timestamp>/`. After the score, `scripts/mutation-test-value.ps1` prints the Survived and No coverage mutants by file (each is a change no test noticed) and, for a `-DisableBail` run, the tests that kill nothing and the tests whose kills another test also makes; it takes a StrykerJS report too (`-Report Financial.Web/reports/mutation/mutation-report.json`). The slice-by-slice review that used them, complete on 2026-11-23, is recorded in `docs/mutation-review/mutation-review.md`; `.claude/skills/testing-guide-Financial/references/mutation-testing.md` carries its lessons for new tests.
- **Break threshold.** Each matrix entry fails its job below its own threshold, set at a measured score minus 5 and rounded down (Stryker.NET accepts whole numbers only). The Domains use the lowest nightly score of 2026-11-16 to 2026-11-22: CashFlow.Domain 93.4% (`88`), Investment.Domain 87.9% (`82`). The other projects were measured on `main` on 2026-11-19 after the mutation review: CashFlow.Application 76.9% (`71`), Investment.Application 70.6% (`65`), CashFlow.Infrastructure 92.4% (`87`), Investment.Infrastructure 92.7% (`87`), Shared.Abstractions 86.7% (`81`), Shared.Infrastructure 83.4% (`78`), Api 94.7% (`89`). StrykerJS uses `77` in `Financial.Web/stryker.config.json` (Web.Logic, lowest nightly of 2026-11-18 to 2026-11-22: 82.7%) and `90` in `Financial.Web/stryker.components.config.json` (Web.Components 95.0%, measured on 2026-11-19). Raise a threshold in a PR once the scores have risen and held for a week; do not lower one without recording why.

## Extending

- **New shared library** (e.g. `Financial.Shared.Something/`): already covered by the `Financial.Shared.*/` pattern.
- **New bounded context** (`Financial.Foo.{Domain,Application,Infrastructure}`): covered by the `Financial.*.Domain/` family of patterns; its DTOs fall under the DTO contract rule automatically.
- **New front end or service**: add a job to `build.yml`, an output to the `changes` job, a `case` branch in `detect-changes.sh` for its paths (with a case in `detect-changes.test.sh`), and list it in `ci-status`'s `needs`. Decide which contract rule(s) should also set its flag.
- **New test project**: add it to `Financial.slnx`; the backend job discovers it from there.

Test a rule change locally before pushing:

```bash
bash .github/scripts/detect-changes.sh origin/main HEAD
```

Run the classifier self-test with `bash .github/scripts/detect-changes.test.sh`.
