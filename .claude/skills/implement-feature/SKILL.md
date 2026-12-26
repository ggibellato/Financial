---
name: implement-feature
description: Implements a feature autonomously based on its spec and plan, committing one commit per phase and reporting results against the feature's acceptance criteria.
---

# Implement Feature

Implement a feature from its `spec.md` and `plan.md` without stopping: write the code phase by phase, validate and commit each phase, then report against the acceptance criteria (AC) in the PRD.

**Input** is free-form, in any combination: a feature ID (`F09`) or name, a feature folder, a file inside it, a PRD path, and extra instructions (Step 3).

**Output:**

- **Commits:** one per phase, on the current branch. Never create or switch branches.
- **PRD update:** the feature's AC checkboxes, in their own commit, only when the final status is `success` (Step 7).
- **Chat report** (Step 8). Write no other files.

## Step 1: Resolve the input

- **Feature folder:** the folder that holds `spec.md` and `plan.md`. For a file, use its parent folder. For an ID or name, search `docs/technical/prd/*/features/` for a matching folder (for example `P75-F01-category-tree`), then the rest of `docs/`.
- **PRD:** an explicit path if given. Otherwise the `prd-*.md` of the PRD folder that holds the feature, then `docs/PRD.md`, `PRD.md`, or any top-level `*.md` that reads like a product spec.
- **Extra instructions:** any text that is not a path, ID or name.

Abort with a clear message when `spec.md` or `plan.md` is missing, or no PRD is found. When several folders or PRDs match, abort and list them.

## Step 2: Load the context

Read in full `spec.md`, `plan.md`, and the PRD's acceptance criteria for this feature, including the cross-feature criteria that name it. Find them by content, never by section number: usually a `- [ ]` list under "Acceptance Criteria", "Critérios de Aceitação" or "AC".

If the PRD has no AC for this feature, go on with an empty checklist and list that under Soft-fails.

Do not explore the codebase upfront. Open files as each phase needs them.

## Step 3: Apply overrides

Extra instructions change these defaults:

| Default | Example overrides |
|---|---|
| At most 3 retries on a hard fail | "no retry limit", "max 5 tries" |
| Fully autonomous | "pause between phases": wait for `ok`, `continue`, `segue`, `yes` or similar |
| One commit per phase | "single commit at the end", "no commits, just implement" |
| Run lint, typecheck and tests | "skip tests", "skip lint", "skip typecheck" |
| Implement all phases | "only phases 1 and 2", "skip phase 3". Positions are ordinal: `A/B/C` means `1/2/3` |
| Soft-fail a test whose external dependency is missing | "stub missing services", "assume empty response for missing APIs": stubs go **only in test code**, never in production modules |

List each one, before and after, under "Overrides applied".

**Never overridden:** the final AC checklist and its link to the PRD. An instruction that would remove it, drop spec requirements, or is unrecognized, ambiguous or contradictory is ignored: keep the default and list it, with the reason, under "Overrides ignored".

## Step 4: Check dependencies

Find the PRD's dependency table by content ("Dependency Graph", "Dependencies"). For each dependency of the feature, check that the code has it: the characteristic files in that dependency's own `spec.md`, or obvious signs in the source.

If one is missing, **abort before implementing anything**: "F<target> depends on F<N>, which is not implemented yet." If the PRD has no dependency content, skip this step.

## Step 5: Run the phases

For each phase of `plan.md`, in order:

**5.1 Skip if already done.** Look at the last 20 or so commits on the branch. If one matches this feature ID and this phase's name or number, skip the phase with status `— already committed`. Leave uncommitted changes from an interrupted run as they are.

**5.2 Implement.** Read the spec sections for the phase and write the code. Writing the code is not "done". A phase is done when:

- every file the spec's Component Overview lists for it exists with the described content;
- every contract described for it (API, schema, function signature) matches what was written;
- validation (5.3) passes; and
- behaviour that unit tests don't cover (UI pages, routes, migrations, CLI commands) was run against a local environment and works. If the environment can't be started, list the skipped check under Soft-fails and go on; never claim it was checked.

