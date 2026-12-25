# Test inventory, classification, and quality taxonomy

Reference for audit steps 2, 3, 6 and 9.

## 2. Inventory and classify every automated test

Give each test file, suite or project exactly one level. Judge by actual scope, runtime dependencies and the boundary it crosses, never by names, folders or suffixes.

| Level | Definition | Typical dependencies |
|---|---|---|
| Unit | Isolated application or domain logic; fast and deterministic | In-memory data, pure functions, few boundary fakes; no real database, network, browser, filesystem or process boundary |
| Integration | Collaboration across a meaningful boundary | Real or containerized database, HTTP pipeline, filesystem, queue, service + repository, component + real context, serialization, external adapter contract |
| E2E | A complete user or system flow through public interfaces | Browser-driven flow or complete API pipeline, running application, authentication, persistence, real service boundaries, full workflow |
| Unclear / mixed | Ambiguous scope, or layers combined in a way that hides the intent | Excessive mocking, hidden external resources, unclear setup, unrelated layers together |

Record for each: path; suite or test name where practical; runner; assertion library; mocks or fakes; browser, API, database or container tools; runtime dependencies; layer or capability exercised; whether it runs in CI; whether it adds to a coverage report; classification with the reason; whether its name matches its scope.

- Under `unit` but uses a real database, network, browser, queue, filesystem, container or HTTP server: Integration or E2E, and flag the name.
- Under `integration` but mocks every meaningful collaborator and tests a single service or function: Unit or Unclear / mixed, and flag it.
- Uses a browser but crosses no meaningful boundary: decide whether it is E2E or an expensive component test.
- Checks only mock calls, arguments or static output: classify the scope honestly and flag it for quality review.
- Uncertain: Unclear / mixed, saying which evidence is missing.

## 3. Identify tools at each test level

Only tools found and used, one row per level:

| Test level | Framework/runner | Assertions | Mocking/fakes | Runtime dependencies | Coverage tool | Local command | CI command/job | Evidence |
|---|---|---|---|---|---|---|---|---|
| Unit / Integration / E2E | ... | ... | ... | ... | ... | ... | ... | ... |

- State clearly when a level or a coverage tool does not exist.
- A dependency with no evidence of use goes under "Potential but unverified tooling".
- Take commands from scripts, project configuration, build documentation or CI; do not invent them. Label any command you recommend as recommended, not discovered.

## 6. Audit test quality and identify tests to remove

Read representative tests of every level, then every test that looks weak, duplicate, over-mocked, flaky or misplaced. A test stays only if it gives unique, meaningful regression protection.

### A. Duplicate tests

A duplicate checks the same behaviour, path and failure mode as another retained test, without better fault isolation or a distinct risk. Typical cases: one business rule tested at three layers; several values on a non-branching path; a function tested directly and again through its callers; repeated validation-library rejections; E2E journeys that differ only in cosmetic input.

For each:

1. Name every overlapping test, and the exact behaviour and failure mode they share.
2. Name the test to keep, and why it is at the best level.
3. Choose remove, merge or parameterize for each duplicate. Default: **Remove**.

Keep overlapping tests only for different kinds of failure: a unit test for the rule or calculation; an integration test for persistence, serialization, authorization middleware, the API contract or transactions; an E2E test for the browser-to-backend flow or session.

| Classification | Duplicate test(s) to remove | Test to retain | Overlapping behaviour | Unique risk retained test covers | Why removal is safe | Action |
|---|---|---|---|---|---|---|
| Duplicate test | `path:test name` | `path:test name` | ... | ... | ... | Remove / Merge / Parameterize |

### B. Meaningless or low-value tests

Flag tests that mainly check one of the kinds in `risk-checklist.md` §7 "Usually not worth testing" (except duplicates across layers and variants without branching, which belong to A), or:

- private details: private calls, object layout, incidental call order, framework hooks;
- constructors;
- fixtures, setup, configuration or generated code instead of the application.

For each:

