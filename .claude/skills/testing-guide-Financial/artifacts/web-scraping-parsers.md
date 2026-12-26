> Part of the `testing-guide-Financial` skill (see `../SKILL.md`).

# Web Scraping Parsers (`src/Integrations/WebPageParser/*.cs`)

`GoogleFinance`, `StatusInvest`, `Redentia`, `TesouroTransparente` and `DadosMercadoDividend` fetch third-party pages with
HtmlAgilityPack and pick values out with CSS selectors (`GoogleFinanceSelectors`). The pure
string/number parsing is split out (`GoogleFinanceParsing`, `TesouroDiretoSlug.Derive`,
`GoogleFinanceVerifier`) precisely so it can be tested without the page.

## What to test

- `GoogleFinanceParsing.ParsePriceValue("R$ 100")`, `"GBX100"` scaling, thousands separators,
  `TryParseAsOf(null)` → `null`, UTC-offset strings — every accepted format and every
  rejected/unparseable input.
- `TesouroDiretoSlug.Derive` for each bond family (`Selic`, `IPCA+`, `Juros Semestrais`) and the
  accent/`+` stripping rules.
- Cryptocurrency URL building (`GoogleFinanceCryptocurrencyUrlTests`).
- `DadosMercadoDividend` row parsing from a saved HTML fragment: a dividend row, a row with a
  missing column, an empty table.
- Negative: null/blank input, a fragment whose structure changed (selector finds nothing) →
  the documented failure (`null`, empty list, or exception) — never a silent `0m`.

## Layer assignment

- **Unit** for all parsing functions and slug/URL builders — pure, deterministic.
- **Integration with the site faked** for the HtmlAgilityPack extraction: feed a saved HTML
  string into the parsing path (the page is an external provider —
  `../references/external-systems.md`). `DadosMercadoDividendTests` uses inline fragments;
  `RedentiaTests` builds a small bond page (`LoadBondPage(compra:, venda:)`) and
  `TesouroTransparenteTests` a CSV with the real header. New selectors
  ship with a fixture.
- **Live, not run on PRs**: the `*VerificationTests` classes (Google Finance, StatusInvest,
  Redentia, Tesouro Transparente) carry `[Trait("Category", "Live")]` and hit the live pages. The
  nightly `live` job runs them; run them yourself with `dotnet test src/Financial.slnx --filter Category=Live` when a
  selector changes. Never add `Skip =`. A live test may skip itself at run time only when the site refuses the network
  (403), as `StatusInvestVerificationTests` does (`docs/ci-affected-pipeline.md` §Nightly pipeline).
- No E2E.

## Setup pattern

```csharp
using Financial.Integrations.WebPageParser;
using FluentAssertions;

namespace Financial.WebPageParser.Tests;

public class GoogleFinanceParsingTests
{
    [Fact]
    public void ParsePriceValue_WithGbxValue_ScalesDown()
    {
        var result = GoogleFinanceParsing.ParsePriceValue("GBX100");

        result.Should().Be(1m);
    }

    [Fact]
    public void TryParseAsOf_WhenValueIsNull_ReturnsNull()
    {
        var result = GoogleFinanceParsing.TryParseAsOf(null);

        result.Should().BeNull();
    }
}
```

(Verbatim from `src/Tests/Financial.WebPageParser.Tests/GoogleFinanceParsingTests.cs`.) For a
fixture-driven extraction test, keep the HTML fragment as a `const string` next to the test or
under a `TestData/` folder in `src/Tests/Financial.WebPageParser.Tests`; the assertion is on the
parsed `WebAssetQuote` / `WebDividendRecord`.

## When to skip

- Selector strings themselves (`GoogleFinanceSelectors`) — they are only meaningful against the
  live page; that is the manual verification run's job.
- HtmlAgilityPack's own parsing.

## Examples from project

- `src/Tests/Financial.WebPageParser.Tests/GoogleFinanceParsingTests.cs` — Unit.
- `src/Tests/Financial.WebPageParser.Tests/TesouroDiretoSlugTests.cs` — Unit; slug families.
- `src/Tests/Financial.WebPageParser.Tests/GoogleFinanceCryptocurrencyUrlTests.cs` — Unit.
- `src/Tests/Financial.WebPageParser.Tests/DadosMercadoDividendTests.cs` — Unit (rows built from inline HTML).
- `src/Tests/Financial.WebPageParser.Tests/GoogleFinanceVerificationTests.cs`, `StatusInvestVerificationTests.cs`, `RedentiaVerificationTests.cs`, `TesouroTransparenteVerificationTests.cs` — `Category=Live`, nightly.
