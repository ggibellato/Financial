using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Interfaces;
using Financial.Investment.Application.Services;
using Financial.Investment.Domain.Entities;
using Financial.Investment.Domain.Rules;
using Financial.Shared.Abstractions.Currencies;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.Extensions.Logging;

namespace Financial.Investment.Infrastructure.Tests.Services;

[Trait("Category", "Integration")]
public sealed class BalanceHoldingMigrationServiceTests : IDisposable
{
    private const string Broker = "XPI";
    private const string Portfolio = "Default";
    private const string Grao = "GRAO69";
    private const string Inco = "INCO69";
    private const string SpanName = "Investment.BalanceHoldingMigrationService.MigrateHoldings";

    private static readonly HoldingReference GraoHolding = new(Broker, Portfolio, Grao);
    private static readonly HoldingReference IncoHolding = new(Broker, Portfolio, Inco);

    private readonly PersistedInvestmentFile _file = new();
    private readonly RecordingTelemetryTracer _tracer = new();
    private readonly RecordingLogger<BalanceHoldingMigrationService> _logger = new();
    private readonly Dictionary<string, List<Guid>> _buyIds = new();

    public BalanceHoldingMigrationServiceTests()
    {
        var grao = Workaround(Grao, [(new DateTime(2026, 8, 1, 10, 30, 0), 1000m, 0m), (new DateTime(2026, 9, 1), 1000m, 2.5m)]);
        AddPrice(grao, new DateOnly(2026, 8, 31), 1020m, new DateOnly(2026, 8, 31));
        AddPrice(grao, new DateOnly(2026, 9, 30), 1050.123456789m, new DateOnly(2026, 9, 30));
        var inco = Workaround(Inco, [(new DateTime(2026, 7, 1), 5000m, 0m)]);
        AddPrice(inco, new DateOnly(2026, 9, 30), 5400m, new DateOnly(2026, 9, 30));
        Seed(grao, inco);
    }

    [Fact]
    [Trait("AC", "P69-F05-balance-holding-migration-tool-01")]
    public async Task MigrateAsync_Write_ConvertsEveryBuyToADeposit()
    {
        await MigrateAsync(write: true, GraoHolding, IncoHolding);

        var grao = _file.ReloadAsset(Broker, Portfolio, Grao);
        var inco = _file.ReloadAsset(Broker, Portfolio, Inco);
        using (new AssertionScope())
        {
            grao.Transactions.Select(t => (t.Id, t.Date, t.Type, t.Amount, t.Fees, t.Quantity, t.UnitPrice)).Should().Equal(
                (_buyIds[Grao][0], new DateTime(2026, 8, 1, 10, 30, 0), Transaction.TransactionType.Deposit, (decimal?)1000m, 0m, 0m, 0m),
                (_buyIds[Grao][1], new DateTime(2026, 9, 1), Transaction.TransactionType.Deposit, (decimal?)1000m, 2.5m, 0m, 0m));
            inco.Transactions.Select(t => (t.Id, t.Type, t.Amount)).Should().Equal((_buyIds[Inco][0], Transaction.TransactionType.Deposit, (decimal?)5000m));
        }
    }

    [Fact]
    [Trait("AC", "P69-F05-balance-holding-migration-tool-02")]
    public async Task MigrateAsync_Write_ConvertsEveryPriceToABalanceEntry()
    {
        await MigrateAsync(write: true, GraoHolding);

        var grao = _file.ReloadAsset(Broker, Portfolio, Grao);
        grao.PriceSnapshots.OrderBy(p => p.Date).Select(p => (p.Date, p.Price, p.Source, p.RetrievedAt)).Should().Equal(
            (new DateOnly(2026, 8, 31), 1020m, PriceSource.ProviderValuation, RetrievedAt(new DateOnly(2026, 8, 31))),
            (new DateOnly(2026, 9, 30), 2100.25m, PriceSource.ProviderValuation, RetrievedAt(new DateOnly(2026, 9, 30))));
    }

