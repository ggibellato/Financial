using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Services;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Currencies;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.CashFlow.Application.Tests.Services;

[Trait("Category", "Unit")]
public class AssetRecordComparisonServiceTests
{
    private const string Operation = "GetAssetRecordComparisonUpToYear";
    private const string Span = $"CashFlow.AssetRecordComparisonService.{Operation}";

    private static readonly DateOnly January2026 = new(2026, 1, 1);
    private static readonly DateOnly December2026 = new(2026, 12, 31);
    private static readonly DateOnly January2027 = new(2027, 1, 1);

    private readonly StubCashFlowRepository _repository;
    private readonly RecordingTelemetryTracer _tracer;
    private readonly RecordingLogger<AssetRecordComparisonService> _logger;
    private readonly AssetRecordComparisonService _sut;
    private readonly AssetLine _chip;
    private readonly AssetLine _flat;
    private readonly AssetLine _cover;

    public AssetRecordComparisonServiceTests()
    {
        _repository = new StubCashFlowRepository();
        _tracer = new RecordingTelemetryTracer();
        _logger = new RecordingLogger<AssetRecordComparisonService>();
        _sut = new AssetRecordComparisonService(_repository, _tracer, _logger);
        _cover = AddLine(AssetLine.Create("Cover", AssetSection.LifeInsurance, Currency.GBP));
        _chip = AddLine(AssetLine.Create("Chip", AssetSection.UnitedKingdom, Currency.GBP, "Two ISA accounts"));
        _flat = AddLine(AssetLine.Create("Flat", AssetSection.Brazil, Currency.BRL));
    }

    [Fact]
    [Trait("AC", "P78-F03-records-tab-in-annual-summary-01")]
    public void GetAssetRecordComparisonUpToYear_HasTheRecordsOfTheYearAndBefore_NewestFirst()
    {
        var oldest = AddRecord(January2026, (_chip, 100m));
        AddRecord(January2027, (_chip, 300m));
        var newest = AddRecord(December2026, (_chip, 110m));

        var result = _sut.GetAssetRecordComparisonUpToYear(2026);

        using (new AssertionScope())
        {
            result.Records.Select(record => (record.Id, record.Date)).Should().Equal((newest.Id, December2026), (oldest.Id, January2026));
            result.HasLaterRecords.Should().BeTrue();
            LineNamed(result, "Chip").Figures.Select(figure => (figure.Amount, figure.ChangePercent)).Should().Equal((110m, 10m), (100m, null));
            _repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveSucceededSpan(Span);
            _logger.Entries.Select(entry => entry.Message).Should().Equal($"{Operation} started", $"{Operation} completed");
        }
    }

    [Fact]
    [Trait("AC", "P78-F03-records-tab-in-annual-summary-02")]
    public void GetAssetRecordComparisonUpToYear_ListsLinesBySection_AndInactiveOnesOnlyWithAValueInAShownRecord()
    {
        var sold = AddLine(AssetLine.Create("Sold flat", AssetSection.Brazil, Currency.BRL));
        var closed = AddLine(AssetLine.Create("Closed", AssetSection.UnitedKingdom, Currency.GBP));
        AddRecord(January2026, (sold, 1m));
        AddRecord(January2027, (closed, 1m));
        Deactivate(sold);
        Deactivate(closed);

        var result = _sut.GetAssetRecordComparisonUpToYear(2026);

        result.Lines.Select(line => (line.Name, line.IsActive)).Should().Equal(("Flat", true), ("Sold flat", false), ("Chip", true), ("Cover", true));
    }

    [Fact]
    public void GetAssetRecordComparisonUpToYear_ReturnsEveryFieldOfALine()
    {
        AddRecord(January2026, (_chip, 10.5m));

        var result = _sut.GetAssetRecordComparisonUpToYear(2026);

        LineNamed(result, "Chip").Should().BeEquivalentTo(new AssetComparisonLineDTO
        {
            AssetLineId = _chip.Id, Name = "Chip", Section = "UnitedKingdom", Currency = "GBP", Note = "Two ISA accounts", IsActive = true,
            Figures = [new AssetFigureDTO { Amount = 10.5m }]
        });
    }

    [Fact]
    [Trait("AC", "P78-F03-records-tab-in-annual-summary-03")]
    [Trait("AC", "P78-F03-records-tab-in-annual-summary-04")]
    public void GetAssetRecordComparisonUpToYear_ComparesTheSectionTotals_WithoutLifeInsurance()
    {
        var barclays = AddLine(AssetLine.Create("Barclays", AssetSection.UnitedKingdom, Currency.GBP));
        AddRecord(January2026, (_chip, 100m), (_cover, 5m));
        AddRecord(January2027, (_chip, 100m), (barclays, 50m), (_flat, 7m));

        var result = _sut.GetAssetRecordComparisonUpToYear(2027);

        result.Totals.Should().BeEquivalentTo(
            [
                new AssetComparisonTotalDTO { Section = "Brazil", Currency = "BRL", Figures = [new AssetFigureDTO { Amount = 7m }, new AssetFigureDTO()] },
                new AssetComparisonTotalDTO { Section = "UnitedKingdom", Currency = "GBP", Figures = [new AssetFigureDTO { Amount = 150m, ChangePercent = 50m }, new AssetFigureDTO { Amount = 100m }] }
            ],
            options => options.WithStrictOrdering());
        result.HasLaterRecords.Should().BeFalse();
    }

    [Fact]
    [Trait("AC", "P78-F03-records-tab-in-annual-summary-08")]
    public void GetAssetRecordComparisonUpToYear_BeforeEveryRecord_HasNoRecordsAndSaysThereAreLaterOnes()
    {
        AddRecord(January2026, (_chip, 100m));

        var result = _sut.GetAssetRecordComparisonUpToYear(2025);

        using (new AssertionScope())
        {
            result.Records.Should().BeEmpty();
            result.Totals.Should().BeEmpty();
            result.HasLaterRecords.Should().BeTrue();
        }
    }

    [Fact]
    public void GetAssetRecordComparisonUpToYear_WhenTheRepositoryFails_RecordsTheFailedSpan()
    {
        _repository.ThrowOnNextRead = new InvalidOperationException("Simulated read failure.");

        FluentActions.Invoking(() => _sut.GetAssetRecordComparisonUpToYear(2026)).Should().Throw<InvalidOperationException>();

        _tracer.ShouldHaveFailedSpan<InvalidOperationException>(Span);
        _logger.Entries.Select(entry => entry.Message).Should().Equal($"{Operation} started");
    }

    private static AssetComparisonLineDTO LineNamed(AssetRecordComparisonDTO comparison, string name) =>
        comparison.Lines.Single(line => line.Name == name);

    private AssetLine AddLine(AssetLine line)
    {
        _repository.AddAssetLine(line);
        return line;
    }

    private void Deactivate(AssetLine line) =>
        _repository.UpdateAssetLine(line.Id, line.Name, line.Section, line.Currency, line.Note, isActive: false);

    private AssetRecord AddRecord(DateOnly date, params (AssetLine Line, decimal Value)[] values)
    {
        var record = AssetRecord.Create(date, values.Select(value => AssetValue.Create(value.Line, value.Value)).ToList());
        _repository.AddAssetRecord(record);
        return record;
    }
}