1. Path and test name.
2. Why it cannot catch a meaningful defect, and which regression it would miss.
3. What it claims to protect, if anything, and whether another test already does.
4. One action: **Remove** (default); **Replace**, only when a meaningful behavioural test is missing; **Move**, when it checks valid behaviour at the wrong level; **Retain**, only with its concrete unique value.

| Classification | Test to remove | Why it is meaningless | Regression it cannot detect | Existing meaningful coverage | Replacement needed? | Action |
|---|---|---|---|---|---|---|
| Meaningless test | `path:test name` | ... | ... | ... | No / Yes | Remove / Replace / Move / Retain |

### C. Excessive mocking

For every test with four or more meaningful mocks, stubs or spies:

1. Count them and say what each one stands for.
2. Decide whether the test asserts a unique decision, transformation, branch, security policy, error outcome or external contract.
3. If it asserts only calls, order or forwarded arguments, it is meaningless wiring coverage: **Remove**, unless a better layer can test a meaningful behaviour.

Mocks are fine at real external boundaries that must be deterministic: HTTP clients, payment, cloud SDKs, email/SMS, clocks, randomness, filesystems, queues, external APIs.

Flag frontend tests that mock several of these at once: router, context, API client, hooks, state manager, child components, authentication. They often prove only that mocks can be arranged to render the expected output.

| Action | When |
|---|---|
| **Remove** | Wiring only |
| **Rewrite** | The logic can be tested with fewer collaborators |
| **Convert to integration** | The value is the collaboration between real components |
| **Replace mocks with fakes** or real in-process collaborators | They would prove more than the mocks |
| **Retain** | The mock interaction is a deliberate external policy, security contract, retry strategy or side effect |

| Classification | Test | Mock count | What is mocked | Why this is weak or valid | Recommended action | Proposed retained/replacement test |
|---|---|---:|---|---|---|---|
| Excessive mocking | `path:test name` | 5 | ... | ... | One of the actions above | ... |

### D. Incorrect layer placement

Flag:

- unit tests with a real database, network, browser, queue, filesystem, container or server;
- integration tests that mock everything and test one function;
- E2E tests for a simple response, a static page or a non-critical component;
- UI or browser tests that really check a domain rule, without a UI-specific reason (move them to domain or service unit tests);
- tests across layers without an identifiable workflow or contract.

| Classification | Test | Current layer | Recommended layer | Why current placement is wrong | Action |
|---|---|---|---|---|---|
| Incorrect test layer | `path:test name` | Unit | Integration | Uses a real database and HTTP host | Remove / Move / Rewrite / Split / Retain with justification |

### E. Flaky or non-deterministic tests

Look for: real clocks, time zones, randomness, shared state, order dependence, parallel conflicts, fixed delays, races, live services or network, uncontrolled database state, fixed ports, browser timing, retries that hide failures, machine locale or environment variables, and tests that pass only alone or in one order.

For each: the source, the risk, whether to remove, stabilize, isolate or move it, and a concrete alternative: inject a clock, control randomness, use a fake or emulator, reset the database, wait for a state instead of sleeping, use unique data, run dependencies in containers, or separate slow external-contract tests from normal CI.

## 9. Test retention decision

For every reviewed test:

1. Does it protect a meaningful domain rule, security boundary, data-integrity rule, error path, integration contract or critical flow? If not: **Remove**.
2. Would it fail for a realistic regression that no other retained test detects? If not: **Remove** as duplicate.
3. Is it at the lowest suitable level? If not: **Move**, **Rewrite**, **Split** or **Remove**.
4. Does it rely mainly on framework internals, static output, implementation details or mock calls? If so: **Remove**, unless it proves a distinct external contract.
5. Does it have four or more meaningful mocks? If so, apply §6 C.
6. Can repeated examples become one parameterized test without losing branches, boundaries or failure modes? If so: **Merge** or **Parameterize**.
7. Does it have a unique failure mode that it protects better than any other test? If so: **Retain**, and write that value down.
