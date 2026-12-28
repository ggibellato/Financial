using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Domain.Rules;
using Financial.Shared.Abstractions.Currencies;
using FluentAssertions;

namespace Financial.CashFlow.Domain.Tests.Rules;

[Trait("Category", "Unit")]
public class AssetLineOrderTests
{
    private readonly AssetLine _cover = AssetLine.Create("Cover", AssetSection.LifeInsurance, Currency.GBP);
    private readonly AssetLine _chip = AssetLine.Create("Chip", AssetSection.UnitedKingdom, Currency.GBP);
    private readonly AssetLine _xp = AssetLine.Create("XP", AssetSection.Brazil, Currency.BRL);
    private readonly AssetLine _barclays = AssetLine.Create("Barclays", AssetSection.UnitedKingdom, Currency.GBP);
    private readonly AssetLine _house = AssetLine.Create("House", AssetSection.Brazil, Currency.BRL);
    private readonly AssetLine _car = AssetLine.Create("Car", AssetSection.UnitedKingdom, Currency.GBP);

    private AssetLine[] Lines => [_cover, _chip, _xp, _barclays, _house, _car];

    [Fact]
    public void Of_GroupsBySectionInDisplayOrderAndKeepsTheStoredOrderInside()
    {
        AssetLineOrder.Of(Lines).Should().Equal(_xp, _house, _chip, _barclays, _car, _cover);
    }

    [Fact]
    public void NeighbourOf_SkipsTheLinesOfOtherSections()
    {
        AssetLineOrder.NeighbourOf(Lines, _barclays, MoveDirection.Up).Should().BeSameAs(_chip);
        AssetLineOrder.NeighbourOf(Lines, _barclays, MoveDirection.Down).Should().BeSameAs(_car);
    }

    [Fact]
    public void NeighbourOf_AtTheEdgeOfTheSection_IsNone()
    {
        AssetLineOrder.NeighbourOf(Lines, _chip, MoveDirection.Up).Should().BeNull();
        AssetLineOrder.NeighbourOf(Lines, _car, MoveDirection.Down).Should().BeNull();
    }
}
