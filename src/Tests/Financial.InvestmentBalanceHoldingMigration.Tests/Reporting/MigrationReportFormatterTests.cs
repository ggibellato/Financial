using Financial.Investment.Application.DTOs;
using Financial.Investment.BalanceHoldingMigration.Reporting;
using Financial.Investment.Domain.Rules;
using FluentAssertions;

namespace Financial.InvestmentBalanceHoldingMigration.Tests.Reporting;

[Trait("Category", "Unit")]
public class MigrationReportFormatterTests
{
    private static readonly HoldingReference Grao = new("XPI", "Previdência", "Grão ARCA");
    private static readonly string NewLine = Environment.NewLine;

    [Fact]
    public void Format_VerificationFailed_ShowsTheDifferenceAndTheOutcome()
    {
        var holding = Ready(Grao) with
        {
            Status = HoldingMigrationStatus.VerificationFailed,
            Before = new MigrationFigures(2000m, 2040m),
            After = new MigrationFigures(2000m, 2020m),
        };

        var text = Format(new BalanceHoldingMigrationReportDTO([holding, holding with { Holding = Grao with { Asset = "Inco" } }], MigrationOutcome.NotWritten, MigrationNotWrittenReason.VerificationFailed));

        text.Should().Contain($"XPI/Previdência/Grão ARCA  failed verification{NewLine}")
            .And.Contain($"  Invested                   2,000.00 → 2,000.00   ok{NewLine}")
            .And.Contain($"  Current value              2,040.00 → 2,020.00   differs by 20.00{NewLine}")
            .And.EndWith($"No changes written: 2 holdings failed verification.{NewLine}");
    }

    [Fact]
    public void Format_NoCurrentValue_ReadsNotAvailable()
    {
        var holding = Ready(Grao) with { Before = new MigrationFigures(5000m, null), After = new MigrationFigures(5000m, null) };

        Format(Report(holding)).Should().Contain($"  Current value              not available → not available   ok{NewLine}");
    }

    [Fact]
    public void Format_OneSideMissing_Differs()
    {
        var holding = Ready(Grao) with { Status = HoldingMigrationStatus.VerificationFailed, After = new MigrationFigures(2000m, null) };

        Format(Report(holding)).Should().Contain("  Current value              2,100.00 → not available   differs");
    }

    [Fact]
    public void Format_NotFoundAndBlocked_PrintTheirTextAndTheOutcome()
    {
        var notFound = new HoldingMigrationResultDTO(Grao, HoldingMigrationStatus.NotFound, null, 0, 0m, 0, 0m, null, null, []);
        var blocked = new HoldingMigrationResultDTO(
            Grao with { Asset = "Inco" }, HoldingMigrationStatus.Blocked, "Can't migrate 'Inco': it has 2 sells.", 3, 3000m, 0, 0m, null, null, []);

        var text = Format(new BalanceHoldingMigrationReportDTO([notFound, blocked], MigrationOutcome.NotWritten, MigrationNotWrittenReason.HoldingsCannotBeMigrated));

        text.Should().Be(
            $"Holding 'XPI/Previdência/Grão ARCA' not found.{NewLine}{NewLine}"
            + $"Can't migrate 'Inco': it has 2 sells.{NewLine}"
            + $"  Buys → Deposits            3 → —{NewLine}{NewLine}"
            + $"No changes written: 2 holdings can't be migrated.{NewLine}");
    }

    [Fact]
    public void Format_RunStoppedBeforeConverting_ShowsDashesForAfter()
    {
        var text = Format(new BalanceHoldingMigrationReportDTO([Ready(Grao) with { After = null }], MigrationOutcome.NotWritten, MigrationNotWrittenReason.QuantityBasisRequired));

        text.Should().Contain($"  Invested                   2,000.00 → —{NewLine}");
    }

    [Theory]
    [InlineData(null, "= 10,045.45   entered 05/11/2026 with 11 units: 11,050.00 − 1,000.00 = 10,050.00")]
    [InlineData(MigratedQuantityBasis.SnapshotDate, "= 10,045.45 (used)   entered 05/11/2026 with 11 units: 11,050.00 − 1,000.00 = 10,050.00")]
    [InlineData(MigratedQuantityBasis.RetrievedAt, "= 10,045.45   entered 05/11/2026 with 11 units: 11,050.00 − 1,000.00 = 10,050.00 (used)")]
    public void Format_FlaggedEntry_ShowsBothValuesAndMarksTheOneUsed(MigratedQuantityBasis? basis, string expectedTail)
    {
        var entry = new MigratedEntryDTO(new DateOnly(2026, 10, 31), 1004.545454m, 10m, 10045.45m, new DateOnly(2026, 11, 5), 11m, 10050m, 1000m, 10045.45m);
        var holding = Ready(Grao) with { Entries = [entry] };

        Format(Report(holding), basis).Should().Contain($"    31/10/2026   1,004.545454 × 10 units   {expectedTail}{NewLine}");
    }

    [Fact]
    public void Format_QuantityBasisRequired_CountsTheFlaggedEntries()
    {
        var entry = new MigratedEntryDTO(new DateOnly(2026, 10, 31), 1000m, 1m, 1000m, new DateOnly(2026, 11, 5), 2m, 1000m, 1000m, 1000m);
        var holding = Ready(Grao) with { Entries = [entry, entry] };

        Format(new BalanceHoldingMigrationReportDTO([holding], MigrationOutcome.NotWritten, MigrationNotWrittenReason.QuantityBasisRequired))
            .Should().EndWith($"No changes written: 2 balance entries were entered after a later deposit. Check them, then pass --quantity-at snapshot-date or --quantity-at retrieved-at.{NewLine}");
    }

    [Fact]
    public void Format_Written_BacksUpConvertsAndReminds()
    {
        var holding = Ready(Grao) with { Status = HoldingMigrationStatus.Converted };

        var text = MigrationReportFormatter.Format(Report(holding, MigrationOutcome.Written), null, "copy.json", "copy.backup.json");

        text.Should().StartWith($"XPI/Previdência/Grão ARCA  converted{NewLine}")
            .And.EndWith($"Backed up copy.json to copy.backup.json.{NewLine}Converted 1 holding.{NewLine}{MigrationReportFormatter.RestartReminder}{NewLine}");
    }

    private static HoldingMigrationResultDTO Ready(HoldingReference holding) =>
        new(holding, HoldingMigrationStatus.ReadyToConvert, null, 2, 2000m, 2, 2000m,
            new MigrationFigures(2000m, 2100m), new MigrationFigures(2000m, 2100m), []);

    private static BalanceHoldingMigrationReportDTO Report(HoldingMigrationResultDTO holding, MigrationOutcome outcome = MigrationOutcome.DryRun) =>
        new([holding], outcome, null);

    private static string Format(BalanceHoldingMigrationReportDTO report, MigratedQuantityBasis? basis = null) =>
        MigrationReportFormatter.Format(report, basis, "copy.json", null);
}
