# Implementation rules

Mandatory. Read this before writing or changing any source file. The design decisions (`design.md`) are already made, and
the architecture invariants in `CLAUDE.md` already apply.

## Clean Code

- One responsibility per function.
- Short methods with low cyclomatic complexity. A method you have to scroll does two things.
- A name says what the thing *is*, not its type or how it is implemented.
- No magic strings or numbers. Name the constant and put it where the rule lives (§Domain rules).
- No duplication, but read §Domain rules before extracting anything: extracting too early is also a defect.

## Property formatting

- A simple auto-property stays on one line: `public string Name { get; private set; } = string.Empty;`
- A property with an expression-bodied getter or setter stays on one line up to **140 characters**. Beyond that, break it across lines. Only the length decides, not what the body does.

  ```csharp
  public IReadOnlyCollection<RealisedGain> RealisedGains
  {
      get => _realisedGains.AsReadOnly();
      private set => EntityGuard.ReplaceAll(_realisedGains, value);
  }
  ```

## SOLID

- **Single Responsibility**: one reason to change. A service that both computes and persists has two.
- **Open/Closed**: extend by adding a type, not a branch in an existing `switch`.
- **Liskov Substitution**: a derived type works everywhere the base does, without the caller checking which it got.
- **Interface Segregation**: an interface that a consumer only half-implements is two interfaces.
- **Dependency Inversion**: depend on the abstraction the *consuming* layer declares. Application declares the repository interface and Infrastructure implements it, never the reverse.

## Domain rules

A rule belongs on the entity that owns it: constants as `public const` on the entity, enforced in the setter or factory
that could break them. Reference: `Expense.MinRoundUpAmount` / `MaxRoundUpAmount`, enforced in `Expense.SetRoundUpAmount`.

Extract a rule into `Domain/Rules/` only when one of these is true:

- **Two or more call sites need it**, such as `YearScopedInvestmentAccountResolver`.
- **It is a stateless algorithm with its own Domain test class**, such as `XirrCalculator` or `DividendValuationRules`.

A class that only re-exports another type's constants is indirection. Do not add one.

**Domain has no `*Service`, `*Policy` or `*Specification` classes.** Do not add the first without raising it explicitly.

## Public service methods must make failure observable

Every public method on an Application service must have this shape:

```csharp
using var span = StartSpan("AddExpense");     // also logs "{Operation} started"
try
{
    …
    span.SetAttribute(TelemetryAttributeKeys.EntityId, expense.Id.ToString());
    span.MarkSuccess();
    _logger.LogInformation("{Operation} completed", "AddExpense");
    return ToDto(expense);
}
catch (Exception ex)
{
    span.MarkFailed(ex);
    throw;
}
```

The only documented exemption is `XirrCalculationService`: a pure calculation that never throws and runs once per row. Do not
copy another service that lacks the shape.

- **Signal failure with exceptions**, never a `Result`/`Either` type. `DomainExceptionMappingMiddleware` maps them to status codes: 400, 404, 409, 422 or 503.
- **Rethrowing? Do not log.** `span.MarkFailed(ex); throw;` is the whole catch block. The boundary that finally handles the exception writes the log line.
- **Swallowing? You must log.** A `catch` that does not rethrow logs the exception **type** before continuing: `_logger.LogWarning("… {ErrorType}", ex.GetType().Name)`. Reference: `FallbackFinanceService`.
- **Never log an exception message or a value.** Domain messages contain financial data, for example *"exceeds Ariana's balance of 654.27"*. Log only the exception type, the operation name and allow-listed identifiers. Never pass the exception object to the logger or interpolate the template. `LogRedactionTests` holds the allowed placeholders and fails on all three, but it cannot see the value you pass. Span attribute names come from `TelemetryAttributeKeys`.
- **Use `StartServiceSpan` / `MarkSuccess` / `MarkFailed`** from `Financial.Shared.Abstractions`. Never write the convention inline again.
- **Refusing a request by returning null** (the controller answers 400): mark the span `MarkRejected` and log `"{Operation} rejected"` at Warning, not success and `"{Operation} completed"`. The Investment asset changes do both through `AssetMutationOutcome`.

Test the failure path with `RecordingLogger<T>` and `RecordingTelemetryTracer`, including what is *not* logged.

## API endpoint parameters — query string vs. request body

