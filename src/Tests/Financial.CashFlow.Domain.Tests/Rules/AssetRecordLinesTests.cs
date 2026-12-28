using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Domain.Rules;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Currencies;
using FluentAssertions;

namespace Financial.CashFlow.Domain.Tests.Rules;

[Trait("Category", "Unit")]
public class AssetRecordLinesTests
{
    private readonly AssetLine _cover = AssetLine.Create("Cover", AssetSection.LifeInsurance, Currency.GBP);
    private readonly AssetLine _sold = AssetLine.Create("Sold flat", AssetSection.Brazil, Currency.BRL);
    private readonly AssetLine _closed = AssetLine.Create("Closed account", AssetSection.UnitedKingdom, Currency.GBP, isActive: false);
    private readonly AssetLine _chip = AssetLine.Create("Chip", AssetSection.UnitedKingdom, Currency.GBP);
    private readonly AssetRecord _record;

    public AssetRecordLinesTests()
    {
        _record = AssetRecord.Create(new DateOnly(2026, 7, 1), [AssetValue.Create(_sold, 0m)]);
        _sold.Update(_sold.Name, _sold.Section, _sold.Currency, null, isActive: false, hasValues: false);
    }

    private AssetLine[] Lines => [_cover, _sold, _closed, _chip];

    [Fact]
    public void Of_WithoutRecords_IsTheActiveLinesInOrder()
    {
        AssetRecordLines.Of(Lines, []).Should().Equal(_chip, _cover);
    }

    [Fact]
    public void Of_ARecord_AddsItsInactiveLinesWithAValue()
    {
        AssetRecordLines.Of(Lines, [_record]).Should().Equal(_sold, _chip, _cover);
    }
}
