> Part of the `testing-guide-Financial` skill (see `../SKILL.md`).

# Architecture Rule Tests (`src/Tests/Financial.Architecture.Tests/*Tests.cs`)

Fitness-function tests: they assert the shape the codebase is allowed to have, not what it does.
Every compiled-code rule goes through `IArchitectureQuery` (`Infrastructure/IArchitectureQuery.cs`),
implemented by `ArchUnitArchitectureQuery`, the only file allowed to reference ArchUnitNET:

| Granularity | Mechanism | Example |
|---|---|---|
| Assembly references | `ReferencedAssemblies(name)`: the compiled assembly's reference list, by simple name | `CashFlowDependencyRuleTests`, `BoundedContextIsolationTests`, `DomainPurityTests` |
| Type-level dependencies | `TypesDependingOn(assemblies, isTarget)`: types (outermost, so lambdas and async state machines count) that use a matching type or member | `AccountTemplateReadRuleTests`, `ControllerDependencyRuleTests`, `ProductionClockReadsTests` |
| Interface implementations | `TypesImplementing(assemblies, isInterface)`: each implementing class with its assembly | `RepositoryPlacementRuleTests` |
| Source-text scans | `ProductionSourceFiles` + a regex scanner, with the scanner itself unit-tested on sample lines | `FixedNameLookupTests`, `LogRedactionTests` |

## What to test

- **Dependency direction per context**: Domain references neither Application nor Infrastructure;
  Application does not reference Infrastructure or a vendor integration
  (`CashFlowDependencyRuleTests`, `InvestmentDependencyRuleTests`).
- **Domain purity**: Domain assemblies reference no ASP.NET, `System.Text.Json` or Infrastructure
  (`DomainPurityTests`).
- **Bounded-context isolation**: CashFlow and Investment never reference each other, per layer
  (`BoundedContextIsolationTests`).
- **Shared-kernel rules**: `Financial.Shared.Abstractions` references nothing of ours; Integrations
  and Tools reference only Abstractions (`SharedAbstractionsDependencyRuleTests`,
  `SharedInfrastructureDependencyRuleTests`, `SharedInfrastructureIsolationRuleTests`).
- **Presentation and vendor isolation**: `PresentationDependencyRuleTests`,
  `ObservabilityIsolationRuleTests` (only the API host and `src/Integrations/Observability` use OpenTelemetry or Serilog),
  `FrankfurterIsolationRuleTests`.
- **Layer placement**: controllers never use Infrastructure types (`ControllerDependencyRuleTests`);
  every repository implementation lives in an Infrastructure assembly (`RepositoryPlacementRuleTests`).
- **Codebase rules from `docs/rules/implementation.md`**: no compiled wall-clock reads, and
  `TimeProvider.System` only at composition roots (`ProductionClockReadsTests`), no lookups by a fixed entity name (`FixedNameLookupTests`), the
  account template read only on the allow-list (`AccountTemplateReadRuleTests`), every test class
  carrying a `Category` trait (`CategoryTraitCoverageTests`), the CI time zone and culture pinned
  (`CiEnvironmentTests`).
- **The rule must be able to fail.** Type-level and scan rules ship a planted violation that the
  query must find (`Fixtures/Planted*.cs`, the scanner `[Theory]` rows), and a rule that expects
  nothing also asserts it found a known real case, so an empty query result cannot pass it.
  `ArchitectureQueryTests` checks `ReferencedAssemblies` returns real references. For an assembly
  rule, add the forbidden `<ProjectReference>` locally once and watch it fail.

## Layer assignment

- **Unit** (`Category=Unit`) — one assembly's references, or source text, read in process; no host,
  no data file.
- **Integration** (`Category=Integration`) — a type-level rule that loads several production
  assemblies into ArchUnitNET (`AccountTemplateReadRuleTests`, `ControllerDependencyRuleTests`,
  `RepositoryPlacementRuleTests`, `ProductionClockReadsTests`).
- No E2E.

## Setup pattern

```csharp
using Financial.Architecture.Tests.Infrastructure;
using FluentAssertions;

namespace Financial.Architecture.Tests;

[Trait("Category", "Unit")]
public class CashFlowDependencyRuleTests
{
    private static readonly IArchitectureQuery Query = new ArchUnitArchitectureQuery();

    private const string DomainAssembly = "Financial.CashFlow.Domain";

    [Fact]
    public void Domain_Should_Not_Reference_Application()
    {
        Query.ReferencedAssemblies(DomainAssembly)
            .Should().NotContain("Financial.CashFlow.Application");
    }
}
```

For a rule over several projects use `TheoryData<string>` + `[MemberData(nameof(...))]`
(`SharedInfrastructureIsolationRuleTests.IsolatedProjects`) and add the new assembly when a project
is created; every project must be a `<ProjectReference>` of `Financial.Architecture.Tests.csproj` or
`Assembly.Load` cannot see it. Rules over all backend production assemblies use
`ProductionAssemblies.Backend`. Every rule goes through `IArchitectureQuery`, never ArchUnitNET
directly (`OnlyTheAdapter_ReferencesArchUnitNet` enforces it), and a type-level rule ships a planted fixture.

## When to skip

- Rules the compiler already enforces (a missing reference fails the build).
- Naming or styling rules with no architectural consequence.

## Examples from project

- `CashFlowDependencyRuleTests.cs`, `InvestmentDependencyRuleTests.cs`, `DomainPurityTests.cs`, `BoundedContextIsolationTests.cs` — assembly references.
- `AccountTemplateReadRuleTests.cs`, `ControllerDependencyRuleTests.cs`, `ProductionClockReadsTests.cs` + `Fixtures/` — type-level rules with planted violations.
- `RepositoryPlacementRuleTests.cs` — interface implementations by assembly.
- `FixedNameLookupTests.cs`, `LogRedactionTests.cs` — source scans with their scanner tested.
- `CategoryTraitCoverageTests.cs` — the trait every test class must carry.