- **GET: query-string parameters, never a body.** A body on GET has no defined meaning (RFC 9110 §9.3.1), and proxies and tools may drop it. Many optional filters on a GET are normal.
- **POST, PUT, PATCH, and DELETE with a payload: one JSON body**, a single `[FromBody] SomeDTO`.
- **Do not merge a GET's `[FromQuery]` scalars into one complex object to shorten the signature.** The OpenAPI generator then gives every field the same description and PascalCase names. It was tried on `GetCurrentPrice` and reverted. If the generator changes, check it against a fresh `OpenApiContractTests` diff first.
- **When a GET outgrows scalars** (more than about 5 or 6, or nested filters and arrays that don't fit a query string, and the signature is truly unmanageable), use a separate POST "search" endpoint with a `[FromBody]` DTO. Say so explicitly, because it gives up GET's caching and idempotence.

`AssetPricesController.GetCurrentPrice` has 8 scalars and stays as individual `[FromQuery]` parameters. Consider a POST search only for
new endpoints.

## Tests — check for a common initializer first

Before adding a test class, check whether the setup you need already exists, and reuse it. What to test and at which layer
is in the `testing-guide-Financial` skill; this section is only about how the test class is wired. Other documents cite
these items by number, so keep the numbers.

1. **Shared doubles live in `src/Tests/Financial.TestUtilities`** (`StubCashFlowRepository`, `StubInvestmentRepository`, `RecordingTelemetryTracer`, `RecordingLogger<T>`, `TestClock`, `TestDataPaths`, …). Do not write a local copy. Web DTO builders live in `src/Financial.Web/src/test/` (`account`, `broker`, `statement`, …): pass only the fields the test is about. Add a builder when a second test file needs the same DTO.
2. **API tests derive from `ApiEndpointTests`**, which owns the factory and exposes `Client` and `Services`. Never construct `ApiTestFactory` inside a test class.
3. **Everywhere else, use the constructor plus `Create*` helpers, not a base class:**

   ```csharp
   private readonly StubCashFlowRepository _repository;
   private readonly RecordingTelemetryTracer _tracer;
   private readonly ExpenseService _sut;

   public ExpenseServiceTests()
   {
       _repository = CreateRepository();
       _tracer = new RecordingTelemetryTracer();
       _sut = CreateService();
   }

   private static StubCashFlowRepository CreateRepository(
       bool seedDefaultCreditCards = true, bool seedDefaultCategories = true) => …

   private ExpenseService CreateService(
       StubCashFlowRepository? repository = null, ILogger<ExpenseService>? logger = null) => …
   ```

   The optional parameters let the few tests that differ on one dependency avoid repeating the construction. Reference: `ExpenseServiceTests`.
4. **Instance fields, never `static`**, for anything that keeps state (stub repository, recording tracer or logger): a static one carries it across every test in the class.
5. **Extract only when there is something to share.** If each test builds from its own input, leave it alone and say so in the PR. Examples: `AssetTests`, `XirrCalculatorTests`, `DateFormatConverterTests`. Never create a base class for one consumer.
6. **CI rejects newly added flaky-test patterns** (`.github/scripts/test-hygiene.sh`): `DateTime.Now/Today/UtcNow` in `src/Tests/` or any `Financial.*` production file; `Task.Delay(`, `Thread.Sleep(` or `Skip =` in `src/Tests/`; `.only(`, `.skip(` or `waitForTimeout(` in the web sources. Inject `TimeProvider`, await the operation's `Task`, and delete or fix the test. Only when none of that is possible, append `// hygiene-allow: <reason>`; the reason is mandatory.
7. **Do not write null-guard tests.** Each project's `ConstructorGuardTests` fails when a public or internal constructor accepts null for a non-nullable reference parameter. Add the `?? throw` / `ThrowIfNull` guard. Only when null is tolerated on purpose, add an allowlist entry there with the reason. Null guards on method arguments are not tested.
8. **Pin the clock; never wait on it.**
   - Tests take dates from `TestClock` (named instants) or from a `FakeTimeProvider`: `TestClock.At(...)` returns one in the London time zone, and its timers fire on `Advance`.
   - Retry and backoff code takes an injectable delay (`RetryPolicy`, `GoogleRetryPolicy`): pass a recording fake and assert the requested delays.
   - Production reads time only through an injected, required `TimeProvider`; Domain takes an as-of argument instead. `ProductionClockReadsTests` fails otherwise.
   - Parse machine-format values (sheet cells, scraped prices, JSON) with `CultureInfo.InvariantCulture`. User-typed input stays culture-aware.
   - A test class that asserts culture-formatted text or typed input pins it with `[UseCulture("en-GB")]`. To run a suite under another culture, set `TEST_CULTURE` (for example `pt-BR`); CI leaves it unset and runs in `en-GB`.
9. **Every .NET test class declares its level:** `[Trait("Category", "Unit"|"Integration"|"Live")]` (`E2E` and `Smoke` are reserved for end-to-end suites). `Live` hits real external sites, never uses `Skip=`, and does not run on a PR. `CategoryTraitCoverageTests` enforces the trait.
10. **Assert literals, not the production computation.** A test that computes its expected value with the code under test passes when that code is wrong.
11. **Prove a failure through the span, not only the exception.** `Throw<T>()` alone passes with the `catch` deleted; add `_tracer.ShouldHaveFailedSpan<T>("<Context>.<Service>.<Operation>")`.
12. **Prove persistence from disk.** A service test over a JSON repository reloads a fresh repository from the same file (`PersistedInvestmentFile.ReloadAsset`) and asserts on that, not on the returned DTO.
13. **A web tab that owns a form or a change workflow renders its real hook** (`renderWithSelectedNode`) and mocks only `apiClient`.

## Comments

**Never remove a comment used by Swagger or other tooling.** This comes before every rule below.

Do not add comments. Prefer clear names, small functions and explicit types. A comment is allowed only when:

- tooling requires it (for example Swagger XML comments);
- it states a non-obvious business rule or constraint that the code cannot express; or
- it records a critical workaround or historical reason that nobody could work out otherwise.

Never restate the code, describe obvious details, or say how something is used elsewhere. You may remove a redundant
comment that tooling does not use.

## Before finishing — self-review

Check the change against every item in §Definition of Done and fix what fails before you report. If a rule is still broken,
stop and propose a correction instead of shipping it.

## Checks to run

Run each check once, at the step that needs it. CI runs every full suite again on the PR and gates the merge, so repeating
a full suite locally adds no safety.

**While working**, run only the tests the change touches:

- Backend: the touched test project, narrowed with `--filter "FullyQualifiedName~<Class>"` when it is large. `Financial.Api.Tests` takes about 75 s; every other project takes 15 s or less.
- Web: the touched files, `npx vitest run <file> [<file> …]` (about 9 s for one file).
- A type change (a renamed field, a new required DTO property): run `npx tsc -b` once, fix every error in one pass, then run it once more. Never loop error by error. When the same object literal breaks in several test files, move it into a builder (§Tests item 1).

**Before the first push**, run the gate once for each side the change touched:

| Side touched | Gate | Time (2026-12-19) |
|---|---|---|
| Web (`src/Financial.Web/`) | `npm run lint`, `npm run build` (includes `tsc -b`, so don't run that too), then `npx vitest run --maxWorkers=50%` | 22 s + 14 s + 4–4.5 min |
| Backend (any .NET project) | `dotnet build src/Financial.slnx`, then `dotnet test src/Financial.slnx --no-build --filter "Category!=E2E&Category!=Live"` | 32 s + 90 s |
| API shape | The OpenAPI snapshot steps in `CLAUDE.md`; the two gates above then check both copies | — |
| Docs only | None | — |

Keep `50%` (half the cores): a fixed 3 workers took 7–8 min. If web tests time out while other sessions are busy, run the failing files alone before you call it load.

After a fix from `/code-review`, `/simplify` or a reviewer, run only the touched tests and, if types changed,
`npm run build`. Repeat the full gate only when the fix touched shared code (a test utility, a shared hook or component,
DI, a base class). Coverage runs (`npm run test:coverage`, `--settings coverlet.runsettings`) are for reproducing a failed
CI coverage gate, not for every change.

## Definition of Done

Fill in this checklist and provide it before marking work complete. A change is **not** complete unless:

- [ ] Architecture reviewed: Clean Code, Clean Architecture and SOLID respected.
- [ ] No layer violations; the dependency direction is intact.
- [ ] No business logic in Presentation, no infrastructure concerns in Domain.
- [ ] Unit tests added; integration tests added where appropriate.
- [ ] A new web component or page with its own logic is listed in `src/Financial.Web/stryker.components.config.json`, and a new hook has its own test in `src/hooks/__tests__` (`.claude/skills/testing-guide-Financial/references/mutation-testing.md`).
- [ ] Existing tests still pass: the gate in §Checks to run passed once for each side touched.
- [ ] New code documented where necessary (§Comments).
- [ ] The change is a complete working vertical increment (implementation, configuration, tests and docs), not scaffolding or disconnected infrastructure.
- [ ] The application stays deployable after the merge, and the PR lists the commands used to verify it (build, test, start-up under production config).
- [ ] Where the code differs from the spec, plan or PRD **being built** (a route, a component, a message, a rule), the same PR updates those documents in its own docs commit and lists each difference in the PR body. Never leave it for a later PR.
- [ ] `docs/baseline/` describes the new behaviour.
- [ ] Finished PRDs and specs are unchanged. When this change replaces part of one, the same PR adds one dated note under its title and updates its row in `docs/technical/prd/README.md` or `docs/technical/specs/README.md`. The last PR of a PRD or spec sets its row to Complete.
