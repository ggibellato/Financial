using System.Security.Cryptography;
using Financial.Investment.BalanceHoldingMigration.CommandLine;
using Financial.Investment.BalanceHoldingMigration.Reporting;
using Financial.Investment.Domain.Entities;
using Financial.Investment.Infrastructure.Persistence;
using Financial.Investment.Infrastructure.Repositories;
using Financial.Shared.Infrastructure.Persistence;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.InvestmentBalanceHoldingMigration.Tests.CommandLine;

[Trait("Category", "Integration")]
public sealed class BalanceHoldingMigrationCommandTests : IDisposable
{
    private const string Grao = "XPI/Default/GRAO69";
    private const string Inco = "XPI/Default/INCO69";
    private const string Flagged = "XPI/Default/FLAG69";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "balance-migration-" + Guid.NewGuid().ToString("N"));
    private readonly string _toolDirectory;
    private readonly string _copy;
    private readonly StringWriter _output = new();
    private readonly StringWriter _error = new();

    public BalanceHoldingMigrationCommandTests()
    {
        _toolDirectory = Path.Combine(_root, "Tools", "InvestmentBalanceHoldingMigration", "bin", "Debug");
        Directory.CreateDirectory(_toolDirectory);
        Directory.CreateDirectory(Path.Combine(_root, "data"));
        Directory.CreateDirectory(Path.Combine(_root, "copies"));
        File.WriteAllText(Path.Combine(_root, "Financial.slnx"), "<Solution />");
        _copy = Path.Combine(_root, "copies", "data-investment.json");
        File.Copy(TestDataPaths.DataJsonFile, _copy);
        Seed(_copy,
            Workaround("GRAO69", [(new DateTime(2026, 8, 1), 1000m), (new DateTime(2026, 9, 1), 1000m)], (new DateOnly(2026, 9, 30), 1050m, new DateOnly(2026, 9, 30))),
            Workaround("INCO69", [(new DateTime(2026, 7, 1), 5000m)], (new DateOnly(2026, 9, 30), 5400m, new DateOnly(2026, 9, 30))),
            Workaround("FLAG69", [(new DateTime(2026, 9, 1), 1000m), (new DateTime(2026, 9, 17), 1000m)], (new DateOnly(2026, 9, 15), 1000m, new DateOnly(2026, 9, 20))));
    }

    public void Dispose()
    {
        _output.Dispose();
        _error.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    [Trait("AC", "P69-F05-balance-holding-migration-tool-04")]
    public async Task Run_FlaggedEntryWithoutQuantityAt_ListsBothValuesAndRefusesToWrite()
    {
        var before = Hash(_copy);

        var exitCode = await RunAsync("--data", _copy, "--holding", Flagged, "--write");

        using (new AssertionScope())
        {
            exitCode.Should().Be(1);
            _output.ToString().Should().Contain("15/09/2026   1,000.00 × 1 units   = 1,000.00   entered 20/09/2026 with 2 units: 2,000.00 − 1,000.00 = 1,000.00")
                .And.Contain("No changes written: 1 balance entry was entered after a later deposit. Check them, then pass --quantity-at snapshot-date or --quantity-at retrieved-at.");
            Hash(_copy).Should().Equal(before);
            Backups().Should().BeEmpty();
        }
    }

    [Theory]
    [Trait("AC", "P69-F05-balance-holding-migration-tool-04")]
    [InlineData("snapshot-date", "migrated: unit value 1000 × 1 units")]
    [InlineData("retrieved-at", "migrated: unit value 1000 × 2 units − 1000.00")]
    public async Task Run_FlaggedEntryWithQuantityAt_Writes(string basis, string expectedReference)
    {
        var exitCode = await RunAsync("--data", _copy, "--holding", Flagged, "--write", "--quantity-at", basis);

        using (new AssertionScope())
        {
            exitCode.Should().Be(0, _output.ToString());
            _output.ToString().Should().Contain("(used)");
            Reload(_copy, "FLAG69").PriceSnapshots.Single().SourceReference.Should().Be(expectedReference);
        }
    }

    [Fact]
    [Trait("AC", "P69-F05-balance-holding-migration-tool-05")]
    public async Task Run_DryRun_ShowsInvestedAndCurrentValueBeforeAndAfter()
    {
        var exitCode = await RunAsync("--data", _copy, "--holding", Grao);

        using (new AssertionScope())
        {
            exitCode.Should().Be(0);
            _output.ToString().Should().Be(
                $"XPI/Default/GRAO69  ready to convert{Environment.NewLine}"
                + $"  Buys → Deposits            2 → 2{Environment.NewLine}"
                + $"  Amount bought → deposited  2,000.00 → 2,000.00{Environment.NewLine}"
                + $"  Invested                   2,000.00 → 2,000.00   ok{Environment.NewLine}"
                + $"  Current value              2,100.00 → 2,100.00   ok{Environment.NewLine}"
                + $"  Balance entries{Environment.NewLine}"
                + $"    30/09/2026   1,050.00 × 2 units   = 2,100.00{Environment.NewLine}"
                + Environment.NewLine
                + $"No changes written: dry run. Run again with --write to convert 1 holding.{Environment.NewLine}");
        }
    }

    [Fact]
    [Trait("AC", "P69-F05-balance-holding-migration-tool-06")]
    public async Task Run_WithoutWrite_LeavesTheFileByteForByteUnchanged()
    {
        var before = Hash(_copy);

        await RunAsync("--data", _copy, "--holding", Grao, "--holding", Inco);

        using (new AssertionScope())
        {
            Hash(_copy).Should().Equal(before);
            Backups().Should().BeEmpty();
            File.Exists(_copy + ".tmp").Should().BeFalse();
        }
    }

    [Theory]
    [Trait("AC", "P69-F05-balance-holding-migration-tool-07")]
    [InlineData("sell", "Can't migrate 'BLOCK69': it has 1 sell, 1 realised gain.")]
    [InlineData("credit", "Can't migrate 'BLOCK69': it has 1 credit.")]
    [InlineData("split", "Can't migrate 'BLOCK69': it has 1 corporate action.")]
    public async Task Run_HoldingThatCannotBeMigrated_ExitsOneAndWritesNothing(string blocker, string expectedLine)
    {
        var blocked = Workaround("BLOCK69", [(new DateTime(2026, 8, 1), 1000m)]);
        switch (blocker)
        {
            case "sell":
                blocked.AddTransaction(Transaction.Create(new DateTime(2026, 9, 1), Transaction.TransactionType.Sell, 1m, 1100m, 0m));
                break;
            case "credit":
                blocked.AddCredits([Credit.Create(new DateTime(2026, 9, 1), Credit.CreditType.Dividend, 5m)]);
                break;
            default:
                blocked.RecordCorporateAction(CorporateAction.CreateSplit(new DateTime(2026, 9, 1), 2m));
                break;
        }

        Seed(_copy, blocked);
        var before = Hash(_copy);

        var exitCode = await RunAsync("--data", _copy, "--holding", "XPI/Default/BLOCK69", "--holding", Grao, "--write");

        using (new AssertionScope())
        {
            exitCode.Should().Be(1);
            _output.ToString().Should().Contain(expectedLine).And.Contain("No changes written: 1 holding can't be migrated.");
            Hash(_copy).Should().Equal(before);
            Backups().Should().BeEmpty();
        }
    }

    [Fact]
    public async Task Run_UnknownHolding_ExitsOneAndNamesIt()
    {
        var exitCode = await RunAsync("--data", _copy, "--holding", "XPI/Default/NOPE69", "--write");

        using (new AssertionScope())
        {
            exitCode.Should().Be(1);
            _output.ToString().Should().Contain("Holding 'XPI/Default/NOPE69' not found.");
        }
    }

    [Fact]
    [Trait("AC", "P69-F05-balance-holding-migration-tool-08")]
    public async Task Run_AlreadyMigratedHolding_IsSkippedAndOthersConvert()
    {
        await RunAsync("--data", _copy, "--holding", Grao, "--write");
        _output.GetStringBuilder().Clear();

        var exitCode = await RunAsync("--data", _copy, "--holding", Grao, "--holding", Inco, "--write");

        using (new AssertionScope())
        {
            exitCode.Should().Be(0);
            _output.ToString().Should().Contain("XPI/Default/GRAO69  already migrated, skipped").And.Contain("Converted 1 holding.");
            Reload(_copy, "INCO69").IsTrackedByBalance.Should().BeTrue();
        }
    }

    [Fact]
    public async Task Run_EveryHoldingAlreadyMigrated_ExitsZeroWithoutWriting()
    {
        await RunAsync("--data", _copy, "--holding", Grao, "--write");
        _output.GetStringBuilder().Clear();
        var before = Hash(_copy);

        var exitCode = await RunAsync("--data", _copy, "--holding", Grao, "--write");

        using (new AssertionScope())
        {
            exitCode.Should().Be(0);
            _output.ToString().Should().EndWith($"No changes written: every holding is already migrated.{Environment.NewLine}");
            Hash(_copy).Should().Equal(before);
        }
    }

    [Fact]
    [Trait("AC", "P69-F05-balance-holding-migration-tool-09")]
    public async Task Run_LiveDataFile_IsRefused()
    {
        var live = Path.Combine(_root, "data", "data-investment.json");
        File.Copy(_copy, live);
        var before = Hash(live);

        var exitCode = await RunAsync("--data", live, "--holding", Grao, "--write");

        using (new AssertionScope())
        {
            exitCode.Should().Be(1);
            _error.ToString().Trim().Should().Be(BalanceHoldingMigrationCommand.LiveFileRefusal);
            Hash(live).Should().Equal(before);
        }
    }

    [Fact]
    [Trait("AC", "P69-F05-balance-holding-migration-tool-09")]
    public async Task Run_Write_BacksUpBeforeWriting()
    {
        var original = File.ReadAllBytes(_copy);

        await RunAsync("--data", _copy, "--holding", Grao, "--write");

        var backup = Backups().Should().ContainSingle().Subject;
        using (new AssertionScope())
        {
            File.ReadAllBytes(backup).Should().Equal(original);
            _output.ToString().Should().Contain($"Backed up {_copy} to {backup}.");
        }
    }

    [Fact]
    [Trait("AC", "P69-F05-balance-holding-migration-tool-10")]
    public async Task Run_WriteFails_LeavesTheOriginalFileUnchanged()
    {
        var before = Hash(_copy);
        int exitCode;
        using (new FileStream(_copy, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            exitCode = await RunAsync("--data", _copy, "--holding", Grao, "--write");
        }

        using (new AssertionScope())
        {
            exitCode.Should().Be(1);
            _error.ToString().Should().StartWith($"Couldn't write {_copy}: ").And.Contain("Backup kept at ");
            Hash(_copy).Should().Equal(before);
            Backups().Should().ContainSingle();
        }
    }

    [Fact]
    [Trait("AC", "P69-F05-balance-holding-migration-tool-11")]
    public async Task Run_Write_PrintsTheRestartReminder()
    {
        var exitCode = await RunAsync("--data", _copy, "--holding", Grao, "--holding", Inco, "--write");

        using (new AssertionScope())
        {
            exitCode.Should().Be(0);
            _output.ToString().Should().EndWith($"Converted 2 holdings.{Environment.NewLine}{MigrationReportFormatter.RestartReminder}{Environment.NewLine}");
            Reload(_copy, "GRAO69").IsTrackedByBalance.Should().BeTrue();
        }
    }

    [Fact]
    public async Task Run_InvalidArguments_ExitsTwoWithTheUsageLine()
    {
        var exitCode = await RunAsync("--data", _copy);

        using (new AssertionScope())
        {
            exitCode.Should().Be(2);
            _error.ToString().Trim().Should().Be(MigrationArguments.UsageLine);
        }
    }

    [Fact]
    public async Task Run_MissingDataFile_ExitsOne()
    {
        var missing = Path.Combine(_root, "copies", "missing.json");

        var exitCode = await RunAsync("--data", missing, "--holding", Grao);

        using (new AssertionScope())
        {
            exitCode.Should().Be(1);
            _error.ToString().Trim().Should().Be($"Data file not found at '{missing}'.");
        }
    }

    [Fact]
    public async Task Run_UnreadableDataFile_ExitsOne()
    {
        File.WriteAllText(_copy, "{ not json");

        var exitCode = await RunAsync("--data", _copy, "--holding", Grao);

        using (new AssertionScope())
        {
            exitCode.Should().Be(1);
            _error.ToString().Should().StartWith($"Couldn't read {_copy}: ");
        }
    }

    private Task<int> RunAsync(params string[] args) =>
        BalanceHoldingMigrationCommand.RunAsync(args, _toolDirectory, _output, _error, TestClock.At(new DateTimeOffset(2026, 11, 10, 12, 0, 0, TimeSpan.Zero)));

    private string[] Backups() => Directory.GetFiles(Path.Combine(_root, "copies"), "data-investment.backup-migration-*");

    private static byte[] Hash(string path) => SHA256.HashData(File.ReadAllBytes(path));

    private static Asset Workaround(string name, IEnumerable<(DateTime Date, decimal Amount)> buys, params (DateOnly Date, decimal UnitPrice, DateOnly RetrievedOn)[] prices)
    {
        var asset = Asset.Create(name, "", "BVMF", name, CountryCode.BR, "", GlobalAssetClass.Pension);
        foreach (var (date, amount) in buys)
        {
            asset.AddTransaction(Transaction.Create(date, Transaction.TransactionType.Buy, 1m, amount, 0m));
        }

        foreach (var (date, unitPrice, retrievedOn) in prices)
        {
            asset.SetPrice(date, unitPrice, PriceSource.Manual, "BRL", null, new DateTimeOffset(retrievedOn.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero), new DateOnly(2026, 11, 10));
        }

        return asset;
    }

    private static void Seed(string path, params Asset[] assets)
    {
        var repository = Open(path);
        var portfolio = repository.GetInvestments().ActiveBrokers.Single(b => b.Name == "XPI").Portfolios.Single(p => p.Name == "Default");
        foreach (var asset in assets)
        {
            portfolio.AddAsset(asset);
        }

        repository.ApplyAndSaveAsync(() => true).GetAwaiter().GetResult();
    }

    private static Asset Reload(string path, string name) => Open(path).GetAsset("XPI", "Default", name)!;

    private static InvestmentJsonRepository Open(string path)
    {
        var serializer = new InvestmentSerializerAdapter();
        var storage = new LocalJsonStorage(path);
        return new InvestmentJsonRepository(InvestmentLoader.LoadSync(storage, serializer, TestClock.At()), storage, serializer);
    }
}
