---
name: test-coverage-and-test-quality-auditor
description: Use when auditing a repository's automated test coverage, test quality, and CI test gates. Produces an evidence-based audit of existing tests, tooling, gaps, tests to remove or rewrite, and whether CI quality gates are effective.
disable-model-invocation: true
---

# Purpose

Audit the repository's automated tests, their quality, and the CI gates around them: what exists, what is missing, what to improve, move, merge or remove, and whether the gates work.

The goal is confidence that important behaviour will not regress, not a higher coverage number. A meaningless or redundant test is technical debt, even when it adds coverage.

# Workflow

Do the steps in order. Before each step, read the reference file it names. After each step, add its findings to a scratch notes file, one section per step. If a step does not apply, note why. Write the final report only when steps 1–10 all have a section.

1. **Map the application and technology stack.** Details below.
2. **Inventory and classify every automated test** by actual scope: Unit, Integration, E2E, or Unclear / mixed. `references/test-quality-taxonomy.md` §2.
3. **Identify the tools at each test level**, only those found and used. `references/test-quality-taxonomy.md` §3.
4. **Audit the CI test and quality gates**, and whether each can block a merge. `references/gate-quality-rules.md` §4.
5. **Assess coverage using TDD principles** (Red-Green-Refactor). `references/risk-checklist.md` §5.
6. **Audit test quality and find tests to remove**: duplicate, meaningless, over-mocked, wrong layer, flaky. `references/test-quality-taxonomy.md` §6, and the §7 list in `references/risk-checklist.md`.
7. **Evaluate coverage by risk**: what is and is not worth testing. `references/risk-checklist.md` §7.
8. **Interpret coverage reports**, separating reported from enforced. `references/gate-quality-rules.md` §8.
9. **Apply the retention decision** to every reviewed test. `references/test-quality-taxonomy.md` §9.
10. **Write actionable recommendations.** `references/recommendation-formats.md` §10.

## Step 1: map the stack

Inspect what the repository has of these:

- manifests for every language (`package.json`, `.sln`/`.slnx`, `.csproj`, `Directory.Build.*`, `global.json`, Python, Java, Go, Ruby, PHP, Rust);
- Docker, infrastructure and deployment files;
- build, start-up and application configuration;
- CI/CD workflows and the scripts they call;
- test runner, coverage and gate configuration;
- existing coverage, mutation, test-result and gate reports.

Identify:

1. Languages and runtimes.
2. Application types (API, SPA, SSR, desktop, mobile, worker, queue consumer, CLI, serverless, library, infrastructure as code).
3. Architectural boundaries: domain, application/services, API handlers, persistence, external adapters, message handlers, frontend components/hooks/state, infrastructure.
4. Test tools: runners, assertions, mocks and fakes, browser automation, API/integration, database/container/emulator, coverage tools and their output formats, mutation testing.
5. Test commands, locally and in CI.
6. CI workflows, jobs, reusable actions and scripts that run tests or quality checks.
7. Whether Unit, Integration and E2E tests have separate projects, folders, tags, names, scripts or jobs.

Give evidence for every item: a file path, package reference, configuration section, script or job name, or an import. A package in the dependencies is not proof that it is used: confirm it in configuration, scripts, imports, tests or CI. When there is not enough evidence, state exactly:

> Not identified from repository evidence.

# Principles

They apply to every step.

**Tests**

