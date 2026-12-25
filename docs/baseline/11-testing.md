# Testing

See legend in [README.md](README.md). How to write tests is covered by the `testing-guide-Financial` skill; this file describes what exists.

## Stack

**CONFIRMED** — every .NET test project uses xUnit, FluentAssertions 6 and `coverlet.collector`, at the same versions. There is no mocking framework. Collaborators are replaced by hand-written fakes, most of them shared in `Tests/Financial.TestUtilities`: `StubCashFlowRepository` and `StubInvestmentRepository` (in-memory repositories that count saves and can be told to throw), `FakeHttpMessageHandler`, `RecordingLogger`, `RecordingTelemetryTracer`, and calendar, CVM and exchange-rate fakes. Time is controlled through `TimeProvider`.

There is one test project per Domain, Application, Infrastructure and shared project and one for the API, plus projects for the integrations, the tools and the architecture rules.

## Test levels

**CONFIRMED** — every test class declares a `Category` trait, and `CategoryTraitCoverageTests` enforces it. The levels in use are `Unit`, `Integration` and `Live`. `Live` tests call real external sites: they never run on a pull request, only nightly or by hand.

## Architecture enforcement

**CONFIRMED** — `Financial.Architecture.Tests` checks compiled assemblies and source files, partly with ArchUnitNET (used only behind one adapter). It enforces, among others:

- Domain ↛ Application, Application ↛ Infrastructure, and Domain without web, serializer or Infrastructure references.
- No reference between the two bounded contexts.
- Context Infrastructure and integrations reach shared code only through `Financial.Shared.Abstractions`.
- `Financial.Api` references only an allowed list of projects, and controllers do not depend on Infrastructure.
- Repository implementations live in Infrastructure.
- Only the API host and `Integrations/Observability` use OpenTelemetry or Serilog.
- Production code reads the time only through an injected `TimeProvider`.
- Log lines carry only the operation, the error type and allowed identifiers.
- Code does not look up records by a fixed name, and reads an account's template only in allowed places.

## Per-layer test style

**CONFIRMED**:

- **Domain** — entities, value objects and rules, without I/O.
- **Application** — services against the stub repositories, checking results and saves.
- **Infrastructure** — JSON round-trips through real temporary files. HTTP integrations use fake handlers. Google Drive is covered with fake clients: the client's own request contract, the remote storage (download, upload, gzip) and the debounced saves. No test calls the real Drive.
- **API** — the real API in memory (`ApiTestFactory`, `WebApplicationFactory<Program>`) with full HTTP round-trips on temporary data files. `OpenApiContractTests` pins the API's shape.
- **Web** — Vitest + jsdom + React Testing Library, by role and text.
- **End to end** — Playwright specs in `Financial.Web/tests/e2e`, against a published app on seeded test data. The suite refuses to start when `SMOKE_APP_URL` is not set or the app is not on the test data.

## Coverage and mutation testing

**CONFIRMED** — CI collects coverage on every run that includes the backend or the web tests. `coverlet.runsettings` turns collection on for .NET and lists the exclusions (generated code, test utilities, one-off tools, the Google Sheets wrapper). A job fails when line coverage is below 90%, or when line or branch coverage is more than 0.5 points below `coverage-baseline.json`. Coverage of the changed lines is reported on the pull request but does not block.

**CONFIRMED** — Stryker mutation testing runs nightly for the backend projects and the web code, with a minimum score per project. See `docs/ci-affected-pipeline.md`.

## Running tests

```
dotnet test                                          # all .NET test projects
dotnet test Tests/Financial.CashFlow.Domain.Tests    # one project
dotnet test --filter "Category=Unit"                 # one level
dotnet test --filter "FullyQualifiedName~TransactionsTests.Add_Buy_UpdatesAveragePriceAndQuantity"  # one test
dotnet test --settings coverlet.runsettings --results-directory TestResults          # with coverage

cd Financial.Web
npm test                 # vitest run
npm run test:watch
npm run test:coverage
npm run smoke-test       # Playwright @smoke specs, needs SMOKE_APP_URL
npm run test:e2e         # every Playwright spec, same requirement
```
