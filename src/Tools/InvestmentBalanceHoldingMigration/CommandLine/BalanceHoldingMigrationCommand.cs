using System.Text.Json;
using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Services;
using Financial.Investment.BalanceHoldingMigration.Reporting;
using Financial.Investment.Infrastructure.Persistence;
using Financial.Investment.Infrastructure.Repositories;
using Financial.Shared.Abstractions.Observability;
using Financial.Shared.Infrastructure.Persistence;
using Microsoft.Extensions.Logging.Abstractions;

namespace Financial.Investment.BalanceHoldingMigration.CommandLine;

public static class BalanceHoldingMigrationCommand
{
    public const string LiveFileRefusal = "Refusing to migrate the live data file. Pass a copy.";

    public static async Task<int> RunAsync(string[] args, string startDirectory, TextWriter output, TextWriter error, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        ArgumentNullException.ThrowIfNull(clock);

        if (!MigrationArguments.TryParse(args, out var arguments, out var refusal))
        {
            error.WriteLine(refusal);
            return 2;
        }

        var dataPath = arguments.DataPath;
        if (LiveDataFileGuard.IsLiveDataFile(dataPath, startDirectory, LiveDataFileGuard.InvestmentDataFile))
        {
            error.WriteLine(LiveFileRefusal);
            return 1;
        }

        if (!File.Exists(dataPath))
        {
            error.WriteLine($"Data file not found at '{dataPath}'.");
            return 1;
        }

        var storage = new BackingUpJsonStorage(new LocalJsonStorage(dataPath), dataPath, clock);
        var serializer = new InvestmentSerializerAdapter();
        InvestmentJsonRepository repository;
        try
        {
            repository = new InvestmentJsonRepository(InvestmentLoader.LoadSync(storage, serializer, clock), storage, serializer);
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            error.WriteLine($"Couldn't read {dataPath}: {Reason(ex)}.");
            return 1;
        }

        var service = new BalanceHoldingMigrationService(repository, clock, NoOpTelemetryTracer.Instance, NullLogger<BalanceHoldingMigrationService>.Instance);
        BalanceHoldingMigrationReportDTO report;
        try
        {
            report = await service.MigrateAsync(new BalanceHoldingMigrationRequest(arguments.Holdings, arguments.Write, arguments.QuantityBasis)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            error.WriteLine($"Couldn't write {dataPath}: {Reason(ex)}.");
            if (storage.BackupPath is { } backupPath)
            {
                error.WriteLine($"Backup kept at {backupPath}.");
            }

            return 1;
        }

        output.Write(MigrationReportFormatter.Format(report, arguments.QuantityBasis, dataPath, storage.BackupPath));
        return ExitCodeFor(report);
    }

    private static int ExitCodeFor(BalanceHoldingMigrationReportDTO report) =>
        report.Outcome != MigrationOutcome.NotWritten || report.NotWrittenReason == MigrationNotWrittenReason.NothingToConvert ? 0 : 1;

    private static string Reason(Exception ex) => ex.Message.TrimEnd('.');
}