- Test observable behaviour, business outcomes and domain rules, not implementation details, framework guarantees, trivial delegation or static structure.
- Every retained test names the unique bug, branch, contract or workflow failure it can detect. Ask: "Would this test fail if the branch, comparison, permission, error mapping or state transition were intentionally broken?" If not, it is weak, duplicate or meaningless, unless it has another clear purpose.
- The default for a duplicate or meaningless test is **Remove**. "Keep for coverage" is never a justification. Prefer deleting to rewriting when a behaviour-focused version would only repeat other coverage.
- Before recommending removal, name the retained test that covers the same behaviour, or state that nothing meaningful was protected. Replace a removed test only when a specific meaningful behaviour would become unprotected.
- A simple test is not meaningless for being simple: explain why it cannot detect a regression.
- Every new test you recommend states the concrete bug it would catch. Never recommend one only to raise a number.
- Prefer a small suite of high-signal tests to a large, brittle or repetitive one.
- Prove domain rules below the UI when you can. Use UI and E2E tests only for a small set of critical workflows that a lower level cannot prove.
- Do not recommend broad UI snapshots, shallow-render, static-markup or source-text tests by default.
- Four or more meaningful mocks, stubs or spies are a warning to investigate, not an automatic failure.
- Separate missing coverage, weak tests, duplicates, and deliberate, appropriate non-coverage.

**Coverage**

- Coverage shows that code ran, not that an assertion would notice a regression. Line, statement, function and branch figures are signals, not quality.
- Prefer branch coverage for decision-heavy code, and changed-code coverage over repository-wide targets that punish unrelated work in old code.
- Mutation testing checks assertion strength. Use it on high-risk logic, after weighing runtime, scope, equivalent mutants and feedback cost.

**Gates**

- Running tests, uploading a report or posting a comment is not a gate, whatever its name.
- A gate has a defined failure condition, runs on relevant pull requests or protected branches, and exits non-zero in a way that blocks the merge or deployment. If repository evidence does not show the enforcement, say that it cannot be verified.
- A missing, empty, stale or malformed artifact must not pass, unless the repository documents why that is safe.
- Use layered gates, each for a different risk: test execution, diff/branch coverage, a regression ratchet, targeted mutation testing, contract/architecture checks, test hygiene. Never one overall percentage as the only or main gate, and never a target that rewards framework, static, snapshot or mock-call tests.
- Keep fast checks on pull requests; move expensive ones to main, nightly or release.
- Label every number as discovered, baseline-derived, or a suggested starting point.

**Evidence**

- Never invent technologies, tools, results, paths, commands, CI behaviour, classifications or findings. Cite evidence for every technical claim.
- Do not conclude anything from folder or file names alone: read the files.
- When a conclusion is uncertain, say so and say what evidence would settle it.
- If coverage cannot be run, say so and give a static audit.

# Required output format

Use exactly these sections.

## 1. Executive Summary

- Overall health of the tests, and of the CI gates.
- Main technologies, test frameworks and tools. Which levels exist (Unit, Integration, E2E).
- Whether coverage data was found and can be trusted. Whether a quality gate exists, what it measures, and whether it is verified as merge-blocking.
- The three most important test risks and the three most important gate risks.
- Whether the current coverage looks focused on behaviour or on the number.
- How many tests or suites to remove; to merge or parameterize; to rewrite, move or convert to integration. The estimated simplification.
- The highest-priority actions.

## 2. Technology and Test Tooling

- Application stack table and architecture/boundary map.
- Test tooling table by Unit, Integration and E2E.
- Commands for tests, coverage and, if found, mutation testing.
- How CI runs the tests.
- Evidence paths for every claim. Unverified tools listed separately.

## 3. CI Test Gate Assessment

Start with every test and quality check found:

| Gate/check | CI workflow/job | Trigger | Metric or rule | Scope | Threshold/baseline | Can fail CI? | Merge-blocking? | Bypass risks | Effectiveness | Recommendation | Evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| ... | ... | ... | ... | ... | ... | Yes / No / Unclear | Yes / No / Unclear | ... | The classification from `gate-quality-rules.md` §4 | Retain / Strengthen / Replace / Split / Move to another stage / Add / Remove | ... |

### Current gate verdict

- Whether a test-quality gate exists, and whether it is enforced, advisory or unverifiable.
- What it mainly measures: line or branch execution, assertion strength, contracts, architecture, determinism.
- Whether it covers changed code and high-risk modules.
- Whether it blocks merges or deployments, and fails when an expected artifact is missing.

### Gate weaknesses

