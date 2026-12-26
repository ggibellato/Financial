> Part of the `testing-guide-Financial` skill (see `../SKILL.md`).

# Observability Integration (`src/Integrations/Observability/*.cs`, `src/Financial.Shared.Abstractions/Observability/*.cs`)

## What to test

- `AddObservability(configuration, serviceName:, environmentName:)` binds `ObservabilityOptions` with defaults
  (`Enabled=false`, `Backend=Jaeger`, `Endpoint=http://localhost:4317`) and with explicit
  values (`Langfuse` keys).
- `ITelemetryTracer` resolves to the no-op when disabled and to `OpenTelemetryTracer` when
  enabled; spans never throw either way (`ObservabilityDisabledTests.TelemetryTracer_ResolvesToUsableNoOp_WithObservabilityDisabled`).
- `ConfigureOtlpExporter`: endpoint/protocol/headers per backend; invalid backend name rejected
  (`BackendConfigurationTests`).
- Metrics are exported only with `Observability:ExportMetrics=true` (off by default: Jaeger and
  Langfuse accept only traces, the Collector also accepts metrics and logs). Read the collected metric names through
  a local `BaseExportingMetricReader`; Langfuse with metrics on must fail fast.
- Log lines are exported only with `Observability:ExportLogs=true`, under the same rules. That a line
  written during a request carries its trace id is proven through the host with a `traceparent`
  and a recording `BaseExporter<LogRecord>` (`LogExportTests`).
- **Export switches** (`ExportSwitchTests`): traces, metrics and logs each turn off and on while the app
  runs, by changing an in-memory configuration and calling `Reload()`. A trace already started is still
  exported whole. Give each test its own `ActivitySource`: the "Financial" one is shared by every test
  in the process.
- **Unreachable collector** (negative path, Integration through the host): with
  `Observability:Enabled=true` and an endpoint nobody listens on (`http://localhost:4319`),
  every endpoint still returns 200 and span creation never throws
  (`ObservabilityBackendUnreachableTests`).
- **Span convention on services**: covered per service in `application-services.md` with
  `RecordingTelemetryTracer`; the shared helpers `StartServiceSpan` / `MarkSuccess` /
  `MarkFailed` (`TelemetryTracerExtensions`, `TelemetrySpanExtensions`) get their own Unit test
  for attribute names (`TelemetryAttributeKeys`).
- **Request capture**: `SensitiveDataRedactor` is Unit-tested per masking rule, both the masked
  and the kept side (`SensitiveDataRedactorTests`); the middleware is proven through the host by
  sending a `traceparent` and reading the stopped `Microsoft.AspNetCore` activity with that trace
  id (`RequestCaptureTraceTests`), which also proves the body is still bound after capture.
- **Trace correlation** (`EndToEndTraceTests` — in-process despite the name): one HTTP request
  → controller activity + service span + storage span share one `AmbientTraceId`.

## Layer assignment

- **Integration** for DI/options binding (real container), for the unreachable-collector host
  test (`ApiTestFactory().WithWebHostBuilder(b => b.UseSetting("Observability:Enabled", "true") …)`),
  and for trace correlation. The OTLP collector is an external provider and is never started in
  tests; the exporter's background retries are what the unreachable test proves harmless.
- **Unit** for `ConfigureOtlpExporter`, extension helpers, `NoOpTelemetryTracer`, and the whole of
  `Financial.Observability.Tests` (`Category=Unit`): its DI/option-binding tests build an in-memory
  `ServiceCollection` with no I/O. A missing Langfuse key or an unknown backend must fail fast at
  startup — test both.
- Architecture rule: `ObservabilityIsolationRuleTests` pins that only composition roots and
  `Financial.Shared.Abstractions` consumers touch OpenTelemetry (`architecture-rule-tests.md`).
- No E2E; the web-e2e job runs with observability disabled.

## Setup pattern

```csharp
using Financial.Integrations.Observability;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

[Fact]
public void AddObservability_BindsObservabilityOptionsFromConfiguration_WithDefaults()
{
    var provider = BuildServiceProvider(new Dictionary<string, string?>());

    var options = provider.GetRequiredService<IOptions<ObservabilityOptions>>().Value;

    options.Enabled.Should().BeFalse();
    options.Backend.Should().Be(ObservabilityBackend.Jaeger);
    options.Endpoint.Should().Be("http://localhost:4317");
}
```

(From `src/Tests/Financial.Observability.Tests/ObservabilityServiceCollectionExtensionsTests.cs`;
`BuildServiceProvider` is that file's in-memory-configuration helper.) For the host-level
negative test use `UseSetting`, not `ConfigureAppConfiguration` — `AddObservability` reads its
options inline while `Program.cs` executes, and factory configuration callbacks arrive too late
(comment in `ObservabilityBackendUnreachableTests.CreateFactory`). Pick a port other than 4317
so a real local Jaeger cannot make the test pass by accident.

## When to skip

- The OpenTelemetry SDK's exporter internals.
- Asserting exact span *timing* or exporter batch sizes.

## Examples from project

- `src/Tests/Financial.Observability.Tests/ObservabilityServiceCollectionExtensionsTests.cs`, `BackendConfigurationTests.cs` — Integration/Unit.
- `src/Tests/Financial.Api.Tests/ObservabilityDisabledTests.cs`, `ObservabilityBackendUnreachableTests.cs` — Integration through the host.
- `src/Tests/Financial.Api.Tests/LogExportTests.cs`, `LogFileTests.cs` — Integration through the host; exported lines and the configured log folder.
- `src/Tests/Financial.Api.Tests/EndToEndTraceTests.cs` — Integration (single process; the class name predates this vocabulary).
