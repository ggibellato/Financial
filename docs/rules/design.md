# Design rules

Read this before writing a PRD, spec or plan, and before deciding where a feature belongs or how to slice it.

The architecture invariants are in `CLAUDE.md`. Rules about the code itself (naming, method size, logging, failure
signalling, where a class sits inside a layer) are in `implementation.md`: don't decide them here, and **do not
load it at this stage**.

## Before you design

Answer these in writing before you propose an approach. If you cannot answer one, the design is not ready.

1. **Where does this belong?** Name the bounded context and the layer that owns the behaviour, not the layer that is convenient to change.
2. **Which layers does it touch, and in which direction?** List them. A feature that touches all four is usually two features.
3. **What stops Domain from learning about Infrastructure here?** Name the interface and the layer that declares it.
4. **Which SOLID principles does the design lean on, and where?** "All of them" is not an answer.

## Earlier PRDs and specs

Start from the code and `docs/baseline/`, not from an old PRD: a finished PRD or spec is frozen and may describe
something that was replaced. Check its status in `docs/technical/prd/README.md` or `docs/technical/specs/README.md`.
A change to a finished feature gets its own PRD or none, never an edit of the old one. Add a row to that index for each
new PRD or spec, with the status "Being built".

## Slicing

Build every feature as a sequence of small increments that can be reviewed one by one. All of this section is a hard
requirement, not a preference.

- Each increment is a complete working slice or a working compatibility boundary. Never scaffolding, placeholders, disconnected infrastructure, or code that cannot be exercised or verified on its own.
- Each increment carries its own implementation, configuration, tests and documentation.
- Define the scope, dependencies, acceptance criteria and review boundary of every increment **before** implementation starts.
- The established shape is one vertical slice per PR, in this order: Domain → Application → Infrastructure → API → Web → tests.

## PR size

A PR has at most **8 non-test code files and about 15 files in total**, tests and docs included. Generated files
(`src/Financial.Web/src/api/generated/openapi.ts`) don't count.

- **Plan for it.** Split a stage that won't fit into several PRs (for example backend, then web), each leaving `main` deployable.
- **Review fixes stay in scope.** A finding that needs files outside the PR's planned set goes to a follow-up PR.
- **Count before pushing.** Over the limit, stop and propose a split.
- **Help the reviewer.** The PR body lists the files in reading order, with one line each saying what to check.

**Exception: one change repeated.** A PR that makes the same mechanical change in many files may exceed 8, because
splitting it hides whether the change is complete. Example: adding the same span and log lines to every Application
service. As soon as some files need a decision that the others don't, the limit applies again.

If a slice fits under neither, it is two slices.

## Deployability

Every increment leaves `main` deployable on its own:

- It builds with `dotnet build src/Financial.slnx` and `npm run build`.
- The required automated tests pass.
- It starts from the image (`docker compose -f infra/test/docker-compose.yml up`), not only with `dotnet run`.
- It needs no unfinished increment, local-only tool, dev container or unavailable external service to start.
- Existing production functionality still works.
- It introduces no known defect that blocks a deployment.

**If an increment cannot meet all six, slice it again now.** Finding this out during implementation means the plan was wrong.

## Tests are part of the design

Decide at design time what each increment must prove and at which layer. The `testing-guide-Financial` skill says which
tests each artifact type needs and how to set them up. A feature with no test plan is not designed yet.