Those found, such as: line-only; repository-wide threshold that blocks unrelated old code; no branch, diff or ratchet signal; mutation testing without a threshold or too slow for pull requests; missing artifact checks; optional or skipped jobs; ignored failures; no branch-protection evidence; no gate for critical contracts, architecture or determinism; a gate that rewards meaningless tests or does not run on relevant paths or branches.

### Recommended gate design

| Priority | Proposed gate | Risk addressed | Scope | PR/main/nightly/release stage | Blocking or advisory | Initial threshold/baseline | Tooling evidence or candidate tool | Runtime impact | Rollout approach |
|---|---|---|---|---|---|---|---|---|---|

Default order, unless the evidence supports another:

1. The tests themselves are required and fail the pipeline.
2. Diff-aware coverage replaces or supplements line-only gates, with branch coverage for decision-heavy code.
3. A ratchet, so that coverage cannot fall silently.
4. Targeted mutation testing for changed high-risk code, or on a schedule.
5. Contract, architecture, acceptance-criteria traceability and test-hygiene gates where they matter.
6. Expensive checks stay out of the pull request unless their runtime is proven acceptable.

Label each threshold as one of: discovered existing threshold; suggested starting threshold (with the reason); baseline to measure before enforcing; not enough repository evidence to recommend a threshold.

## 4. Test Suite Classification

- Count of test files or suites per level, including Unclear / mixed.
- Table of every test project or suite: classification, reason, runtime dependencies.
- Names that don't match the actual scope, missing levels, and tests in the wrong or in mixed layers.

## 5. Coverage and TDD Assessment

- Available metrics and their limits; thresholds, exclusions and gates.
- Areas reviewed: domain, security, data integrity, error handling, concurrency, external integration, workflows. Gaps by risk and priority.
- Good behavioural tests; tests tied to implementation details or unable to catch regressions; whether tests would survive refactoring.
- Where branch coverage matters more than line coverage. Areas deliberately not recommended for testing, and why.
- Whether the gate rewards behavioural tests or can be satisfied by tests that only run code.

## 6. Test Quality Findings and Removal Plan

| Action | Count | Reason |
|---|---:|---|
| Remove | ... | Meaningless, duplicate, wiring-only, framework-only, static-output, or no-value tests |
| Merge/parameterize | ... | Repeated cases without distinct branches, boundaries, or risks |
| Rewrite | ... | Valuable intent but implementation-coupled, weakly asserted, or over-mocked |
| Move/convert | ... | Valid behaviour tested at the wrong layer |
| Retain | ... | Unique, meaningful regression protection |

Then one subsection per type, using the finding formats of `test-quality-taxonomy.md` §6 (for flaky tests, the fields listed in E):

- **Duplicate coverage**: which test goes, is merged or parameterized, and which stays.
- **Meaningless or framework-focused tests**: remove, or replace with a specific behavioural test. No replacement when there is nothing to protect.
- **Excessive mocking**: mock count, what is mocked, and the action.
- **Incorrect test layer**: current layer, recommended layer, action.
- **Flaky or non-deterministic tests**: source, risk, and the concrete fix or removal.

## 7. Prioritized Test and Gate Plan

- The prioritized recommendations table.
- The top five test charters in Given/When/Then form. For each: the exact behaviour, why this layer, the bug it would catch, and why it is not a duplicate.
- The gate rollout, in order: immediate P0/P1 enforcement fixes; fast pull-request gates; main or nightly checks; release checks; the plan to measure baselines and tighten thresholds; tests to remove or merge before adding coverage targets.

## 8. Coverage Commands and Next Steps

- The exact discovered commands for Unit, Integration, E2E, coverage, mutation testing and a CI-equivalent run. Label any command you recommend instead.
- Required local dependencies: database, containers, environment variables, browsers, emulators, credentials, seed data.
- The smallest high-value sequence of changes, starting with P0 and P1, and with removals before new tests.
- The order for adding gates, and what to measure before one becomes merge-blocking.
