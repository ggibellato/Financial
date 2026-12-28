using Financial.CashFlow.Domain.Rules;
using FluentAssertions;

namespace Financial.CashFlow.Domain.Tests.Rules;

[Trait("Category", "Unit")]
public class AssetFiguresTests
{
    [Fact]
    [Trait("AC", "P78-F03-records-tab-in-annual-summary-04")]
    public void Of_ComparesEachAmountWithTheNextOlderOne_AndLeavesTheOldestWithoutAChange()
    {
        var figures = AssetFigures.Of([99m, 110m, 100m]);

        figures.Should().Equal(new AssetFigure(99m, -10m), new AssetFigure(110m, 10m), new AssetFigure(100m, null));
    }

    [Theory]
    [Trait("AC", "P78-F03-records-tab-in-annual-summary-05")]
    [InlineData(null, 100.0)]
    [InlineData(100.0, null)]
    [InlineData(null, null)]
    [InlineData(100.0, 0.0)]
    [InlineData(0.0, 0.0)]
    [InlineData(100.0, -50.0)]
    public void Of_WithoutBothAmountsOrAPositivePreviousOne_HasNoChange(double? amount, double? previous)
    {
        ChangeOf((decimal?)amount, (decimal?)previous).Should().BeNull();
    }

    [Fact]
    [Trait("AC", "P78-F03-records-tab-in-annual-summary-05")]
    public void Of_AMissingAmount_IsNotSkippedToAnOlderRecord()
    {
        AssetFigures.Of([120m, null, 100m]).Should().OnlyContain(figure => figure.ChangePercent == null);
    }

    [Theory]
    [Trait("AC", "P78-F03-records-tab-in-annual-summary-05")]
    [InlineData(0.0, 100.0, -100.0)]
    [InlineData(-50.0, 100.0, -150.0)]
    [InlineData(100.0, 100.0, 0.0)]
    public void Of_AFallToZeroOrBelowAndNoMove_AreChanges(double amount, double previous, double expected)
    {
        ChangeOf((decimal)amount, (decimal)previous).Should().Be((decimal)expected);
    }

    [Theory]
    [InlineData(100.04, 0.0)]
    [InlineData(100.05, 0.1)]
    [InlineData(99.95, -0.1)]
    public void Of_RoundsTheChangeToOneDecimalAwayFromZero(double amount, double expected)
    {
        ChangeOf((decimal)amount, 100m).Should().Be((decimal)expected);
    }

    [Fact]
    public void Of_WithoutAmounts_IsEmpty()
    {
        AssetFigures.Of([]).Should().BeEmpty();
    }

    private static decimal? ChangeOf(decimal? amount, decimal? previous) => AssetFigures.Of([amount, previous])[0].ChangePercent;
}
