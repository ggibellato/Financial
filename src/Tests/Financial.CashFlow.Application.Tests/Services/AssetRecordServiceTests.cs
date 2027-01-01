using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Exceptions;
using Financial.CashFlow.Application.Services;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Currencies;
using Financial.Shared.Abstractions.Observability;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.CashFlow.Application.Tests.Services;

[Trait("Category", "Unit")]
public class AssetRecordServiceTests
{
    private const string Span = "CashFlow.AssetRecordService.";

    private static readonly DateOnly July = new(2026, 7, 1);
    private static readonly DateOnly January = new(2027, 1, 1);

    private readonly StubCashFlowRepository _repository;
    private readonly RecordingTelemetryTracer _tracer;
    private readonly RecordingLogger<AssetRecordService> _logger;
    private readonly AssetRecordService _sut;
    private readonly AssetLine _chip;
    private readonly AssetLine _flat;

    public AssetRecordServiceTests()
    {
        _repository = new StubCashFlowRepository();
        _tracer = new RecordingTelemetryTracer();
        _logger = new RecordingLogger<AssetRecordService>();
        _sut = new AssetRecordService(_repository, _tracer, _logger);
        _chip = AddLine(AssetLine.Create("Chip", AssetSection.UnitedKingdom, Currency.GBP, "Two ISA accounts"));
        _flat = AddLine(AssetLine.Create("Flat", AssetSection.Brazil, Currency.BRL));
    }

    [Fact]
    public void GetAssetRecords_ListsTheDatesNewestFirst()
    {
        var older = AddRecord(July);
        var newer = AddRecord(January);

        var result = _sut.GetAssetRecords();

        result.Select(record => record.Id).Should().Equal(newer.Id, older.Id);
        result.Select(record => record.Date).Should().Equal(January, July);
        _tracer.ShouldHaveSucceededSpan(Span + "GetAssetRecords");
    }

    [Fact]
    public void GetNewAssetRecord_WithoutRecords_HasTheActiveLinesWithoutValuesAndSavesNothing()
    {
        AddLine(AssetLine.Create("FundApps", AssetSection.LifeInsurance, Currency.GBP, isActive: false));

        var result = _sut.GetNewAssetRecord();

        using (new AssertionScope())
        {
            result.Id.Should().BeNull();
            result.Date.Should().BeNull();
            result.Lines.Select(line => line.Name).Should().Equal("Flat", "Chip");
            result.Lines.Should().OnlyContain(line => line.Value == null);
            result.Totals.Select(total => (total.Section, total.Currency, total.Total)).Should().Equal(("Brazil", "BRL", null), ("UnitedKingdom", "GBP", null));
            _repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveSucceededSpan(Span + "GetNewAssetRecord");
        }
    }

    [Fact]
    public void GetNewAssetRecord_StartsWithTheNewestRecordsValuesOfTheActiveLines()
    {
        var sold = AddLine(AssetLine.Create("Sold account", AssetSection.UnitedKingdom, Currency.GBP));
        _repository.AddAssetRecord(AssetRecord.Create(January, [AssetValue.Create(_chip, 20m), AssetValue.Create(sold, 5m)]));
        _repository.AddAssetRecord(AssetRecord.Create(July, [AssetValue.Create(_chip, 10.5m), AssetValue.Create(_flat, 7m)]));
        _repository.UpdateAssetLine(sold.Id, sold.Name, sold.Section, sold.Currency, sold.Note, isActive: false, null, null);

        var result = _sut.GetNewAssetRecord();

        using (new AssertionScope())
        {
            result.Id.Should().BeNull();
            result.Date.Should().BeNull();
            result.Lines.Select(line => (line.Name, line.Value)).Should().Equal(("Flat", null), ("Chip", 20m));
            result.Totals.Select(total => total.Total).Should().Equal(null, 20m);
            _repository.SaveChangesCallCount.Should().Be(0);
        }
    }

    [Fact]
    public void GetAssetRecord_ReturnsEveryFieldOfItsLinesAndTheTotals()
    {
        var record = AddRecord(July);

        var result = _sut.GetAssetRecord(record.Id);

        using (new AssertionScope())
        {
            result.Id.Should().Be(record.Id);
            result.Date.Should().Be(July);
            result.Lines[0].Value.Should().BeNull();
            result.Lines[1].Should().BeEquivalentTo(new AssetRecordLineDTO
            {
                AssetLineId = _chip.Id, Name = "Chip", Section = "UnitedKingdom", Currency = "GBP", Note = "Two ISA accounts", IsActive = true, Value = 10.5m
            });
            result.Totals.Select(total => total.Total).Should().Equal(null, 10.5m);
            _repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveSucceededSpan(Span + "GetAssetRecord");
        }
    }

    [Fact]
    public async Task CreateAssetRecordAsync_SavesTheDateAndOnlyTheGivenValues()
    {
        var result = await _sut.CreateAssetRecordAsync(Request(January, (_flat, 0m)));

        using (new AssertionScope())
        {
            var record = _repository.AssetRecords.Should().ContainSingle().Subject;
            record.Date.Should().Be(January);
            record.Values.Should().Equal(AssetValue.Create(_flat, 0m));
            result.Id.Should().Be(record.Id);
            result.Lines.Select(line => line.Value).Should().Equal(0m, null);
            _repository.SaveChangesCallCount.Should().Be(1);
            _tracer.ShouldHaveSucceededSpan(Span + "CreateAssetRecord")
                .Attributes[TelemetryAttributeKeys.EntityId].Should().Be(record.Id.ToString());
        }
    }

