# Implementation rules

Read this before writing or changing any source file. It assumes the design decisions in `design.md` are already made, and that the architecture invariants in `CLAUDE.md` are already binding.

Mandatory, not advisory.

## Clean Code

- One responsibility per function.
- Short methods. Keep cyclomatic complexity low — a method you have to scroll is a method that is doing two things.
- Meaningful names: the name says what the thing *is*, not what type it is or how it is implemented.
- No magic strings or numbers. Name the constant, and put it where the rule lives (see §Domain rules).
- No duplication — but read §Domain rules before extracting anything. Premature extraction is its own defect.

## Property formatting

- A simple auto-property stays on one line: `public string Name { get; private set; } = string.Empty;`
- A property with an expression-bodied getter and/or setter — whatever the body (backing-field access, `EntityGuard`/`AsReadOnly` calls, `SetProperty(ref _field, value)`, guard clauses, etc.) — is broken across lines once the full declaration line exceeds **140 characters**. This applies uniformly, including to the `{ get => _field; private set => SetProperty(ref _field, value); }` shape — length decides, not the property's role. Under 140 characters, keep it on one line even with expression bodies.

  ```csharp
  public IReadOnlyCollection<RealisedGain> RealisedGains
  {
      get => _realisedGains.AsReadOnly();
      private set => EntityGuard.ReplaceAll(_realisedGains, value);
  }
  ```

  not

  ```csharp
  public IReadOnlyCollection<RealisedGain> RealisedGains { get => _realisedGains.AsReadOnly(); private set => EntityGuard.ReplaceAll(_realisedGains, value); }
  ```

## SOLID

- **Single Responsibility** — one reason to change. A service that both computes and persists has two.
- **Open/Closed** — extend by adding a type, not by adding a branch to an existing `switch`.
- **Liskov Substitution** — a derived type must be usable everywhere the base is, without the caller checking which it got.
- **Interface Segregation** — an interface a consumer only half-implements is two interfaces.
- **Dependency Inversion** — depend on the abstraction the *consuming* layer declares. Application declares the repository interface; Infrastructure implements it. Never the reverse.

## Domain rules

A rule belongs on the entity that owns it. Extract it into `Domain/Rules/` only when one of these is true:

- **Two or more call sites need it.** `YearScopedInvestmentAccountResolver` (used by `AnnualSummaryService` and `InvestmentSnapshotService`) qualifies.
- **It is a stateless algorithm with its own Domain test class.** `XirrCalculator`, `CreditFrequencyAnalyzer`, `AnnualResultCalculator` and `DividendValuationRules` qualify on this ground.

Otherwise keep it on the entity: constants as `public const` on the entity, enforcement in the setter or factory that could violate it. The reference shape is `Expense.MinRoundUpAmount` / `Expense.MaxRoundUpAmount` (`Financial.CashFlow.Domain/Entities/Expense.cs:8-9`), enforced in `SetRoundUpAmount` (`Expense.cs:231-235`).

A class that only re-exports another type's constants is indirection, not design. That is why `ExpenseValidationRules` was deleted in #496 — it "carried no rule of its own, so the indirection bought nothing".

**Domain contains no `*Service`, `*Policy` or `*Specification` classes.** There has never been one in either bounded context. Do not add the first without raising it explicitly.

## Public service methods must make failure observable

Every public method on an Application service follows this shape. All 25 services already do:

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