Adapt to small differences between the spec and the code (a name, a path, a compatible type) and record each one under Deviations. Never abort for them.

**Abort the whole run only** when a dependency feature turns out to be missing, or a hard fail passes the retry limit. This also holds for a failure unrelated to any AC. A missing external dependency that only *tests* need (such as an API key) never aborts: soft-fail the test and still write the production code that calls the service.

**5.3 Validate.** Find the commands in `package.json` scripts or the stack's equivalent, and run them.

| Result | Meaning | Do |
|---|---|---|
| **Hard fail** | Lint, typecheck or unit tests exit non-zero because of code this run changed | Read the error, fix, run again, up to the retry limit. Then abort and go to Step 6 |
| **Soft fail** | It can't run here: no browser or server, a missing credential, a command that isn't found or that the project doesn't define (list each one), a suite marked non-runnable | Skip, list under Soft-fails, go on |
| **Pre-existing failure** | It fails, but not because of this run | List under Pre-existing failures, don't count it as a retry, go on |

Warnings are not failures.

**5.4 Commit.** When only soft and pre-existing failures remain, stage only the files this phase touched (never `git add -A` or `git add .`) and commit. Match the style of the last 10 or so commits. If they have no clear style, use `feat(F<ID>): <phase name>`, or `feat(F<ID>): implement phase <N>` when the name has special characters. Never skip hooks. If an override turned commits off, skip this and leave the changes in the working tree. Unrelated changes in the working tree are no reason to stop.

## Step 6: Final verification

Run this in full after the last phase, or when the run aborted. Per-phase checks miss regressions, and "done" is easily claimed too early.

1. **Full suite.** Run lint, typecheck and the complete test suite on the whole repo. A failure not already listed as pre-existing is a **regression**: fix it within the retry limit, or list it under Regressions.
2. **Component Overview.** For every file listed in the spec, check that it exists, does what is described, and has the contracts the spec gives (within the adaptations of 5.2). List anything missing under "Missing from spec".
3. **AC re-check.** For each AC, run its tests (from the spec's Testing Strategy) again now. ✓ only if they pass; ✗ and a regression if they don't; `—` when no test covers it.
4. **Smoke check.** Use each new page, endpoint, migration or command once in a local environment. If it can't be started, list each skipped check under Soft-fails.
5. **Status:**
   - `success`: full suite green, nothing missing from the spec, every AC's test passes, every smoke check passed or was soft-failed.
   - `completed with regressions`: failures in 1 or 3 that could not be fixed.
   - `incomplete`: something is missing from the spec.
   - `aborted at phase <N>`: the run stopped in Step 5.

The status comes only from this step, never from phases having committed cleanly.

## Step 7: Tick the PRD

Only on `success`, and only if the PRD has AC checkboxes: change `- [ ]` to `- [x]` for each AC confirmed ✓ in Step 6. Change nothing else in the PRD.

Tick a cross-feature box only when *every* feature it names is implemented (its own boxes ticked, or its spec confirmed shipped). Otherwise leave it, even if this run's half works.

Commit only the PRD, for example `docs(F<ID>): mark acceptance criteria complete`. On any other status, leave the PRD alone.

## Step 8: Report

```
Feature F<ID> — <name>

Status: success | completed with regressions | incomplete | aborted at phase <N>
Phases: <N> committed / <M> total
Branch: <current-branch>

Acceptance Criteria (re-checked in Step 6):
✓ <AC text> (covered by <test name>)
✗ <AC text> (test failed after <K> retries: <error summary>)
— <AC text> (no test covers this AC)

Cross-feature integration (if any):
✓ <criterion> (covered by <test name>)

Missing from spec:
- <file, export or contract the spec required>

Regressions:
- <test name>: <error>

Deviations:
- <what was adapted and why>

Soft-fails:
- <what was skipped and why, smoke checks included>

Pre-existing failures:
- <test name>: failed before this run; left as it was

Overrides applied:
- Retry limit: 3 → unlimited

Overrides ignored:
- "<text>" (reason)

Abort reason (if aborted): <error>
```

After an abort, still list what the committed phases achieved, and which phase failed and why.
