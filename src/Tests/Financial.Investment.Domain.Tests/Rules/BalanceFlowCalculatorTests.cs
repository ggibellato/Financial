using Financial.Investment.Domain.Rules;
using FluentAssertions;

namespace Financial.Investment.Domain.Tests.Rules;

[Trait("Category", "Unit")]
public class BalanceFlowCalculatorTests
{
    private static readonly DatedBalanceFlow[] Flows =
    [
        new(new DateOnly(2026, 8, 1), 500m),
        new(new DateOnly(2026, 8, 10), 1000m),
        new(new DateOnly(2026, 8, 20), -300m),
    ];

    [Fact]
    public void NetBetween_DateAfterEntry_SumsFlowsAfterEntryUpToDate()
    {
        BalanceFlowCalculator.NetBetween(Flows, new DateOnly(2026, 8, 1), new DateOnly(2026, 8, 20)).Should().Be(700m);
    }

    [Fact]
    public void NetBetween_DateBeforeEntry_SubtractsFlowsAfterDateUpToEntry()
    {
        BalanceFlowCalculator.NetBetween(Flows, new DateOnly(2026, 8, 20), new DateOnly(2026, 8, 1)).Should().Be(-700m);
    }

    [Fact]
    public void NetBetween_SameDate_IsZero()
    {
        BalanceFlowCalculator.NetBetween(Flows, new DateOnly(2026, 8, 10), new DateOnly(2026, 8, 10)).Should().Be(0m);
    }
}
