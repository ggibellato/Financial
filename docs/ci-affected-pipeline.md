# CI

| Workflow | Runs | Blocks a merge |
|---|---|---|
| `build.yml` | Every pull request (only the jobs the change can affect) and every push to `main` (everything) | Yes, through `ci-status` |
| `semantic-pr.yml` | Pull requests: the title follows Conventional Commits | Yes, `semantic-pr` |
| `security.yml` | Pull requests, pushes to `main`, every Monday | No: a red `security-status` shows on the PR, but GitHub does not require it |
| `nightly.yml` | Every day, planned for 03:17 UTC (off the hour because GitHub delays or drops runs at :00; it can still start hours later), and by hand (`workflow_dispatch`) | No, it only reports |

Every push to `main` runs the full pipeline, because `main` must always be deployable.

## Affected rules

`.github/scripts/detect-changes.sh` is the only place that maps paths to jobs. The first match wins, in this order:

| Change in… | Paths | backend | web | web-e2e |
|---|---|:-:|:-:|:-:|
| Docs | `docs/`, `dev-util/`, `.claude/`, `.specify/`, `LICENSE`, `.gitignore`, `.editorconfig`, `.dockerignore`, `.worktreeinclude` | – | – | – |
| Contract (server) | `src/Financial.Api/`, `src/Tests/Financial.Api.Tests/` | ✔ | ✔ | ✔ |
| Contract (DTOs) | `src/Financial.*.Application/DTOs/` | ✔ | ✔ | ✔ |
| Contract (client) | `src/Financial.Web/src/api/` | – | ✔ | ✔ |
| Web | `src/Financial.Web/` | – | ✔ | ✔ |
| Backend core | `src/Financial.*.{Domain,Application,Infrastructure}/`, `src/Financial.Shared.*/`, `src/Integrations/`, `src/Tools/`, `src/Tests/`, `coverlet.runsettings` | ✔ | – | ✔ |
| Other Markdown | `*.md` outside the source folders above (inside one, the folder's rule applies) | – | – | – |
| Infra no job reads | `infra/observability/`, `infra/sign-in-test/` | – | – | – |
| Infra | `.github/`, `Dockerfile*`, the rest of `infra/`, `src/Financial.slnx`, `global.json`, `nuget.config`, `Directory.*`, `scripts/`, `data/` | ✔ | ✔ | ✔ |
| Anything else | A path no rule knows, a missing base commit, a failed diff | ✔ | ✔ | ✔ |

If a build or test job starts reading `infra/observability/` or `infra/sign-in-test/`, remove that folder from its rule. `security.yml` still scans both.

The step summary names an unknown path: add a rule for it instead of living with the full run. A pull request is compared
with the commit it forked from, not with the current tip of `main`. A moved file counts under both its old and its new path.

## Jobs

- **changes** (Ubuntu): tests the classifier and the test-hygiene scanner, classifies the change, and scans the added lines.
- **ci-scripts** (Ubuntu): the self-tests of the other CI scripts and of the parity toolkit. Runs every time.
- **backend** (Windows): builds, then runs every test project in `Financial.slnx` except `Category=E2E` and `Category=Live`, with the coverage gate. `Financial.Architecture.Tests` run only here.
- **web-tests** (Ubuntu, three shards): the Vitest suite with coverage, one third of the files each. The first shard also runs lint. Split very large test files, so that one file does not hold a shard back.
- **web** (Ubuntu): merges the three shards' reports, applies the coverage gate and runs `npm run build`.
- **web-e2e** (Ubuntu): publishes the API with the built SPA and runs the Playwright `@smoke` specs. The app runs with its access check on, with an access file the job makes. The specs refuse to start unless `SMOKE_APP_URL` and `E2E_DOOR_IN_SECRET` are set, the app knows the admin, and it shows the `E2E-TEST-DATA` category. On failure it uploads `web-e2e-artifacts`.
- **coverage-comment**: one PR comment with coverage, deltas, diff coverage and warnings. Never blocks a merge.
- **baseline-reminder**: after a merge, comments on the PR when coverage is more than 0.5 points above the baseline. Never blocks.
- **ci-status**: always runs. Passes when every needed job (`changes`, `ci-scripts`, `backend`, `web-tests`, `web`, `web-e2e`) succeeded or was skipped, and fails otherwise.

If `backend` fails only with `Financial.Api.Tests` requests that time out (`The client aborted the request`), rerun the
failed jobs with `gh run rerun <run-id> --failed`. It happened once (2026-09-29), passed without a change, and
the cause was not found. If it happens again, add the date here. The same tests each time point at the tests: look for outbound
calls that `ApiTestFactory` does not replace. Different tests point at the runner. `dotnet test src/Financial.slnx --blame-hang-timeout 60s` captures a dump.

## Safeguards

**Classifier.** `detect-changes.test.sh` pins which jobs each kind of path runs.

**Test hygiene.** `test-hygiene.sh` scans only the lines a pull request adds. What it rejects, and how to exempt a line, is in
`docs/rules/implementation.md` §Tests item 6. Exemptions are listed in the
job summary. It also warns about `new Date()` in a web test with no fake clock. ESLint adds
rules against focused and disabled web tests, and the recommended Playwright rules for `tests/e2e`.

**Coverage gate.** `backend` and `web` each fail when:

- line coverage is below 90%; or
- line or branch coverage is more than 0.5 points below its entry in `coverage-baseline.json`; or
- the baseline file, the job's entry or the branch figure is missing.

`coverlet.runsettings` turns collection on for .NET, so passing `--settings` is enough, and lists what is excluded and why
(test helpers, vendor wrappers, rarely used tools). `src/Financial.Web/vite.config.ts` lists the web exclusions. The colours in the
comment (green from 90%, yellow 85%, amber 80%, red below) are only a visual cue.

**Exclusion guard (advisory).** The PR comment warns when a pull request adds a coverage exclusion.

**Diff coverage (advisory).** The comment shows how much of the changed code is covered, against 80% of lines and 70% of
branches. It covers `.cs`, `.ts` and `.tsx` files in Domain, Application, `Financial.Api` and the web hooks, utils,
components and pages, without C# `const` lines. It stays advisory (`DIFF_COVERAGE_BLOCKING` is `false`): over about 450 PRs
it flagged 8, at least half of them wrongly, and blocking needed at most 10%. Every flag was a change of 6 branches or fewer, so a
minimum size would not help either. It shows `not computed` when a report is missing. The `diff-cover` tool was not used: it cannot read
the web report and does not count covered branches out of the total.

**Updating the baseline.** Never by hand. Download the two `coverage-report-*` artifacts of a green `main` run, then run:

```powershell
pwsh .github/scripts/coverage-baseline.ps1 -Backend <Summary.json> -Web <Summary.json>
```

Commit the file in its own PR. Raise it when coverage has really improved. Lowering it needs a written reason in the PR.

## Branch protection

`main` requires `ci-status`, `semantic-pr`, an up-to-date branch and one approving review. A skipped job never leaves a PR
waiting, because only `ci-status` is required.

`enforce_admins` is `false` on purpose: it is the owner's way out in an emergency, such as a broken `ci-status` that blocks its
own fix. After an administrator merge on a red build, a fix PR must restore green. Do not leave `main` red.

## Nightly pipeline

- **stryker-dotnet**: mutation tests for each .NET production project, run from the project's folder against its own tests only (from the repository root it is about 15 times slower). `Investment.Application` also uses the Investment Infrastructure tests. `DependencyInjection` folders are left out because the API host tests prove them. Calls to `ThrowIfNull` are left out because those guards are not tested. The API runs as three jobs to stay under the 90-minute limit: `Api.Controllers` takes the `Controllers` folder, `Api.Startup` takes `Program.cs` (slow, because most of its mutants run against every test) and `Api.Host` everything else, so a new file always lands in one of them.
- **stryker-js**: `Web.Logic` covers `src/utils` and `src/hooks` (about 30 minutes). `Web.Components` covers the components and pages listed in `stryker.components.config.json`; a new one with its own logic joins the list in the PR that creates it. Each keeps an incremental file, so a night continues from the last one. A run cut off by the 240-minute limit saves nothing, and the next night starts from the older file. Code that runs once at module load is not mutated.
- **e2e-web**: the whole Playwright suite, not only `@smoke`.
- **live**: checks against the real sites. It never turns the run red; read the failed tests in the step summary and fix a stale check in a normal PR. GitHub's machines are blocked by two sites: Status Invest (these tests skip themselves) and Google Finance (two selector tests fail every night). Bond prices in production are not affected: they fall back to Tesouro Transparente, then Redentia. Run these tests from a normal connection: `dotnet test src/Tests/Financial.WebPageParser.Tests --filter "Category=Live"`.
- **ac-traceability**: lists the acceptance criteria in `docs/technical/prd` whose id no test carries, and tags whose id no PRD has. Advisory. To trace a criterion, give its checkbox an id (`**P52-F02-name-01**`) and tag the test with `[Trait("AC", "<id>")]`, or `[AC <id>]` in a web test title. PRDs marked `> **Withdrawn …**` are left out.
- **report**: when any job except `live` fails or is cancelled, opens the `nightly-failure` issue or comments on the open one. Close the issue by hand once the cause is fixed.

Scheduled runs use `main`. To try a change, run the workflow by hand on your branch.

**Mutation score** = (killed + timeout) ÷ (killed + timeout + survived + no coverage).

**Break thresholds.** Each project, or each part of the API, fails below its own number: in `nightly.yml` for .NET and in the two `stryker*.config.json` files
for the web. Each was set to a measured score minus 5, rounded down. Raise one once the score has risen and held for a week. Do
not lower one without writing why.

**Running it locally:**

```powershell
pwsh scripts/stryker.ps1 -Target CashFlow.Application
```

| Option | Effect |
|---|---|
| `-Target` | `CashFlow` or `Investment` (Domain), any project in the nightly matrix (`Api` for all of its parts), or both Domains when left out |
| `-Mutate "**/Expense.cs"` | Only these files, patterns separated by commas; one file takes seconds |
| `-AlsoTestedBy Investment.Infrastructure` | Adds another project's tests |
| `-DisableBail` | Runs every test against every mutant (slower) and lists the tests that kill nothing and those whose kills another test also makes |
| `-NoOpen` | Does not open the report |

From bash or `pwsh -File`, a comma list arrives as one string and mutates nothing. With several patterns, use
`pwsh -NoProfile -Command "& ./scripts/stryker.ps1 -Mutate 'a','b'"`.

To get the nightly's score, pass the project's `mutate` and `also-tested-by` values from `nightly.yml`. Separate `mutate`
patterns with commas instead of spaces, for example `-Mutate '!**/Controllers/**','!**/Program.cs'`.

Reports go to `TestResults/stryker/`. For the web, run `npm run test:mutation` in `Financial.Web`, with `-- stryker.components.config.json`
for the components. `scripts/mutation-test-value.ps1 -Report <report.json>` lists the surviving mutants of either
(web reports: `src/Financial.Web/reports/mutation/` and `mutation-components/`, file `mutation-report.json`). How to read
survivors: `.claude/skills/testing-guide-Financial/references/mutation-testing.md`.

## Security scanning

| Job in `security.yml` | Checks | Fails on |
|---|---|---|
| `codeql` and `codeql-gate` | Static analysis of C#, TypeScript and the workflows | An open High or Critical alert |
| `dependency-audit` | Known vulnerabilities in NuGet and npm packages | High or Critical |
| `secrets` | Gitleaks over the whole git history | Any secret |
| `container` | Trivy on the Docker image and the Docker files | High or Critical: in the image only when a fix exists, in the configuration always |
| `security-status` | The jobs above | Any that did not pass |

Medium and Low findings never fail the run.

**Reading the results.** CodeQL, Gitleaks and Trivy findings are in the repository's **Security → Code scanning** tab. NuGet and npm
results are in the job log; the NuGet table is also in the run summary. No secret value is printed.

**Suppressing a finding.** Every suppression carries its written reason:

- **CodeQL**: dismiss the alert in the Security tab with a comment. A rule that would flag every endpoint goes in `.github/codeql/codeql-config.yml`. So far these are the two access-control rules: one middleware checks every endpoint, so the rules would flag each of them for having no check of its own. The check is off by default, an accepted risk ([where it is on](baseline/06-api.md#authentication)).
- **Trivy**: add the ID to `.trivyignore` with a comment, and an `exp:` date when a fix is expected.
- **Gitleaks**: never suppress a real secret. Revoke it, then remove it from history. A false positive goes in a `.gitleaks.toml` allowlist with a comment (none so far).
- **npm and NuGet**: update the package, with an npm `overrides` entry for an indirect one. Remove the entry when the package that brings it in asks for a fixed version itself.

**Dependency updates.** Dependabot opens weekly PRs, and checks the images in `infra/` every weekday. Its alerts and security updates are turned off: `security.yml` finds the vulnerable packages, and you fix them by hand. `vitest` and `@vitest/coverage-v8` move together. These major versions are ignored
until the matching `ignore` entry in `.github/dependabot.yml` is removed:

| Package | Why it waits |
|---|---|
| .NET images and .NET-versioned packages (`Microsoft.AspNetCore.*`, `Microsoft.Extensions.*`, `Asp.Versioning.*`, `Serilog.AspNetCore`) | The projects target .NET 10; a major is a deliberate upgrade |
| `Microsoft.OpenApi` | `Microsoft.AspNetCore.OpenApi` for .NET 10 needs a version below 3 |
| TypeScript | `typescript-eslint` support |
| jsdom | Some web tests fail on version 31 |
| FluentAssertions | Version 8 has a commercial licence, so it will probably be replaced |

Third-party actions are pinned to a commit and the scanner images to a digest. Dependabot keeps the action pins current, but
does not see the Gitleaks and Trivy images in `security.yml`: update those by hand now and then, so the secret rules stay current.

The images in `infra/` come in up to four PRs: Grafana; Jaeger; the other observability tools; and the proxies (Traefik, Squid, oauth2-proxy
and Tailscale). Grafana and Jaeger are apart so that no update waits for another one that is on hold. The first group that matches an image
takes it, so add a new observability tool to its group, or it comes with the proxies. Traefik, oauth2-proxy, Tailscale and
Grafana are pinned to a digest too: when you change such a version by hand, change both. CI does not start
these images, so start the stack and check it before merging. After the merge, the next deploy applies the production ones, and
`docker compose -f infra/observability/docker-compose.yml up -d` the others. A failed deploy puts the
previous versions back, except a Squid image pulled again under the same tag. Three things Dependabot does not cover:

- Squid's tag (`7.2-26.04`) is rebuilt with fixes under the same name. Run
  `docker compose -f infra/production/docker-compose.yml pull door-out` now and then, before a deploy.
- Grafana's urgent security fixes, when they come as a tag such as `13.0.1-security-01`: Dependabot never compares those with plain versions.
  GitHub emails the owner about each Grafana release. Set the tag by hand, and go back to a plain version at the next release, because
  Dependabot stops proposing plain ones while the `-security` tag is there.
- The images in `infra/test/docker-compose.langfuse.yml`, used only for occasional local tests.

**Minimum package age.** New releases wait, so that a hijacked package has time to be noticed: 30 days for NuGet, npm and actions,
7 for the images in the `Dockerfile`, whose patches often carry security fixes. The images in `infra/` do not wait, because some of them face
the internet: read the release notes before merging. Keep their `default-days: 0`: without it the wait is 3 days. `min-release-age` in
`src/Financial.Web/.npmrc` applies the same 30 days when npm resolves a new version, indirect packages included (it needs npm 11.10 or
later, which `.nvmrc` provides). Versions already in `package-lock.json` install whatever their age.

- Do not delete `package-lock.json`: rebuilding it resolves every package again and can pick older versions.
- To take an urgent npm fix sooner, add `min-release-age-exclude[]=<package>` to `.npmrc`, install it, then remove the line.
- Nothing enforces the wait on a NuGet package added by hand. Check its release date.

**Run the scans locally:** `npm audit` in `Financial.Web`; `dotnet list src/Financial.slnx package --vulnerable --include-transitive`;
`trivy config .`; `docker build -t financial:scan .` then `trivy image --ignore-unfixed financial:scan`; Gitleaks with the image and
arguments from the workflow.

Not covered yet: dynamic testing (OWASP ZAP). It must never target the live install on port 8480.

## Extending

- **New shared library or bounded context**: the existing patterns already cover it.
- **New test project**: add it to `src/Financial.slnx`.
- **New front end or service**: add a job to `build.yml`, an output to `changes`, a branch in `detect-changes.sh` with a case in its test, and list the job in `ci-status`'s `needs`. Decide which contract rules should also run it.

Try a rule change before pushing:

```bash
bash .github/scripts/detect-changes.test.sh
bash .github/scripts/detect-changes.sh origin/main HEAD
bash .github/scripts/test-hygiene.sh origin/main HEAD
```
