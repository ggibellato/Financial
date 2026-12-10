using Financial.Shared.Abstractions.Observability;
using FluentAssertions;

namespace Financial.Shared.Abstractions.Tests.Observability;

[Trait("Category", "Unit")]
public class LogValueTests
{
    [Theory]
    [InlineData("PETR4", "PETR4")]
    [InlineData("VWRL.L\r\n2026-12-10 [ERR] forged", "VWRL.L2026-12-10 [ERR] forged")]
    [InlineData("A\nB\rC", "ABC")]
    [InlineData("", "")]
    public void SingleLine_RemovesLineBreaksAndKeepsEverythingElse(string value, string expected) =>
        LogValue.SingleLine(value).Should().Be(expected);

    [Fact]
    public void SingleLine_KeepsNullAsNull() =>
        LogValue.SingleLine(null).Should().BeNull();
}
