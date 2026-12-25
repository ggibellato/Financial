# Recommendation formats

Reference for audit step 10.

## 10. Produce actionable recommendations

| Priority | Use for |
|---|---|
| **P0 — Critical** | Security vulnerability, authorization bypass, tenant isolation failure, data loss or corruption, financial integrity failure, irreversible workflow failure, critical compliance issue |
| **P1 — High** | Core business rule, critical user flow, major integration contract, important error path, concurrency/idempotency risk, high-value domain invariant, ineffective or bypassable required gate |
| **P2 — Medium** | Important edge case, resilience, meaningful duplicate clean-up, maintainability, non-critical integration gap, weak gate, missing ratchet or hygiene gate |
| **P3 — Low** | Naming, organization, optional simplification, low-risk clean-up, non-critical coverage, advisory reporting |

For every recommendation:

| Priority | Area | Classification | Evidence | Risk/bug prevented | Recommended test level or pipeline stage | Proposed scenario or removal rationale | Suggested action |
|---|---|---|---|---|---|---|---|

Use only these classifications:

- **Tests:** Missing coverage; Weak assertion; Duplicate test; Meaningless test; Excessive mocking; Incorrect test layer; Flaky/non-deterministic test; Intentional non-coverage.
- **CI and coverage:** Configuration/CI gap; Coverage-reporting gap; Coverage metric mismatch; Ineffective CI gate; Missing CI gate; Advisory-only CI check; Gate bypass risk; Missing regression ratchet; Missing test-strength gate; Missing test-hygiene gate; Missing contract/architecture gate.

**Each new test gets a charter:**

- **Behaviour:** the domain rule, workflow, policy or user outcome.
- **Given / When / Then:** the state, the action, the observable outcome.
- **Why this layer:** why it is the lowest suitable level.
- **Bug it would catch:** a concrete regression.
- **Existing overlap:** the tests reviewed that do or do not cover it.
- **Unique value:** why it is not a duplicate.
- **Dependencies:** database, emulator, container, fake, browser or other setup.

**Each removal gives:**

- **Test to remove:** file path and test name.
- **Classification:** duplicate, meaningless, wiring-only, framework-only, static structure, or other.
- **Reason:** why it has no unique regression protection.
- **Retained coverage:** the test that covers the same behaviour, if any.
- **Removal safety:** why no important risk is left unprotected.
- **Replacement needed:** yes or no.
- **Action:** remove, merge, parameterize, move, rewrite, or retain.

**Each gate recommendation gives:**

- **Current state:** missing, advisory, partially enforced, ineffective, or effective.
- **Target state** and **risk addressed.**
- **Scope:** all code, changed code, high-risk modules, selected projects, scheduled analysis, or release pipeline.
- **Execution stage:** pull request, main, nightly, release, or manual audit.
- **Failure mode:** the exact condition that must exit non-zero.
- **Merge enforcement:** the evidence, or what must be configured outside the repository.
- **Bypass protection:** what happens with missing artifacts, skipped jobs, soft failures or flags.
- **Performance:** expected runtime, and how it stays practical.
- **Rollout:** observe-only baseline, warning, soft gate, hard gate, then ratchet, as appropriate.

Do not write implementation code unless asked.
