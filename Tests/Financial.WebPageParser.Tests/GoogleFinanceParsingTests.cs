using System.Globalization;
using Financial.Tests;
using Financial.Integrations.WebPageParser;
using FluentAssertions;

namespace Financial.WebPageParser.Tests;

[Trait("Category", "Unit")]
public class GoogleFinanceParsingTests
{
    [Fact]
    public void ParsePriceValue_WithCurrencySymbol_ReturnsExpectedValue()
    {
        var result = GoogleFinanceParsing.ParsePriceValue("R$ 100");

        result.Should().Be(100m);
    }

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

    [Theory]
    [InlineData("2027-12-31T17:00:00Z", "2026-12-31")]
    [InlineData("2027-01-01T09:00:00Z", "2027-01-01")]
    [InlineData("2027-01-02T08:00:00Z", "2027-01-02")]
    public void PublishedOn_StampInTheFuture_IsLastYears(string stamp, string expected)
    {
        var now = new DateTimeOffset(2027, 1, 1, 10, 0, 0, TimeSpan.Zero);

        GoogleFinanceParsing.PublishedOn(DateTimeOffset.Parse(stamp, CultureInfo.InvariantCulture), now)
            .Should().Be(DateOnly.Parse(expected, CultureInfo.InvariantCulture));
    }

    [Fact]
    public void TryParseAsOf_WithUtcOffset_ReturnsParsedValue()
    {
        var result = GoogleFinanceParsing.TryParseAsOf("As of Sep 1, 3:45:00 PM UTC+1");

        result.Should().NotBeNull();
        result!.Value.Offset.Should().Be(TimeSpan.FromHours(1));
        result.Value.Month.Should().Be(9);
        result.Value.Day.Should().Be(1);
        result.Value.Hour.Should().Be(15);
    }

    [Fact]
    public void TryParseAsOf_WithoutUtcOffset_FallsBackToExactFormatArrayAndParses()
    {
        var result = GoogleFinanceParsing.TryParseAsOf("As of Sep 1, 3:45:00 PM");

        result.Should().NotBeNull();
        result!.Value.Month.Should().Be(9);
        result.Value.Day.Should().Be(1);
        result.Value.Hour.Should().Be(15);
        result.Value.Minute.Should().Be(45);
    }

    [Fact]
    public void TryParseAsOf_Iso8601Style_FallsBackToInvariantCultureParse()
    {
        var result = GoogleFinanceParsing.TryParseAsOf("2026-09-01 15:45:00");

        result.Should().NotBeNull();
        result!.Value.Year.Should().Be(2026);
        result.Value.Month.Should().Be(9);
        result.Value.Day.Should().Be(1);
        result.Value.Hour.Should().Be(15);
        result.Value.Minute.Should().Be(45);
    }

    [Fact]
    public void TryParseAsOf_UnparseableGarbage_ReturnsNull()
    {
        var result = GoogleFinanceParsing.TryParseAsOf("not a date at all");

        result.Should().BeNull();
    }

    [Theory]
    [InlineData("N/A")]
    [InlineData("")]
    public void ParsePriceValue_TextThatIsNotAPrice_IsRefused(string raw)
    {
        var act = () => GoogleFinanceParsing.ParsePriceValue(raw);

        act.Should().Throw<FormatException>();
    }

    [Theory]
    [InlineData("R$ 9.40", 9.40)]
    [InlineData("£1,234.50", 1234.50)]
    [InlineData("GBX1250.5", 12.505)]
    [UseCulture("pt-BR")]
    public void ParsePriceValue_ParsesInvariantlyWhateverTheHostCulture(string raw, double expected)
    {
        GoogleFinanceParsing.ParsePriceValue(raw).Should().Be((decimal)expected);
    }
}