    [Fact]
    [Trait("AC", "P69-F05-balance-holding-migration-tool-03")]
    public async Task MigrateAsync_Write_KeepsTheUnitValueInTheSourceReference()
    {
        await MigrateAsync(write: true, GraoHolding);

        _file.ReloadAsset(Broker, Portfolio, Grao).PriceSnapshots.OrderBy(p => p.Date).Select(p => p.SourceReference).Should().Equal(
            "migrated: unit value 1020 × 1 units",
            "migrated: unit value 1050.123456789 × 2 units");
    }

    [Fact]
    [Trait("AC", "P69-F05-balance-holding-migration-tool-05")]
    public async Task MigrateAsync_Write_InvestedAndCurrentValueMatch()
    {
        var report = await MigrateAsync(write: true, GraoHolding, IncoHolding);

        using (new AssertionScope())
        {
            report.Outcome.Should().Be(MigrationOutcome.Written);
            report.Holdings.Select(h => (h.Holding, h.Status, h.Before, h.After)).Should().Equal(
                (GraoHolding, HoldingMigrationStatus.Converted, new MigrationFigures(2002.5m, 2100.246913578m), new MigrationFigures(2002.5m, 2100.25m)),
                (IncoHolding, HoldingMigrationStatus.Converted, new MigrationFigures(5000m, 5400m), new MigrationFigures(5000m, 5400m)));
            report.Holdings[0].Should().Match<HoldingMigrationResultDTO>(h => h.BuyCount == 2 && h.AmountBought == 2000m && h.DepositCount == 2 && h.AmountDeposited == 2000m);
        }
    }

    [Fact]
    [Trait("AC", "P69-CF-cross-feature-07")]
    public async Task MigrateAsync_Write_ReloadedHoldingIsTrackedByBalanceWithDepositsAndEntries()
    {
        await MigrateAsync(write: true, GraoHolding);

        var grao = _file.ReloadAsset(Broker, Portfolio, Grao);
        using (new AssertionScope())
        {
            grao.IsTrackedByBalance.Should().BeTrue();
            grao.Transactions.Should().OnlyContain(t => t.Type == Transaction.TransactionType.Deposit);
            grao.RemainingInvested.Should().Be(2002.5m);
            HoldingValuationCalculator.Calculate(grao, TestClock.Today).MarketValue.Should().Be(2100.25m);
        }
    }

    [Fact]
    public async Task MigrateAsync_Write_SavesEveryHoldingInOneWrite()
    {
        var storage = _file.RecordingStorage();

        await CreateService(_file.OpenRepository(storage)).MigrateAsync(Request(write: true, GraoHolding, IncoHolding));

        storage.WriteCount.Should().Be(1);
        _tracer.ShouldHaveSucceededSpan(SpanName);
    }

    [Fact]
    public async Task MigrateAsync_DryRun_ReportsAndWritesNothing()
    {
        var storage = _file.RecordingStorage();
        var repository = _file.OpenRepository(storage);

        var report = await CreateService(repository).MigrateAsync(Request(write: false, GraoHolding));

        using (new AssertionScope())
        {
            report.Outcome.Should().Be(MigrationOutcome.DryRun);
            report.Holdings.Single().Status.Should().Be(HoldingMigrationStatus.ReadyToConvert);
            report.Holdings.Single().After.Should().Be(new MigrationFigures(2002.5m, 2100.25m));
            storage.WriteCount.Should().Be(0);
            repository.GetAsset(Broker, Portfolio, Grao)!.IsTrackedByBalance.Should().BeFalse();
            _file.ReloadAsset(Broker, Portfolio, Grao).IsTrackedByBalance.Should().BeFalse();
        }
    }

