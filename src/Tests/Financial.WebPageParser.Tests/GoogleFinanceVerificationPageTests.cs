using Financial.Integrations.WebPageParser;
using FluentAssertions;

namespace Financial.WebPageParser.Tests;

[Trait("Category", "Unit")]
public class GoogleFinanceVerificationPageTests
{
    [Fact]
    public void ThrowIfVerificationPage_RedirectedToTheVerificationPage_Throws()
    {
        var act = () => GoogleFinance.ThrowIfVerificationPage(
            new Uri("https://www.google.com/sgsync?url=https://www.google.com/finance/quote/BTC-GBP&sig=1"));

        act.Should().Throw<GoogleVerificationRequiredException>();
    }

    [Theory]
    [InlineData("https://www.google.com/finance/quote/BTC-GBP")]
    [InlineData("https://www.google.com/finance/quote/BBAS3:BVMF")]
    public void ThrowIfVerificationPage_QuotePage_DoesNotThrow(string url)
    {
        var act = () => GoogleFinance.ThrowIfVerificationPage(new Uri(url));

        act.Should().NotThrow();
    }
}
