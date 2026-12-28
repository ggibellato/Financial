using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Currencies;
using FluentAssertions;

namespace Financial.CashFlow.Domain.Tests;

[Trait("Category", "Unit")]
public class AssetRecordTests
{
    private static readonly DateOnly Date = new(2026, 7, 1);

    private readonly AssetLine _chip = AssetLine.Create("Chip", AssetSection.UnitedKingdom, Currency.GBP);
    private readonly AssetLine _barclays = AssetLine.Create("Barclays", AssetSection.UnitedKingdom, Currency.GBP);

    [Theory]
    [InlineData(1999, 1, 1)]
    [InlineData(2090, 12, 31)]
    public void Create_ForAnyDate_KeepsTheDateAndValues(int year, int month, int day)
    {
        var date = new DateOnly(year, month, day);

        var record = AssetRecord.Create(date, [AssetValue.Create(_chip, 0m)]);

        record.Id.Should().NotBeEmpty();
        record.Date.Should().Be(date);
        record.ValueOf(_chip.Id).Should().Be(0m);
    }

    [Fact]
    public void ValueOf_ALineThatIsNotInTheRecord_IsNone()
    {
        var record = AssetRecord.Create(Date, [AssetValue.Create(_chip, 0m)]);

        record.ValueOf(_barclays.Id).Should().BeNull();
        record.HasValueFor(_barclays.Id).Should().BeFalse();
        record.HasValueFor(_chip.Id).Should().BeTrue();
    }

    [Fact]
    public void Create_WithoutValues_Throws()
    {
        var act = () => AssetRecord.Create(Date, []);

        act.Should().Throw<ArgumentException>().WithMessage("Enter at least one value.");
    }

    [Fact]
    public void Create_WithTwoValuesForALine_Throws()
    {
        var act = () => AssetRecord.Create(Date, [AssetValue.Create(_chip, 1m), AssetValue.Create(_chip, 2m)]);

        act.Should().Throw<ArgumentException>().WithMessage("A line can have only one value in a record.");
    }

    [Fact]
    public void Update_ReplacesTheDateAndEveryValue()
    {
        var record = AssetRecord.Create(Date, [AssetValue.Create(_chip, 1m)]);
        var id = record.Id;

        record.Update(new DateOnly(2027, 1, 1), [AssetValue.Create(_barclays, 2m)]);

        record.Id.Should().Be(id);
        record.Date.Should().Be(new DateOnly(2027, 1, 1));
        record.Values.Should().Equal(AssetValue.Create(_barclays, 2m));
    }

    [Fact]
    public void Create_WithAValueForAnInactiveLine_Throws()
    {
        var act = () => AssetRecord.Create(Date, [AssetValue.Create(InactiveLine(), 1m)]);

        act.Should().Throw<ArgumentException>().WithMessage("This line is inactive and has no value in this record.");
    }

    [Fact]
    public void Update_OfALineDeactivatedAfterItsValueWasSaved_ChangesOrClearsTheValue()
    {
        var record = AssetRecord.Create(Date, [AssetValue.Create(_chip, 1m), AssetValue.Create(_barclays, 2m)]);
        Deactivate(_chip);

        record.Update(Date, [AssetValue.Create(_chip, 5m), AssetValue.Create(_barclays, 2m)]);
        record.ValueOf(_chip.Id).Should().Be(5m);

        record.Update(Date, [AssetValue.Create(_barclays, 2m)]);
        record.HasValueFor(_chip.Id).Should().BeFalse();
    }

    [Fact]
    public void Update_WhenRefused_ChangesNothing()
    {
        var record = AssetRecord.Create(Date, [AssetValue.Create(_chip, 1m)]);

        var act = () => record.Update(new DateOnly(2027, 1, 1), [AssetValue.Create(InactiveLine(), 1m)]);

        act.Should().Throw<ArgumentException>();
        record.Date.Should().Be(Date);
        record.Values.Should().Equal(AssetValue.Create(_chip, 1m));
    }

    private static AssetLine InactiveLine() => AssetLine.Create("FundApps", AssetSection.LifeInsurance, Currency.GBP, isActive: false);

    private static void Deactivate(AssetLine line) => line.Update(line.Name, line.Section, line.Currency, line.Note, isActive: false, hasValues: false);
}
