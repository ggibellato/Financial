using System.Globalization;
using System.Text;
using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Services;
using Financial.Investment.Domain.Rules;
using Financial.Shared.Abstractions.Money;

namespace Financial.Investment.BalanceHoldingMigration.Reporting;

public static class MigrationReportFormatter
{
    public const string RestartReminder = "Restart the app so it loads the converted holdings: the data file is read once at startup.";

    private const string NotYet = "—";
    private const string LabelFormat = "  {0,-27}";

    public static string Format(BalanceHoldingMigrationReportDTO report, MigratedQuantityBasis? basis, string dataPath, string? backupPath)
    {
        ArgumentNullException.ThrowIfNull(report);
        var text = new StringBuilder();
        foreach (var holding in report.Holdings)
        {
            AppendHolding(text, holding, basis);
            text.AppendLine();
        }

        foreach (var line in OutcomeLines(report, dataPath, backupPath))
        {
            text.AppendLine(line);
        }

        return text.ToString();
    }

    private static void AppendHolding(StringBuilder text, HoldingMigrationResultDTO holding, MigratedQuantityBasis? basis)
    {
        switch (holding.Status)
        {
            case HoldingMigrationStatus.NotFound:
                text.AppendLine($"Holding '{holding.Holding.Display}' not found.");
                return;
            case HoldingMigrationStatus.AlreadyMigrated:
                text.AppendLine($"{holding.Holding.Display}  already migrated, skipped");
                return;
            case HoldingMigrationStatus.Blocked:
                text.AppendLine(holding.BlockerText);
                AppendRow(text, "Buys → Deposits", $"{holding.BuyCount} → {NotYet}");
                return;
        }

        text.AppendLine($"{holding.Holding.Display}  {StatusWord(holding.Status)}");
        AppendRow(text, "Buys → Deposits", $"{holding.BuyCount} → {holding.DepositCount}");
        AppendRow(text, "Amount bought → deposited", $"{Money(holding.AmountBought)} → {Money(holding.AmountDeposited)}");
        AppendRow(text, "Invested", Compared(holding.Before?.Invested, holding.After?.Invested, holding.After is not null));
        AppendRow(text, "Current value", Compared(holding.Before?.CurrentValue, holding.After?.CurrentValue, holding.After is not null));
        if (holding.Entries.Count == 0)
        {
            return;
        }

        text.AppendLine("  Balance entries");
        foreach (var entry in holding.Entries)
        {
            text.AppendLine($"    {Date(entry.Date)}   {EntryLine(entry, basis)}");
        }
    }

    private static string EntryLine(MigratedEntryDTO entry, MigratedQuantityBasis? basis)
    {
        var atDate = $"{UnitValue(entry.UnitPrice)} × {Units(entry.UnitsOnDate)} units   = {Money(entry.ValueAtSnapshotDate)}";
        if (!entry.IsFlagged)
        {
            return atDate;
        }

        var gross = MoneyRounding.ToCents(entry.UnitPrice * entry.UnitsOnRetrievedDate);
        var atRetrieved = $"entered {Date(entry.RetrievedOn)} with {Units(entry.UnitsOnRetrievedDate)} units: "
            + $"{Money(gross)} − {Money(entry.DeductedDeposits)} = {Money(entry.ValueAtRetrievedAt!.Value)}";
        return basis switch
        {
            MigratedQuantityBasis.SnapshotDate => $"{atDate} (used)   {atRetrieved}",
            MigratedQuantityBasis.RetrievedAt => $"{atDate}   {atRetrieved} (used)",
            _ => $"{atDate}   {atRetrieved}",
        };
    }

    private static string Compared(decimal? before, decimal? after, bool isConverted)
    {
        var shown = $"{OrNotAvailable(before)} → {(isConverted ? OrNotAvailable(after) : NotYet)}";
        if (!isConverted)
        {
            return shown;
        }

        if (BalanceHoldingMigrationService.Agrees(before, after))
        {
            return $"{shown}   ok";
        }

        return before is { } first && after is { } second ? $"{shown}   differs by {Money(Math.Abs(first - second))}" : $"{shown}   differs";
    }

    private static IEnumerable<string> OutcomeLines(BalanceHoldingMigrationReportDTO report, string dataPath, string? backupPath)
    {
        switch (report.Outcome, report.NotWrittenReason)
        {
            case (MigrationOutcome.Written, _):
                if (backupPath is not null)
                {
                    yield return $"Backed up {dataPath} to {backupPath}.";
                }

                yield return $"Converted {Holdings(report.ConvertedCount)}.";
                yield return RestartReminder;
                break;
            case (MigrationOutcome.DryRun, _):
                yield return $"No changes written: dry run. Run again with --write to convert {Holdings(report.ConvertedCount)}.";
                break;
            case (_, MigrationNotWrittenReason.NothingToConvert):
                yield return "No changes written: every holding is already migrated.";
                break;
            case (_, MigrationNotWrittenReason.HoldingsCannotBeMigrated):
                yield return $"No changes written: {Holdings(report.FailedCount)} can't be migrated.";
                break;
            case (_, MigrationNotWrittenReason.QuantityBasisRequired):
                yield return $"No changes written: {Entries(report.FlaggedCount)} entered after a later deposit. "
                    + "Check them, then pass --quantity-at snapshot-date or --quantity-at retrieved-at.";
                break;
            case (_, MigrationNotWrittenReason.VerificationFailed):
                yield return $"No changes written: {Holdings(report.FailedCount)} failed verification.";
                break;
        }
    }

    private static string StatusWord(HoldingMigrationStatus status) => status switch
    {
        HoldingMigrationStatus.Converted => "converted",
        HoldingMigrationStatus.VerificationFailed => "failed verification",
        _ => "ready to convert",
    };

    private static void AppendRow(StringBuilder text, string label, string value) =>
        text.AppendLine(string.Format(CultureInfo.InvariantCulture, LabelFormat, label) + value);

    private static string Holdings(int count) => count == 1 ? "1 holding" : $"{count} holdings";

    private static string Entries(int count) => count == 1 ? "1 balance entry was" : $"{count} balance entries were";

    private static string OrNotAvailable(decimal? value) => value is { } amount ? Money(amount) : "not available";

    private static string Money(decimal value) => value.ToString("#,##0.00", CultureInfo.InvariantCulture);

    private static string UnitValue(decimal value) => value.ToString("#,##0.00##########################", CultureInfo.InvariantCulture);

    private static string Units(decimal value) => value.ToString("0.############################", CultureInfo.InvariantCulture);

    private static string Date(DateOnly date) => date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
}
