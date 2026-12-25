# CI gate quality rules and coverage-report interpretation

Reference for audit steps 4 and 8.

## 4. Audit CI test and quality gates

Inspect every CI/CD configuration in the repository (GitHub Actions, GitLab, Azure DevOps, CircleCI, Jenkins, Buildkite, Bitbucket), the Makefiles, scripts and reusable actions it calls, the coverage, quality and mutation configuration, any status-check or branch-protection configuration, and documents that define merge, release or deployment requirements.

### Which checks exist

| Kind | Look for |
|---|---|
| Test execution | Unit, integration, E2E, architecture, contract, security, migration/database, smoke, regression |
| Coverage | Overall line, branch, function; per file or project; diff line and diff branch; ratchet baseline; thresholds for high-risk modules; exclusions and their validation |
| Test strength | Mutation testing: threshold, changed modules, incremental, scheduled, regression protection |
| Behaviour and delivery | Acceptance-criteria traceability, OpenAPI/contract snapshot, API compatibility, architecture rules, test tags or categories, test hygiene, flaky-test control, static analysis for data access or security, published test results |

### Can each one be enforced?

- Does it run on pull requests, on the default branch, and before a deployment?
- Does it evaluate a defined condition and exit non-zero when that fails?
- Is the failure ignored: `continue-on-error`, `allow_failure`, an ignored exit code, an unconditional success step?
- Is it required by branch protection or merge policy, as far as the repository shows?
- Can it be bypassed: optional, manual or scheduled-only workflow, path or branch filter, missing dependency, fallback value, flag, conditional step?
- Does it read the right artifact, and fail when that is missing, malformed, stale, empty or incomplete?
- Is the baseline for diff, ratchet or mutation checks trustworthy?
- Does its runtime suit its stage?

A gate that can be bypassed in any of these ways is not effective for merge protection.

A name such as `coverage`, `quality` or `check` proves nothing. A check is a merge-blocking gate only when the evidence shows all four:

1. It runs for relevant pull requests or merge candidates.
2. It evaluates a defined pass/fail condition.
3. It exits non-zero when that fails.
4. Its failure blocks the merge or deployment through a required check, branch protection or an equivalent policy.

If those settings are not visible in the repository, state exactly:

> Merge-blocking enforcement cannot be verified from repository evidence.

### How effective is each one?

| Dimension | Question |
|---|---|
| Purpose | Which risk does it prevent? |
| Signal | Does it measure execution, branching, assertion strength, contract, architecture, determinism or security? |
| Scope | Whole repository, changed code, selected projects, critical modules or a release candidate? |
| Threshold | Is there a clear threshold, baseline, allowed regression or pass/fail rule? |
| Enforcement, merge protection, bypass, artifact | The answers from the list above |
| Feedback cost | Does its runtime suit the stage it runs in? |
| Actionability | Does a failure point to the module, branch, behaviour or gap to fix? |
| False confidence | Could it pass while meaningful behaviour is untested? |
| Recommendation | Retain, strengthen, replace, split, move to another stage, or remove |

Classify each check as exactly one of: Effective merge-blocking gate; Effective non-blocking observability check; Partially effective gate; Ineffective gate; Missing gate; Cannot verify from repository evidence.

A step that only uploads a report, posts a comment, warns, or succeeds whatever the result is an **Effective non-blocking observability check**.

### Rules by gate type

**Overall line coverage** is not enough as the main gate. Flag a line-only gate as weak when it has no branch or diff signal, rewards execution without assertions, encourages trivial, framework or static tests, blocks unrelated work because of old uncovered code, can be satisfied by snapshots or mock-interaction tests, or has an arbitrary target. Do not recommend removing the report: make it a low safety floor, a non-blocking trend, a ratchet baseline, or a supporting metric.

**Branch coverage** is a stronger cheap signal for domain rules, permissions, state machines, error handling, input boundaries, retry and fallback, calculations, transformations and security-sensitive code. It still proves execution, not assertions, so never use it alone.

