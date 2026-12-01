using Financial.Investment.Domain.Rules;

namespace Financial.Investment.Application.DTOs;

public sealed record HoldingReference(string Broker, string Portfolio, string Asset)
{
    public string Display => $"{Broker}/{Portfolio}/{Asset}";
}

public sealed record BalanceHoldingMigrationRequest(IReadOnlyList<HoldingReference> Holdings, bool Write, MigratedQuantityBasis? QuantityBasis);

public enum HoldingMigrationStatus
{
    ReadyToConvert,
    Converted,
    AlreadyMigrated,
    NotFound,
    Blocked,
    VerificationFailed
}

public enum MigrationOutcome
{
    Written,
    DryRun,
    NotWritten
}

public enum MigrationNotWrittenReason
{
    HoldingsCannotBeMigrated,
    QuantityBasisRequired,
    VerificationFailed,
    NothingToConvert
}

public sealed record MigrationFigures(decimal Invested, decimal? CurrentValue);

public sealed record MigratedEntryDTO(
    DateOnly Date,
    decimal UnitPrice,
    decimal UnitsOnDate,
    decimal ValueAtSnapshotDate,
    DateOnly RetrievedOn,
    decimal UnitsOnRetrievedDate,
    decimal? ValueAtRetrievedAt,
    decimal DeductedDeposits,
    decimal Value)
{
    public bool IsFlagged => ValueAtRetrievedAt is not null;
}

public sealed record HoldingMigrationResultDTO(
    HoldingReference Holding,
    HoldingMigrationStatus Status,
    string? BlockerText,
    int BuyCount,
    decimal AmountBought,
    int DepositCount,
    decimal AmountDeposited,
    MigrationFigures? Before,
    MigrationFigures? After,
    IReadOnlyList<MigratedEntryDTO> Entries);

public sealed record BalanceHoldingMigrationReportDTO(
    IReadOnlyList<HoldingMigrationResultDTO> Holdings,
    MigrationOutcome Outcome,
    MigrationNotWrittenReason? NotWrittenReason)
{
    public int ConvertedCount => Holdings.Count(holding => holding.Status is HoldingMigrationStatus.Converted or HoldingMigrationStatus.ReadyToConvert);
    public int FailedCount => Holdings.Count(holding => holding.Status is HoldingMigrationStatus.NotFound or HoldingMigrationStatus.Blocked or HoldingMigrationStatus.VerificationFailed);
    public int FlaggedCount => Holdings.Sum(holding => holding.Entries.Count(entry => entry.IsFlagged));
}