- **Failure is signalled by exceptions**, never a `Result`/`Either` type — nothing in this solution uses one. `Financial.Api/Middleware/DomainExceptionMappingMiddleware.cs:27-38` maps them to 409/404/400.
- **Rethrowing? Do not log.** `span.MarkFailed(ex); throw;` is the whole catch block. The boundary that finally handles the exception writes the log line; logging in both places doubles every failure.
- **Swallowing? You must log.** Any `catch` that does not rethrow logs the exception **type** before continuing: `_logger.LogWarning("… {ErrorType}", ex.GetType().Name)`. See `Financial.Investment.Infrastructure/Services/FallbackFinanceService.cs:37,50` and `Financial.Shared.Infrastructure/Persistence/DebouncedJsonStorage.cs:180`.
- **Never log an exception message, and never log a value.** Domain messages embed financial data — for example *"exceeds Ariana's balance of 654.27"*. Log the exception type, the operation name, and identifiers from the allow-list in `Financial.Shared.Abstractions/TelemetryAttributeKeys.cs`. Nothing else. `Tests/Financial.Architecture.Tests/LogRedactionTests.cs` fails on a log call that passes the exception, interpolates, or names a placeholder outside its allow-list.
- Use `StartServiceSpan` / `MarkSuccess` / `MarkFailed` from `Financial.Shared.Abstractions`. Never re-inline the convention.
- **Returning null for a request the method refuses** (the controller answers 400): mark the span `MarkRejected`, not `MarkSuccess`, and log `"{Operation} rejected"` at Warning, not `"{Operation} completed"`. The Investment asset mutations do both through `AssetMutationOutcome`.

Assert the failure path in tests with `RecordingLogger<T>` and `RecordingTelemetryTracer` — they exist to prove what *is not* logged as much as what is.

## API endpoint parameters — query string vs. request body

- **GET / safe reads: query-string parameters, never a body.** Per RFC 9110 §9.3.1, a payload on GET has no defined semantics — proxies, CDNs, some HTTP clients, and OpenAPI/Swagger tooling handle it inconsistently or drop it. Many optional filter scalars on a GET is normal REST/OpenAPI practice (`in: query` parameters), not a smell by itself.
- **POST/PUT/PATCH/DELETE-with-payload: JSON body**, as every mutating endpoint in this codebase already does (a single `[FromBody] SomeDTO`). Keep doing that.
- **Do not collapse a GET's individual `[FromQuery]` scalars into one `[FromQuery]` complex-object parameter just to shorten the method signature.** This codebase's `AddOpenApi()` generator does not read per-property XML `<summary>` docs when flattening a complex query type back into `in: query` parameters — it applies one generic description (the method parameter's own doc) to every flattened field, and parameter names shift to the object's PascalCase property names, breaking the camelCase convention every other endpoint's OpenAPI doc uses. `OpenApiContractTests` catches this: it was tried against `GetCurrentPrice` and reverted because the resulting snapshot diff was a real documentation regression, not a cosmetic one. If the OpenAPI generator's XML-doc handling changes to support this, this note is stale — verify against a fresh contract-test diff before revisiting.
- **If a GET's scalar count keeps growing** (rule of thumb: past ~5-6, or the filter shape needs nesting/arrays that don't serialize cleanly to a query string) and the plain-scalar signature is genuinely unmanageable, the option that preserves contract quality is a dedicated POST "search" endpoint with a `[FromBody]` DTO — and say so explicitly, since that trades away GET's cacheability/idempotence on purpose. Never bind a `[FromBody]` DTO onto a GET to work around a long signature.

As of 2026-08-28, `AssetPricesController.GetCurrentPrice` (7 scalars) is the only endpoint in the codebase with more than 2 query-string scalars, and it stays as individual `[FromQuery] string?` parameters — this is a decision rule for the future, not a signal of a broader problem today.

## Tests — check for a common initializer first

Before adding a test class, check whether the setup you need already exists. Reuse beats re-creating, and it means the next change to that setup happens in one place.

1. **Shared doubles live in `Tests/Financial.TestUtilities`** — `StubCashFlowRepository`, `StubInvestmentRepository`, `RecordingTelemetryTracer`, `RecordingLogger<T>`, `FakeTimeProvider`, `TestDataPaths`. Every test project references it. Do not write a local copy. Web DTO builders live in `Financial.Web/src/test/` (`account`, `broker`, `statement`, …): a test builds the DTO through its builder and passes only the fields it is about, so a new required DTO property changes one file. Add a builder when a second test file needs the same DTO.
2. **API tests derive from `ApiEndpointTests`** (`Tests/Financial.Api.Tests/ApiEndpointTests.cs:11`) — it owns the factory and exposes `Client` and `Services`. Never construct `ApiTestFactory` inside a test class.
3. **Everywhere else the pattern is constructor + `Create*` helper, not a base class:**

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

   The optional parameters let the few tests that must differ on one dependency opt out without repeating the whole construction sequence. Reference: `Tests/Financial.CashFlow.Application.Tests/Services/ExpenseServiceTests.cs:23-45`.