    [Fact]
    public async Task MigrateAsync_VerificationFails_NotWrittenAndRolledBack()
    {
        var late = Workaround("LATE69", [(new DateTime(2026, 8, 1), 1000m, 0m), (new DateTime(2026, 9, 10), 1000m, 0m)]);
        AddPrice(late, new DateOnly(2026, 8, 31), 1020m, new DateOnly(2026, 8, 31));
        Seed(late);
        var storage = _file.RecordingStorage();
        var repository = _file.OpenRepository(storage);

        var report = await CreateService(repository).MigrateAsync(Request(write: true, new HoldingReference(Broker, Portfolio, "LATE69"), GraoHolding));

        using (new AssertionScope())
        {
            report.Outcome.Should().Be(MigrationOutcome.NotWritten);
            report.NotWrittenReason.Should().Be(MigrationNotWrittenReason.VerificationFailed);
            report.Holdings[0].Status.Should().Be(HoldingMigrationStatus.VerificationFailed);
            report.Holdings[0].Before.Should().Be(new MigrationFigures(2000m, 2040m));
            report.Holdings[0].After.Should().Be(new MigrationFigures(2000m, 2020m));
            storage.WriteCount.Should().Be(0);
            repository.GetAsset(Broker, Portfolio, Grao)!.IsTrackedByBalance.Should().BeFalse();
            _logger.Entries.Should().ContainSingle(e => e.Level == LogLevel.Warning).Which.Message.Should().Be("MigrateHoldings not written MigrationAbortedException");
        }
    }

    [Fact]
    public async Task MigrateAsync_StorageFails_PropagatesAndChangesNothing()
    {
        var repository = _file.OpenRepository(failWrites: true);

        var act = () => CreateService(repository).MigrateAsync(Request(write: true, GraoHolding));

        await act.Should().ThrowAsync<IOException>();
        _tracer.ShouldHaveFailedSpan<IOException>(SpanName);
        repository.GetAsset(Broker, Portfolio, Grao)!.IsTrackedByBalance.Should().BeFalse();
        _file.ReloadAsset(Broker, Portfolio, Grao).IsTrackedByBalance.Should().BeFalse();
    }

    [Fact]
    public async Task MigrateAsync_DuplicateHolding_IsConvertedOnce()
    {
        var report = await MigrateAsync(write: true, GraoHolding, GraoHolding);

        report.Holdings.Should().ContainSingle();
    }

    [Fact]
    public async Task MigrateAsync_HoldingNotFoundOrBlocked_WritesNothing()
    {
        var sold = Workaround("SOLD69", [(new DateTime(2026, 8, 1), 1000m, 0m)]);
        sold.AddTransaction(Transaction.Create(new DateTime(2026, 9, 1), Transaction.TransactionType.Sell, 1m, 1100m, 0m));
        Seed(sold);
        var storage = _file.RecordingStorage();

        var report = await CreateService(_file.OpenRepository(storage)).MigrateAsync(
            Request(write: true, new HoldingReference(Broker, Portfolio, "NOPE69"), new HoldingReference(Broker, Portfolio, "SOLD69"), GraoHolding));

        using (new AssertionScope())
        {
            report.NotWrittenReason.Should().Be(MigrationNotWrittenReason.HoldingsCannotBeMigrated);
            report.Holdings.Select(h => (h.Status, h.BlockerText)).Should().Equal(
                (HoldingMigrationStatus.NotFound, null),
                (HoldingMigrationStatus.Blocked, "Can't migrate 'SOLD69': it has 1 sell, 1 realised gain."),
                (HoldingMigrationStatus.ReadyToConvert, null));
            storage.WriteCount.Should().Be(0);
        }
    }

    [Fact]
    public async Task MigrateAsync_AlreadyMigratedHolding_IsSkippedAndOthersConvert()
    {
        await MigrateAsync(write: true, GraoHolding);

        var report = await MigrateAsync(write: true, GraoHolding, IncoHolding);

        using (new AssertionScope())
        {
            report.Outcome.Should().Be(MigrationOutcome.Written);
            report.Holdings.Select(h => h.Status).Should().Equal(HoldingMigrationStatus.AlreadyMigrated, HoldingMigrationStatus.Converted);
        }
    }

    [Fact]
    public async Task MigrateAsync_EveryHoldingAlreadyMigrated_HasNothingToConvert()
    {
        await MigrateAsync(write: true, GraoHolding);

        var report = await MigrateAsync(write: true, GraoHolding);

        report.NotWrittenReason.Should().Be(MigrationNotWrittenReason.NothingToConvert);
    }

