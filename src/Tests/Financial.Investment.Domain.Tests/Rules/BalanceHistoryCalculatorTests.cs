using Financial.Investment.Domain.Entities;
using Financial.Investment.Domain.Rules;
using Financial.TestUtilities;
using FluentAssertions;

namespace Financial.Investment.Domain.Tests.Rules;

[Trait("Category", "Unit")]
public class BalanceHistoryCalculatorTests
{
    [Fact]
    public void NetFlowsSincePrevious_SumsFlowsAfterThePreviousEntryUpToEachEntry()
    {
        var entries = new[] { Entry(2026, 10, 1), Entry(2026, 11, 1), Entry(2026, 9, 1) };
        var flows = new DatedBalanceFlow[]
        {
            new(new DateOnly(2026, 8, 15), 999m),
            new(new DateOnly(2026, 9, 1), 50m),
            new(new DateOnly(2026, 9, 20), 1000m),
            new(new DateOnly(2026, 10, 1), -200m),
            new(new DateOnly(2026, 10, 2), 300m),
        };

        var result = BalanceHistoryCalculator.NetFlowsSincePrevious(entries, flows);

        result.Should().BeEquivalentTo(new Dictionary<DateOnly, decimal>
        {
            [new DateOnly(2026, 10, 1)] = 800m,
            [new DateOnly(2026, 11, 1)] = 300m,
        });
    }

    [Fact]
    public void NetFlowsSincePrevious_SingleEntry_HasNoFigures()
    {
        BalanceHistoryCalculator.NetFlowsSincePrevious([Entry(2026, 10, 1)], [new DatedBalanceFlow(new DateOnly(2026, 9, 1), 10m)]).Should().BeEmpty();
    }

    private static AssetPriceSnapshot Entry(int year, int month, int day)
    {
        var date = new DateOnly(year, month, day);
        return AssetPriceSnapshot.Create(date, 1000m, ValuationMethod.ProviderValue, PriceSource.ProviderValuation, string.Empty, null, TestClock.Default, date);
    }
}