4. **Instance fields, never `static`.** A `static readonly` tracer or logger accumulates recorded state across every test in the class.
5. **Extract only when there is something to hoist.** If each test constructs from its own input rather than from identical dependencies, leave it alone and say so in the PR — `AssetTests`, `XirrCalculatorTests` and `DateFormatConverterTests` were deliberately left alone for exactly this reason. Never create a base class for a single consumer.
6. **CI rejects newly added flaky-test patterns.** `.github/scripts/test-hygiene.sh` fails a pull request that adds `DateTime.Now/Today/UtcNow` (in `Tests/`, or in any `Financial.*` production file), `Task.Delay(`/`Thread.Sleep(` or `Skip =` in `Tests/`, or `.only(`/`.skip(`/`waitForTimeout(` in the web sources. Inject `TimeProvider`, await the operation's `Task`, delete or fix the test. Only when none of that is possible, append `// hygiene-allow: <reason>` to the line; the reason is mandatory and the exemption is listed in the job summary. Existing violations on unchanged lines are not reported.
7. **Do not write null-guard tests.** Each test project's `ConstructorGuardTests` runs `ConstructorGuardAssertions` over its production assembly and fails when a public or internal constructor accepts null for a non-nullable reference parameter (Presentation view models: injected service interfaces only). Add the `?? throw` / `ThrowIfNull` guard, or, only when null is deliberately tolerated, an allowlist entry with the reason in that project's `ConstructorGuardTests`. Method-argument null guards are not tested.

8. **Pin the clock; never wait on it.** Tests build their dates from `Financial.TestUtilities.TestClock` (named pinned instants) or the `Microsoft.Extensions.Time.Testing.FakeTimeProvider` (`TestClock.At(...)` returns one with the London local zone; timers fire on `Advance`) instead of reading the wall clock. Retry and backoff code takes an injectable delay (`RetryPolicy`/`GoogleRetryPolicy`): pass a recording fake and assert the requested delays rather than waiting. To run a suite under another culture set `TEST_CULTURE` (for example `TEST_CULTURE=pt-BR dotnet test`); it is unset on CI, which keeps the OS culture (`en-GB`); a test class that asserts culture-formatted text or typed user input pins it with `[UseCulture("en-GB")]`. Production reads time only through an injected, required `TimeProvider` (Domain takes an as-of argument instead) — `ProductionClockReadsTests` fails the build otherwise — and machine-format values (sheet cells, scraped prices, JSON) parse with `CultureInfo.InvariantCulture`; user-typed input stays culture-aware.

9. **Every .NET test class declares its level:** `[Trait("Category", "Unit"|"Integration"|"Live")]` (`E2E`/`Smoke` are reserved for end-to-end suites). `Live` hits real external sites, never uses `Skip=`, and is filtered out of the `backend` job. `CategoryTraitCoverageTests` enforces it.
10. **Assert literals, not the production computation.** A test that recomputes its expected value with the code under test passes when that code is wrong.
11. **Prove a failure through the span, not only the exception.** A bare `Throw<T>()` passes with the `catch` deleted; add `_tracer.ShouldHaveFailedSpan<T>("<Context>.<Service>.<Operation>")`.
12. **Prove persistence from disk.** A service test over a JSON repository reloads a fresh repository from the same file (`PersistedInvestmentFile.ReloadAsset`) and asserts on that, not on the returned DTO.
13. **A web tab that owns a form or mutation workflow renders its real hook** (`renderWithSelectedNode`) and mocks only `apiClient`.

What to test, and at which layer (Unit, Integration, E2E; put each assertion at the lowest layer that can fail for the right reason), is the `testing-guide-Financial` skill's job. This section is only about how the test class is wired.

## Comments

**Priority rule:** never remove a comment used by Swagger or any other tooling. It outranks every removal criterion below.

**Default stance:** do not add comments.