    [Fact]
    public async Task MigrateAsync_EntryRetrievedAfterALaterDeposit_NeedsAQuantityBasis()
    {
        SeedFlagged();

        var report = await MigrateAsync(write: false, new HoldingReference(Broker, Portfolio, "FLAG69"));

        using (new AssertionScope())
        {
            report.NotWrittenReason.Should().Be(MigrationNotWrittenReason.QuantityBasisRequired);
            report.FlaggedCount.Should().Be(1);
            report.Holdings.Single().Entries.Single(e => e.IsFlagged).Should().Match<MigratedEntryDTO>(e =>
                e.ValueAtSnapshotDate == 1000m && e.ValueAtRetrievedAt == 1000m && e.UnitsOnRetrievedDate == 2m);
        }
    }

    [Fact]
    public async Task MigrateAsync_EntryRetrievedAfterALaterDeposit_WritesWithTheChosenBasis()
    {
        SeedFlagged();

        var report = await CreateService().MigrateAsync(
            new BalanceHoldingMigrationRequest([new HoldingReference(Broker, Portfolio, "FLAG69")], true, MigratedQuantityBasis.RetrievedAt));

        using (new AssertionScope())
        {
            report.Outcome.Should().Be(MigrationOutcome.Written);
            _file.ReloadAsset(Broker, Portfolio, "FLAG69").PriceSnapshots.Single().SourceReference.Should().Be("migrated: unit value 1000 × 2 units − 1000.00");
        }
    }

    private void SeedFlagged()
    {
        var flagged = Workaround("FLAG69", [(new DateTime(2026, 9, 1), 1000m, 0m), (new DateTime(2026, 9, 17), 1000m, 0m)]);
        AddPrice(flagged, new DateOnly(2026, 9, 15), 1000m, new DateOnly(2026, 9, 20));
        Seed(flagged);
    }

    private Asset Workaround(string name, IEnumerable<(DateTime Date, decimal Amount, decimal Fees)> buys)
    {
        var asset = Asset.Create(name, "", "BVMF", name, CountryCode.BR, "", GlobalAssetClass.Pension);
        _buyIds[name] = [];
        foreach (var (date, amount, fees) in buys)
        {
            var buy = Transaction.Create(date, Transaction.TransactionType.Buy, 1m, amount, fees);
            asset.AddTransaction(buy);
            _buyIds[name].Add(buy.Id);
        }

        return asset;
    }

    private static void AddPrice(Asset asset, DateOnly date, decimal unitPrice, DateOnly retrievedOn) =>
        asset.SetPrice(date, unitPrice, PriceSource.Manual, Currency.BRL.ToString(), null, RetrievedAt(retrievedOn), TestClock.Today);

    private static DateTimeOffset RetrievedAt(DateOnly date) => new(date.ToDateTime(new TimeOnly(12, 0)), TimeSpan.FromHours(1));

    private void Seed(params Asset[] assets)
    {
        var repository = _file.OpenRepository();
        var portfolio = repository.GetInvestments().ActiveBrokers.Single(b => b.Name == Broker).Portfolios.Single(p => p.Name == Portfolio);
        foreach (var asset in assets)
        {
            portfolio.AddAsset(asset);
        }

        repository.ApplyAndSaveAsync(() => true).GetAwaiter().GetResult();
    }

    private Task<BalanceHoldingMigrationReportDTO> MigrateAsync(bool write, params HoldingReference[] holdings) =>
        CreateService().MigrateAsync(Request(write, holdings));

    private static BalanceHoldingMigrationRequest Request(bool write, params HoldingReference[] holdings) => new(holdings, write, null);

    private IBalanceHoldingMigrationService CreateService(IInvestmentRepository? repository = null) =>
        new BalanceHoldingMigrationService(repository ?? _file.OpenRepository(), TestClock.At(), _tracer, _logger);

    public void Dispose() => _file.Dispose();
}