    [Fact]
    public async Task CreateAssetRecordAsync_ForADateWithARecord_IsRefused()
    {
        AddRecord(January);

        var act = async () => await _sut.CreateAssetRecordAsync(Request(January, (_chip, 1m)));

        await act.Should().ThrowAsync<DuplicateRecordDateException>()
            .WithMessage("There is already a record for 1 Jan 2027. Open it or choose another date.");
        _repository.AssetRecords.Should().ContainSingle();
        _repository.SaveChangesCallCount.Should().Be(0);
        _tracer.ShouldHaveFailedSpan<DuplicateRecordDateException>(Span + "CreateAssetRecord");
        _logger.Entries.Select(entry => entry.Message).Should().Equal("CreateAssetRecord started");
    }

    [Fact]
    public async Task CreateAssetRecordAsync_WithAnUnknownLine_IsRefused()
    {
        var unknown = AssetLine.Create("Unknown", AssetSection.Brazil, Currency.BRL);

        var act = async () => await _sut.CreateAssetRecordAsync(Request(January, (unknown, 1m)));

        await act.Should().ThrowAsync<ArgumentException>().WithMessage($"Asset line '{unknown.Id}' is not recognized.");
        _repository.AssetRecords.Should().BeEmpty();
    }

    [Fact]
    public async Task UpdateAssetRecordAsync_ReplacesTheValuesAndMayKeepItsDate()
    {
        var record = AddRecord(July);

        var result = await _sut.UpdateAssetRecordAsync(record.Id, Request(July, (_flat, -20m)));

        using (new AssertionScope())
        {
            record.Values.Should().Equal(AssetValue.Create(_flat, -20m));
            result.Totals.Select(total => total.Total).Should().Equal(-20m, null);
            _repository.SaveChangesCallCount.Should().Be(1);
            _tracer.ShouldHaveSucceededSpan(Span + "UpdateAssetRecord");
        }
    }

    [Fact]
    public async Task UpdateAssetRecordAsync_ToAnotherRecordsDate_IsRefusedAndChangesNothing()
    {
        AddRecord(January);
        var record = AddRecord(July);

        var act = async () => await _sut.UpdateAssetRecordAsync(record.Id, Request(January, (_flat, 1m)));

        await act.Should().ThrowAsync<DuplicateRecordDateException>();
        record.Date.Should().Be(July);
        _tracer.ShouldHaveFailedSpan<DuplicateRecordDateException>(Span + "UpdateAssetRecord");
    }

    [Fact]
    public async Task UpdateAssetRecordAsync_WithoutValues_IsRefusedByTheRecord()
    {
        var record = AddRecord(July);

        var act = async () => await _sut.UpdateAssetRecordAsync(record.Id, Request(July));

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("Enter at least one value.");
        _repository.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task DeleteAssetRecordAsync_RemovesOnlyThatRecord()
    {
        var record = AddRecord(July);
        AddRecord(January);

        await _sut.DeleteAssetRecordAsync(record.Id);

        _repository.AssetRecords.Should().ContainSingle().Which.Date.Should().Be(January);
        _repository.SaveChangesCallCount.Should().Be(1);
        _tracer.ShouldHaveSucceededSpan(Span + "DeleteAssetRecord");
    }

    [Fact]
    public async Task AnUnknownRecord_IsRefused()
    {
        var id = Guid.NewGuid();

        FluentActions.Invoking(() => _sut.GetAssetRecord(id)).Should().Throw<KeyNotFoundException>();
        await FluentActions.Awaiting(() => _sut.UpdateAssetRecordAsync(id, Request(July, (_chip, 1m)))).Should().ThrowAsync<KeyNotFoundException>();
        await FluentActions.Awaiting(() => _sut.DeleteAssetRecordAsync(id)).Should().ThrowAsync<KeyNotFoundException>();

        _tracer.ShouldHaveFailedSpan<KeyNotFoundException>(Span + "GetAssetRecord");
        _tracer.ShouldHaveFailedSpan<KeyNotFoundException>(Span + "DeleteAssetRecord");
    }

    [Fact]
    public void Reads_WhenTheRepositoryFails_RecordTheFailedSpan()
    {
        _repository.ThrowOnNextRead = new InvalidOperationException("Simulated read failure.");
        FluentActions.Invoking(() => _sut.GetAssetRecords()).Should().Throw<InvalidOperationException>();

        _repository.ThrowOnNextRead = new InvalidOperationException("Simulated read failure.");
        FluentActions.Invoking(() => _sut.GetNewAssetRecord()).Should().Throw<InvalidOperationException>();

        _tracer.ShouldHaveFailedSpan<InvalidOperationException>(Span + "GetAssetRecords");
        _tracer.ShouldHaveFailedSpan<InvalidOperationException>(Span + "GetNewAssetRecord");
    }

    private AssetLine AddLine(AssetLine line)
    {
        _repository.AddAssetLine(line);
        return line;
    }

    private AssetRecord AddRecord(DateOnly date)
    {
        var record = AssetRecord.Create(date, [AssetValue.Create(_chip, 10.5m)]);
        _repository.AddAssetRecord(record);
        return record;
    }

    private static AssetRecordSaveDTO Request(DateOnly date, params (AssetLine Line, decimal Value)[] values) => new()
    {
        Date = date,
        Values = values.Select(value => new AssetRecordValueDTO { AssetLineId = value.Line.Id, Value = value.Value }).ToList()
    };
}