- Prefer self-explanatory code: clear names, small functions, explicit types.
- Only add a comment if:
  - It is required by tooling (e.g., Swagger XML comments), OR
  - It documents a non-obvious business rule / constraint that cannot be expressed in the code, OR
  - It records a critical workaround or historical reason that would otherwise be impossible to infer.

**Never add comments that:**

- Restate what the code already says.
- Explain how something will be used elsewhere (that belongs in the caller or in docs, not inline).
- Describe obvious implementation details.

When editing existing code:

- Do not introduce new comments unless one of the allowed cases above applies.
- If an existing comment is redundant or obvious, you may remove it (as long as it’s not used by tooling).

## Before finishing — self-review

Verify, and fix before you report:

- Clean Code and SOLID as above.
- No layer violations; dependency direction intact.
- No business logic in Presentation; no infrastructure concerns in Domain.
- Tests added, and existing tests still pass.
- This change is a complete working vertical increment — not scaffolding or disconnected infrastructure.
- The application remains deployable after this merge.

If any rule is violated, stop and propose a correction rather than shipping it.

## Checks to run

Run each check once, at the step that needs it. CI runs every full suite again on the PR and gates the merge, so repeating a full suite locally buys no extra safety.

**While working**, run only the tests the change touches:

- Backend: the touched test project, narrowed to the class with `--filter "FullyQualifiedName~<Class>"` when the project is large. `Financial.Api.Tests` alone takes about 75 s; every other project takes 15 s or less.
- Web: the touched test files, `npx vitest run <file> [<file> …]` (about 9 s for one file).
- A type change (a renamed field, a new required DTO property): run `npx tsc -b` once and fix every error it lists in one pass, then re-run once. Never loop it error by error. When the same object literal breaks in several test files, move it into a builder in `Financial.Web/src/test/` (or `Tests/Financial.TestUtilities`) instead of editing each copy.

**Before the first push**, run the gate for each side the change touched, once:

| Side touched | Gate | Measured (2026-12-19) |
|---|---|---|
| Web (`Financial.Web/`) | `npm run lint`, `npm run build` (it runs `tsc -b`, so never also run `npx tsc -b` on its own), then `npx vitest run --maxWorkers=50%` (half the cores: 3 workers took 7–8 min on a 16-core machine, 50% took 4–4.5 min; if tests time out while other sessions are busy, re-run the failing files alone before calling it load) | 22 s + 14 s + 4–4.5 min |
| Backend (any .NET project) | `dotnet build`, then `dotnet test --no-build --filter "Category!=E2E&Category!=Live"` | 32 s + 90 s |
| API shape | The OpenAPI snapshot steps in `CLAUDE.md`; the backend gate's `Financial.Api.Tests` and the web gate's `openapiFreshness.test.ts` then prove both copies | — |
| Docs only | None | — |

After a fix that `/code-review`, `/simplify` or a reviewer asked for, re-run only the touched tests and, if it changed types, `npm run build`; do not re-run the full gate unless the fix touched shared code (a test utility, a shared hook or component, DI, a base class). Coverage runs (`npm run test:coverage`, `--settings coverlet.runsettings`) are for reproducing a failed CI coverage gate, not for every change.

## Definition of Done

A change is **not** complete unless:

- [ ] Architecture reviewed; Clean Architecture and SOLID respected.
- [ ] No layer violations.
- [ ] No business logic in Presentation, no infrastructure concerns in Domain.
- [ ] Unit tests added; integration tests added where appropriate.
- [ ] A new web component or page with its own logic is listed in `Financial.Web/stryker.components.config.json`, and a new hook has its own test in `src/hooks/__tests__` (`.claude/skills/testing-guide-Financial/references/mutation-testing.md`).
- [ ] Existing tests still pass: the gate in §Checks to run passed once for each side touched.
- [ ] New code documented where necessary (see §Comments).
- [ ] The change is a complete working vertical increment — implementation, configuration, tests and docs.
- [ ] The application remains deployable after merge, and the PR documents the commands used to verify it (build, test, start-up under production config).
- [ ] Wherever the code differs from the spec, plan or PRD (a route, a component, a message, a rule), the same PR updates those documents in its own docs commit and lists each deviation in the PR body. Never leave the fix for a later PR.

Provide this checklist, filled in, before marking work complete.