**Diff coverage** is the better choice for pull requests when the tooling supports it, with branches preferred over lines. If only lines are available, use them and report the limit. It should:

- judge only changed lines or branches;
- require meaningful coverage of the changed logic;
- handle generated files, migrations, static configuration and approved exclusions;
- come with a review of uncovered changed branches in high-risk code;
- fail clearly when the report or the comparison base is missing.

Base the first threshold on the current baseline, the risk and the false-positive rate, not on a universal number.

**A ratchet** prevents regression without an arbitrary target. It keeps a trusted baseline, fails beyond a documented tolerance, changes only through review, and prefers branch or diff metrics for high-risk modules. It is weak if it tracks only lines, can be lowered without review, or updates its baseline in the run that evaluates it.

**Mutation testing** checks whether tests notice changed comparisons, conditions, return values or statements. Use it for domain logic, services, financial calculations, authorization, tenant isolation, transformations, parsers, state machines and high-risk error handling. It is usually too slow for the whole repository on every pull request. Prefer changed high-risk modules, incremental runs with a trusted cache, scheduled runs, or release runs. Start report-only, and add a threshold once runtime and equivalent mutants are understood. Without a failing threshold it is not a gate. Check that:

- the normal suite passes first;
- it mutates production code only, and excludes generated code and known equivalent mutants with a written reason;
- it has a failing threshold, a suitable subset of tests and a measured runtime;
- surviving mutants are reviewed, and the score is not raised with brittle tests.

**Acceptance-criteria traceability.** If the repository uses PRDs, stories, criterion ids or test tags, assess whether critical criteria can be traced to tests. A gate can check that every active criterion has a test, that test ids point to real criteria, that renamed or removed criteria leave no stale tags, and that critical requirements have the required level. A tag alone does not prove that the test verifies the criterion.

**Contract and architecture gates** cover OpenAPI/schema and public API changes, consumer/provider contracts, migrations, dependency and layering rules, forbidden references, generated-client freshness, and deliberate snapshot changes. They must fail on an unintended change; a report alone is not enough.

**Test hygiene gates** detect fixed delays, wall-clock reads where a clock should be injected, uncontrolled randomness, focused tests, skipped tests without a reason and expiry, live network calls in unit or integration tests, shared state or order dependence, retries that hide flakiness, and missing test results. Prefer checks that fail only on new violations when old ones would be too disruptive to fix.

## 8. Interpret coverage reports correctly

First find out whether each metric is only reported or enforced. For each threshold or gate, state:

- the metric (line, branch, function, statement, diff line, diff branch, mutation score) and its scope;
- the threshold or baseline, and the tolerated regression;
- the job and trigger; hard failure, warning, report or comment;
- merge-blocking, non-blocking or unverifiable; how it can be bypassed; what happens when the artifact is missing or stale.

From the report itself, give line, statement, branch, function and per-module coverage; the exclusions and whether they are reasonable; and whether it is split by Unit, Integration and E2E.

Identify:

- high-risk modules with low branch coverage or no tests;
- high line or function coverage with weak assertions, or with untested error paths or branches;
- complex state machines with weak coverage, security code without denial tests, error mappings without failure tests;
- modules that look uncovered but are generated, framework glue, configuration or deliberately excluded.

Call out contradictions such as: 95% line coverage with no authorization-denial test; 100% from shallow rendering, snapshots or mock calls; only happy paths, with no failure, boundary or concurrency tests; low coverage where tests have little value; E2E tests that add coverage but give slow, imprecise feedback; a gate that meaningless tests can pass, that never fails CI, or that succeeds without its artifact.

If no coverage report can be produced here:

1. Say so, and do not invent figures.
2. Give a static assessment from the code and tests.
3. List the discovered commands that should produce coverage. If there are none, give recommended commands for the framework, labelled as recommendations.
